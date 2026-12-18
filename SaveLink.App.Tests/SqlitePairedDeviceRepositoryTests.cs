using SaveLink.App.Persistence;
using SaveLink.Core.Interfaces;
using SQLite;

namespace SaveLink.App.Tests;

public sealed class SqlitePairedDeviceRepositoryTests : IAsyncLifetime
{
    private readonly string _diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private AppDbContext _contexto = null!;
    private IPairedDeviceRepository _repositorio = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_diretorioTemporario);
        _contexto = new AppDbContext(Path.Combine(_diretorioTemporario, "savelink.db"));
        _repositorio = new SqlitePairedDeviceRepository(_contexto);
        await _contexto.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        var conexao = await _contexto.GetConnectionAsync();
        await conexao.CloseAsync();
        Directory.Delete(_diretorioTemporario, recursive: true);
    }

    [Fact]
    public async Task UpdateNetworkEndpointAsync_QuandoDispositivoAutorizado_DevePersistirIpEPorta()
    {
        var entidade = CriarEntidade(Guid.NewGuid(), estaAutorizado: true);
        var conexao = await _contexto.GetConnectionAsync();
        await conexao.InsertAsync(entidade);

        await _repositorio.UpdateNetworkEndpointAsync(entidade.IdDispositivo, "192.168.1.25", 51234);
        var dispositivo = await _repositorio.GetByIdAsync(entidade.IdDispositivo);

        Assert.NotNull(dispositivo);
        Assert.Equal("192.168.1.25", dispositivo.EnderecoIpLocal);
        Assert.Equal(51234, dispositivo.PortaTcp);
    }

    [Fact]
    public async Task GetAuthorizedAsync_QuandoHaDispositivosNaoAutorizados_DeveRetornarApenasPareadosAutorizados()
    {
        var autorizado = CriarEntidade(Guid.NewGuid(), estaAutorizado: true);
        var naoAutorizado = CriarEntidade(Guid.NewGuid(), estaAutorizado: false);
        var conexao = await _contexto.GetConnectionAsync();
        await conexao.InsertAsync(autorizado);
        await conexao.InsertAsync(naoAutorizado);

        var dispositivos = await _repositorio.GetAuthorizedAsync();

        Assert.Single(dispositivos);
        Assert.Equal(autorizado.IdDispositivo, dispositivos[0].IdDispositivo);
    }

    private static PairedDeviceEntity CriarEntidade(Guid deviceId, bool estaAutorizado) => new()
    {
        IdDispositivo = deviceId,
        NomeDispositivo = $"Dispositivo {deviceId:N}",
        ChavePublica = "chave-publica",
        UltimaAtividadeUtc = DateTime.UtcNow,
        EstaAutorizado = estaAutorizado
    };
}
