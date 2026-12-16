using SaveLink.App.Persistence;
using SaveLink.Core.Services;
using SQLite;

namespace SaveLink.App.Tests;

public sealed class SqliteTransferQueueServiceTests : IAsyncLifetime
{
    private readonly string _diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private AppDbContext _contexto = null!;
    private ITransferQueueService _servico = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_diretorioTemporario);
        _contexto = new AppDbContext(Path.Combine(_diretorioTemporario, "savelink.db"));
        _servico = new SqliteTransferQueueService(_contexto);
        await _contexto.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        var conexao = await _contexto.GetConnectionAsync();
        await conexao.CloseAsync();
        Directory.Delete(_diretorioTemporario, recursive: true);
    }

    [Fact]
    public async Task AcknowledgeChunkAsync_QuandoAckChega_DevePersistirProgressoAntesDeRetornar()
    {
        const string fileHash = "hash-123";
        await _servico.RegisterAsync(fileHash, "docs/file.bin", 4);
        await _servico.AcknowledgeChunkAsync(fileHash, 0);
        await _servico.AcknowledgeChunkAsync(fileHash, 1);

        var conexao = await _contexto.GetConnectionAsync();
        var itemFila = await conexao.Table<TransferQueueEntity>().FirstAsync();

        Assert.Equal(1, await _servico.GetResumeOffsetAsync(fileHash));
        Assert.Equal(1, itemFila.LastAckedChunkIndex);
        Assert.Equal("InProgress", itemFila.Status);
        Assert.NotEqual(default, itemFila.UpdatedAt);
    }

    [Fact]
    public async Task RegisterAsync_QuandoRetomaMesmoArquivo_DeveManterCheckpointConfirmado()
    {
        const string fileHash = "hash-123";
        await _servico.RegisterAsync(fileHash, "docs/file.bin", 4);
        await _servico.AcknowledgeChunkAsync(fileHash, 0);
        await _servico.AcknowledgeChunkAsync(fileHash, 1);
        await _servico.AcknowledgeChunkAsync(fileHash, 2);

        await _servico.RegisterAsync(fileHash, "docs/file.bin", 4);

        Assert.Equal(2, await _servico.GetResumeOffsetAsync(fileHash));

        await _servico.RegisterAsync(fileHash, "docs/file.bin", 5);

        Assert.Equal(-1, await _servico.GetResumeOffsetAsync(fileHash));
    }

    [Fact]
    public async Task AcknowledgeChunkAsync_QuandoAckPulaChunk_DeveRecusarEManterCheckpoint()
    {
        const string fileHash = "hash-123";
        await _servico.RegisterAsync(fileHash, "docs/file.bin", 4);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _servico.AcknowledgeChunkAsync(fileHash, 1));

        Assert.Equal(-1, await _servico.GetResumeOffsetAsync(fileHash));
    }

    [Fact]
    public async Task InitializeAsync_QuandoBancoLegadoContemTransferencia_DeveMigrarEManterCheckpoint()
    {
        var caminhoBanco = Path.Combine(_diretorioTemporario, "legacy.db");
        var conexaoLegada = new SQLiteAsyncConnection(caminhoBanco);
        await conexaoLegada.ExecuteAsync(
            "CREATE TABLE TransferQueueEntity (Id INTEGER PRIMARY KEY AUTOINCREMENT, RelativePath TEXT NOT NULL, Direction TEXT NOT NULL, FileSizeBytes INTEGER NOT NULL, TotalChunks INTEGER NOT NULL, LastAckedChunkIndex INTEGER NOT NULL, EnqueuedUtc TEXT NOT NULL)");
        await conexaoLegada.ExecuteAsync(
            "CREATE TABLE TrackedFileEntity (RelativePath TEXT PRIMARY KEY, FileHash TEXT)");
        await conexaoLegada.ExecuteAsync(
            "INSERT INTO TrackedFileEntity (RelativePath, FileHash) VALUES (?, ?)",
            "docs/file.bin",
            "hash-legacy");
        await conexaoLegada.ExecuteAsync(
            "INSERT INTO TransferQueueEntity (RelativePath, Direction, FileSizeBytes, TotalChunks, LastAckedChunkIndex, EnqueuedUtc) VALUES (?, ?, ?, ?, ?, ?)",
            "docs/file.bin",
            "Send",
            100,
            4,
            2,
            DateTime.UtcNow);
        await conexaoLegada.CloseAsync();

        var contextoMigrado = new AppDbContext(caminhoBanco);
        await contextoMigrado.InitializeAsync();
        var conexaoMigrada = await contextoMigrado.GetConnectionAsync();

        try
        {
            var hashArquivoLegado = await conexaoMigrada.ExecuteScalarAsync<string>(
                "SELECT FileHash FROM TrackedFileEntity WHERE RelativePath = ?",
                "docs/file.bin");
            Assert.Equal("hash-legacy", hashArquivoLegado);
            var itemMigrado = await conexaoMigrada.Table<TransferQueueEntity>()
                .Where(item => item.RelativePath == "docs/file.bin")
                .FirstOrDefaultAsync();
            Assert.Equal(2, itemMigrado?.LastAckedChunkIndex);
            var servicoMigrado = new SqliteTransferQueueService(contextoMigrado);
            Assert.Equal(2, await servicoMigrado.GetResumeOffsetAsync("hash-legacy"));
            Assert.Equal("hash-legacy", (await conexaoMigrada.Table<TransferQueueEntity>().FirstAsync()).FileHash);
        }
        finally
        {
            await conexaoMigrada.CloseAsync();
        }
    }
}
