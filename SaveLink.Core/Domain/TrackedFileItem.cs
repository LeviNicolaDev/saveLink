namespace SaveLink.Core.Domain;

public sealed record TrackedFileItem(
    string RelativePath,
    string? FileHash,
    long FileSizeBytes,
    DateTime LastModifiedUtc,
    bool IsDirectory,
    bool IsDeleted);
