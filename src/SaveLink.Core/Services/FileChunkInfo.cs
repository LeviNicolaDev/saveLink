namespace SaveLink.Core.Services;

public sealed record FileChunkInfo(
    int ChunkIndex,
    long Offset,
    int Length,
    string Sha256);
