using SQLite;

namespace SaveLink.App.Persistence;

[Table("TransferQueueEntity")]
public sealed class TransferQueueEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public string FileHash { get; set; } = string.Empty;

    public string RelativePath { get; set; } = string.Empty;

    public string Direction { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public int TotalChunks { get; set; }

    public DateTime EnqueuedUtc { get; set; }

    public int LastAckedChunkIndex { get; set; } = -1;

    public string Status { get; set; } = "Queued";

    public DateTime UpdatedAt { get; set; }
}
