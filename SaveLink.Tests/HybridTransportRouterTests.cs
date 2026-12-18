using System.Net;
using System.Net.Sockets;
using Moq;
using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Network;

namespace SaveLink.Tests;

public sealed class HybridTransportRouterTests
{
    [Fact]
    public async Task ConnectAsync_QuandoDispositivoEstaNaLan_DeveAtivarLanEEnviarChunk()
    {
        var idLocal = Guid.NewGuid();
        var dispositivoRemoto = CriarDispositivo(Guid.NewGuid(), IPAddress.Loopback.ToString(), 0);
        await using var listener = new LanTcpListener(0);
        listener.Start();
        dispositivoRemoto = dispositivoRemoto with { PortaTcp = listener.Port };
        var repositorio = CriarRepositorio(dispositivoRemoto);
        var relay = new FakeRelayTransportClient();
        await using var roteador = CriarRoteador(idLocal, repositorio.Object, relay);
        var tarefaAceitar = listener.AcceptAsync();

        await roteador.ConnectAsync(dispositivoRemoto.IdDispositivo);
        await using var conexaoRemota = await tarefaAceitar;
        var chunk = new byte[] { 4, 8, 15, 16, 23, 42 };
        using var destino = new MemoryStream();

        await roteador.SendChunkAsync(0x2A, chunk, chunk.Length);
        var tipoMensagem = await conexaoRemota.ReceiveAsync(destino);

        Assert.Equal(TransportType.LAN, roteador.ActiveTransport);
        Assert.Equal(0x2A, tipoMensagem);
        Assert.Equal(chunk, destino.ToArray());
        Assert.False(relay.IsConnected);
    }

    [Fact]
    public async Task SendChunkAsync_QuandoLanIndisponivel_DeveUsarRelayERecusarArquivoAcimaDoLimite()
    {
        var idLocal = Guid.NewGuid();
        var portaIndisponivel = ReservarPortaTcp();
        var dispositivoRemoto = CriarDispositivo(Guid.NewGuid(), IPAddress.Loopback.ToString(), portaIndisponivel);
        var repositorio = CriarRepositorio(dispositivoRemoto);
        var relay = new FakeRelayTransportClient();
        await using var roteador = CriarRoteador(idLocal, repositorio.Object, relay);
        var chunk = new byte[] { 1, 2, 3 };

        await roteador.ConnectAsync(dispositivoRemoto.IdDispositivo);
        await roteador.SendChunkAsync(0x01, chunk, chunk.Length);

        Assert.Equal(TransportType.Relay, roteador.ActiveTransport);
        Assert.Equal(chunk, relay.PayloadRecebido);
        Assert.Equal(0x01, relay.TipoMensagemRecebido);

        await roteador.SendChunkAsync(0x01, chunk, HybridTransportRouter.RelayFileSizeLimit);
        Assert.Equal(2, relay.QuantidadeChunksEncaminhados);

        await Assert.ThrowsAsync<InvalidOperationException>(() => roteador.SendChunkAsync(
            0x01,
            chunk,
            HybridTransportRouter.RelayFileSizeLimit + 1));

        Assert.Equal(2, relay.QuantidadeChunksEncaminhados);
    }

    [Fact]
    public async Task MonitorarLanAsync_QuandoEndpointVoltaADisponivel_DeveEfetuarFailback()
    {
        var idLocal = Guid.NewGuid();
        var dispositivoRemoto = CriarDispositivo(Guid.NewGuid(), null, null);
        var endpointDisponivel = dispositivoRemoto;
        var repositorio = new Mock<IPairedDeviceRepository>();
        repositorio.Setup(item => item.GetByIdAsync(dispositivoRemoto.IdDispositivo, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => endpointDisponivel);
        var relay = new FakeRelayTransportClient();
        await using var roteador = CriarRoteador(
            idLocal,
            repositorio.Object,
            relay,
            TimeSpan.FromMilliseconds(20));

        await roteador.ConnectAsync(dispositivoRemoto.IdDispositivo);
        Assert.Equal(TransportType.Relay, roteador.ActiveTransport);

        await using var listener = new LanTcpListener(0);
        listener.Start();
        var tarefaAceitar = listener.AcceptAsync();
        endpointDisponivel = dispositivoRemoto with
        {
            EnderecoIpLocal = IPAddress.Loopback.ToString(),
            PortaTcp = listener.Port
        };

        await EsperarTransporteAsync(roteador, TransportType.LAN);
        await using var conexaoRemota = await tarefaAceitar;

        Assert.Equal(TransportType.LAN, roteador.ActiveTransport);
    }

    [Fact]
    public async Task SendChunkAsync_QuandoRoteadorNaoConectado_DeveFalharSemEnviar()
    {
        var relay = new FakeRelayTransportClient();
        var roteador = CriarRoteador(Guid.NewGuid(), CriarRepositorio(null).Object, relay);
        await using (roteador)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => roteador.SendChunkAsync(
                0x01,
                new byte[] { 1 },
                1));
        }

        Assert.False(relay.IsConnected);
    }

    private static HybridTransportRouter CriarRoteador(
        Guid idLocal,
        IPairedDeviceRepository repositorio,
        FakeRelayTransportClient relay,
        TimeSpan? lanRetryInterval = null)
    {
        return new HybridTransportRouter(
            new LanTcpClient(),
            repositorio,
            relay,
            new Uri("https://relay.example.test/syncRelayHub"),
            idLocal,
            TimeSpan.FromMilliseconds(500),
            lanRetryInterval ?? TimeSpan.FromMinutes(1));
    }

    private static Mock<IPairedDeviceRepository> CriarRepositorio(DispositivoPareado? dispositivo)
    {
        var repositorio = new Mock<IPairedDeviceRepository>();
        repositorio.Setup(item => item.GetByIdAsync(
                It.IsAny<Guid>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(dispositivo);
        return repositorio;
    }

    private static DispositivoPareado CriarDispositivo(Guid idDispositivo, string? enderecoIp, int? portaTcp) => new(
        idDispositivo,
        "Dispositivo remoto",
        "chave-publica",
        DateTime.UtcNow,
        true,
        enderecoIp,
        portaTcp);

    private static int ReservarPortaTcp()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    private static async Task EsperarTransporteAsync(HybridTransportRouter roteador, TransportType transporteEsperado)
    {
        using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        while (roteador.ActiveTransport != transporteEsperado)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationTokenSource.Token);
        }
    }

    private sealed class FakeRelayTransportClient : IRelayTransportClient
    {
        public bool IsConnected { get; private set; }

        public byte[]? PayloadRecebido { get; private set; }

        public byte TipoMensagemRecebido { get; private set; }

        public int QuantidadeChunksEncaminhados { get; private set; }

        public Task ConnectAsync(Uri relayUri, Guid localDeviceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task ForwardEnvelopeAsync(
            Guid targetDeviceId,
            byte messageType,
            byte[] payload,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PayloadRecebido = payload.ToArray();
            TipoMensagemRecebido = messageType;
            QuantidadeChunksEncaminhados++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            IsConnected = false;
            return ValueTask.CompletedTask;
        }
    }
}
