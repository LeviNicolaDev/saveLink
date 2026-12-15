using SaveLink.Core.Services;

namespace SaveLink.App.Persistence;

public sealed class SqliteTransferQueueService(AppDbContext contexto) : ITransferQueueService
{
    private const string StatusInProgress = "InProgress";

    public async Task RegisterAsync(
        string fileHash,
        string relativePath,
        int totalChunks,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        ArgumentOutOfRangeException.ThrowIfNegative(totalChunks);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var itemFila = await ObterItemAsync(conexao, fileHash).ConfigureAwait(false);

        if (itemFila is null)
        {
            itemFila = new TransferQueueEntity
            {
                FileHash = fileHash,
                RelativePath = relativePath,
                TotalChunks = totalChunks,
                LastAckedChunkIndex = -1
            };
        }
        else if (itemFila.TotalChunks != totalChunks || itemFila.RelativePath != relativePath)
        {
            itemFila.LastAckedChunkIndex = -1;
            itemFila.RelativePath = relativePath;
            itemFila.TotalChunks = totalChunks;
        }

        itemFila.Status = StatusInProgress;
        itemFila.UpdatedAt = DateTime.UtcNow;
        await conexao.InsertOrReplaceAsync(itemFila).ConfigureAwait(false);
    }

    public async Task AcknowledgeChunkAsync(
        string fileHash,
        int chunkIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileHash);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var itemFila = await ExigirItemAsync(conexao, fileHash).ConfigureAwait(false);

        if (chunkIndex < 0 || chunkIndex >= itemFila.TotalChunks)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkIndex), chunkIndex, "O índice do chunk não pertence à transferência.");
        }

        if (chunkIndex > itemFila.LastAckedChunkIndex + 1)
        {
            throw new InvalidOperationException("Não é possível confirmar um chunk antes dos chunks anteriores.");
        }

        itemFila.LastAckedChunkIndex = Math.Max(itemFila.LastAckedChunkIndex, chunkIndex);
        itemFila.Status = StatusInProgress;
        itemFila.UpdatedAt = DateTime.UtcNow;
        await conexao.InsertOrReplaceAsync(itemFila).ConfigureAwait(false);
    }

    public async Task UpdateStatusAsync(
        string fileHash,
        string status,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(status);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var itemFila = await ExigirItemAsync(conexao, fileHash).ConfigureAwait(false);
        itemFila.Status = status;
        itemFila.UpdatedAt = DateTime.UtcNow;
        await conexao.InsertOrReplaceAsync(itemFila).ConfigureAwait(false);
    }

    public async Task<int> GetResumeOffsetAsync(
        string fileHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileHash);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var itemFila = await ObterItemAsync(conexao, fileHash).ConfigureAwait(false);

        if (itemFila is not null)
        {
            return itemFila.LastAckedChunkIndex;
        }

        var arquivo = await conexao.Table<TrackedFileEntity>()
            .Where(item => item.FileHash == fileHash)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        if (arquivo is null)
        {
            return -1;
        }

        var itemLegado = await conexao.Table<TransferQueueEntity>()
            .Where(item => item.RelativePath == arquivo.RelativePath)
            .OrderByDescending(item => item.UpdatedAt)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        if (itemLegado is null)
        {
            return -1;
        }

        itemLegado.FileHash = fileHash;
        itemLegado.UpdatedAt = DateTime.UtcNow;
        await conexao.UpdateAsync(itemLegado).ConfigureAwait(false);

        return itemLegado.LastAckedChunkIndex;
    }

    private static async Task<TransferQueueEntity?> ObterItemAsync(SQLite.SQLiteAsyncConnection conexao, string fileHash) =>
        await conexao.Table<TransferQueueEntity>()
            .Where(item => item.FileHash == fileHash)
            .OrderByDescending(item => item.UpdatedAt)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

    private static async Task<TransferQueueEntity> ExigirItemAsync(
        SQLite.SQLiteAsyncConnection conexao,
        string fileHash) =>
        await ObterItemAsync(conexao, fileHash).ConfigureAwait(false)
        ?? throw new InvalidOperationException($"A transferência '{fileHash}' não está registrada.");
}
