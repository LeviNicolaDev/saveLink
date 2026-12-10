namespace SaveLink.Core.Services;

public interface IChunkingService
{
    public const int DefaultChunkSize = 131072;
    public const int MinimumChunkSize = 65536;
    public const int MaximumChunkSize = 262144;

    Task<FileChunkingResult> ChunkFileAsync(
        string filePath,
        int chunkSize = DefaultChunkSize,
        CancellationToken ct = default);
}
