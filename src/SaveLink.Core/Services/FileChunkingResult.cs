namespace SaveLink.Core.Services;

public sealed record FileChunkingResult(
    string FileSha256,
    IReadOnlyList<FileChunkInfo> Chunks);
