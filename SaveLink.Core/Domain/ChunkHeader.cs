namespace SaveLink.Core.Domain;

public sealed record ChunkHeader(
    Guid TransferId,
    string RelativePath,
    string FileHash,
    int ChunkIndex,
    int TotalChunks,
    long ChunkSizeBytes);
