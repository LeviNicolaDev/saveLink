namespace SaveLink.Core.Services;

public interface ITransferQueueService
{
    Task RegisterAsync(
        string fileHash,
        string relativePath,
        int totalChunks,
        CancellationToken cancellationToken = default);

    Task AcknowledgeChunkAsync(
        string fileHash,
        int chunkIndex,
        CancellationToken cancellationToken = default);

    Task UpdateStatusAsync(
        string fileHash,
        string status,
        CancellationToken cancellationToken = default);

    Task<int> GetResumeOffsetAsync(
        string fileHash,
        CancellationToken cancellationToken = default);
}
