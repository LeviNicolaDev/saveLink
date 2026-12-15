using SQLite;

namespace SaveLink.App.Persistence;

[Table("TrackedFileEntity")]
public sealed class TrackedFileEntity
{
    [PrimaryKey]
    public string RelativePath { get; set; } = string.Empty;

    public string? FileHash { get; set; }

    public long FileSizeBytes { get; set; }

    public DateTime LastModifiedUtc { get; set; }

    public bool IsDirectory { get; set; }

    public bool IsDeleted { get; set; }
}
