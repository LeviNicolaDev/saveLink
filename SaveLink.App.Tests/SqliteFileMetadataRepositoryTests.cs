using SaveLink.App.Persistence;
using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;
using SQLite;

namespace SaveLink.App.Tests;

public sealed class SqliteFileMetadataRepositoryTests : IAsyncLifetime
{
    private readonly string _diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private AppDbContext _contexto = null!;
    private IFileMetadataRepository _repositorio = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_diretorioTemporario);
        _contexto = new AppDbContext(Path.Combine(_diretorioTemporario, "savelink.db"));
        _repositorio = new SqliteFileMetadataRepository(_contexto);
        await _contexto.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        var conexao = await _contexto.GetConnectionAsync();
        await conexao.CloseAsync();
        Directory.Delete(_diretorioTemporario, recursive: true);
    }

    [Fact]
    public async Task InitializeAsync_QuandoBancoNovo_DeveAtivarWalNormalECriarTabelas()
    {
        var conexao = await _contexto.GetConnectionAsync();
        var modoJournal = await conexao.ExecuteScalarAsync<string>("PRAGMA journal_mode;");
        var nivelSincrono = await conexao.ExecuteScalarAsync<int>("PRAGMA synchronous;");

        Assert.Equal("wal", modoJournal.ToLowerInvariant());
        Assert.Equal(1, nivelSincrono);
        Assert.Equal(1, await ContarTabelaAsync(conexao, "TrackedFileEntity"));
        Assert.Equal(1, await ContarTabelaAsync(conexao, "TransferQueueEntity"));
        Assert.Equal(1, await ContarTabelaAsync(conexao, "PairedDeviceEntity"));
    }

    [Fact]
    public async Task SaveAsync_QuandoArquivoTemHashNulo_DeveMapearTodosOsCamposEPermitirExclusao()
    {
        var arquivoEsperado = new TrackedFileItem(
            "pasta/arquivo.txt",
            null,
            1234,
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            false,
            true);

        await _repositorio.SaveAsync(arquivoEsperado);
        var arquivoObtido = await _repositorio.GetByPathAsync(arquivoEsperado.RelativePath);

        Assert.Equal(arquivoEsperado, arquivoObtido);
        Assert.Equal(new[] { arquivoEsperado }, await _repositorio.GetAllAsync());

        await _repositorio.DeleteAsync(arquivoEsperado.RelativePath);

        Assert.Null(await _repositorio.GetByPathAsync(arquivoEsperado.RelativePath));
    }

    [Fact]
    public async Task SaveAsync_QuandoOperacoesSaoConcorrentes_DevePersistirTodosOsArquivos()
    {
        var operacoes = Enumerable.Range(0, 40).Select(async indice =>
        {
            var arquivo = CriarArquivo($"arquivo-{indice}.txt");
            await _repositorio.SaveAsync(arquivo);
            Assert.Equal(arquivo, await _repositorio.GetByPathAsync(arquivo.RelativePath));
        });

        await Task.WhenAll(operacoes);

        Assert.Equal(40, (await _repositorio.GetAllAsync()).Count);
    }

    private static Task<int> ContarTabelaAsync(SQLiteAsyncConnection conexao, string nomeTabela) =>
        conexao.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = ? AND name = ?",
            "table",
            nomeTabela);

    private static TrackedFileItem CriarArquivo(string caminhoRelativo) => new(
        caminhoRelativo,
        "hash",
        1024,
        new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        false,
        false);
}
