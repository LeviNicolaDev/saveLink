using System.Net;
using System.Security.Cryptography;
using Moq;
using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Network;
using SaveLink.Core.Security;

namespace SaveLink.Tests;

public sealed class UdpPeerDiscoveryTests
{
    [Fact]
    public async Task ProcessBeaconAsync_QuandoDispositivoNaoPareado_DeveDescartarSemBuscarChave()
    {
        var idLocal = Guid.NewGuid();
        var idRemoto = Guid.NewGuid();
        var chave = RandomNumberGenerator.GetBytes(32);
        var repositorio = new Mock<IPairedDeviceRepository>();
        var armazenamento = new Mock<ISecureKeyStore>();
        repositorio.Setup(item => item.GetByIdAsync(idRemoto, It.IsAny<CancellationToken>()))
            .ReturnsAsync((DispositivoPareado?)null);
        var discovery = new UdpPeerDiscovery(idLocal, 45991, repositorio.Object, armazenamento.Object);
        var beacon = UdpPeerDiscovery.CreateBeacon(idRemoto, idLocal, 45992, chave);

        await discovery.ProcessBeaconAsync(beacon, IPAddress.Parse("192.168.1.25"));

        armazenamento.Verify(
            item => item.GetSharedKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        repositorio.Verify(
            item => item.UpdateNetworkEndpointAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessBeaconAsync_QuandoHmacValido_DeveAtualizarIpEPortaTcp()
    {
        var idLocal = Guid.NewGuid();
        var dispositivoRemoto = CriarDispositivoPareado(Guid.NewGuid());
        var chave = RandomNumberGenerator.GetBytes(32);
        var repositorio = new Mock<IPairedDeviceRepository>();
        var armazenamento = new Mock<ISecureKeyStore>();
        repositorio.Setup(item => item.GetByIdAsync(dispositivoRemoto.IdDispositivo, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dispositivoRemoto);
        armazenamento.Setup(item => item.GetSharedKeyAsync(
                UdpPeerDiscovery.CreateSharedKeyId(dispositivoRemoto.IdDispositivo),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => chave.ToArray());
        var discovery = new UdpPeerDiscovery(idLocal, 45991, repositorio.Object, armazenamento.Object);
        var beacon = UdpPeerDiscovery.CreateBeacon(dispositivoRemoto.IdDispositivo, idLocal, 51234, chave);

        await discovery.ProcessBeaconAsync(beacon, IPAddress.Parse("192.168.1.25"));

        repositorio.Verify(item => item.UpdateNetworkEndpointAsync(
            dispositivoRemoto.IdDispositivo,
            "192.168.1.25",
            51234,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessBeaconAsync_QuandoHmacInvalido_DeveIgnorarBeacon()
    {
        var idLocal = Guid.NewGuid();
        var dispositivoRemoto = CriarDispositivoPareado(Guid.NewGuid());
        var chave = RandomNumberGenerator.GetBytes(32);
        var repositorio = new Mock<IPairedDeviceRepository>();
        var armazenamento = new Mock<ISecureKeyStore>();
        repositorio.Setup(item => item.GetByIdAsync(dispositivoRemoto.IdDispositivo, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dispositivoRemoto);
        armazenamento.Setup(item => item.GetSharedKeyAsync(
                UdpPeerDiscovery.CreateSharedKeyId(dispositivoRemoto.IdDispositivo),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => chave.ToArray());
        var discovery = new UdpPeerDiscovery(idLocal, 45991, repositorio.Object, armazenamento.Object);
        var beacon = UdpPeerDiscovery.CreateBeacon(dispositivoRemoto.IdDispositivo, idLocal, 51234, chave);
        beacon[^1] ^= 0xFF;

        await discovery.ProcessBeaconAsync(beacon, IPAddress.Parse("192.168.1.25"));

        repositorio.Verify(
            item => item.UpdateNetworkEndpointAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static DispositivoPareado CriarDispositivoPareado(Guid deviceId) => new(
        deviceId,
        "Dispositivo remoto",
        "chave-publica",
        DateTime.UtcNow,
        true);
}
