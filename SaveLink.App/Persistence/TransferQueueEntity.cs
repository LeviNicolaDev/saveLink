using SQLite;

namespace SaveLink.App.Persistence;

[Table("TransferQueueEntity")]
public sealed class TransferQueueEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public string RelativePath { get; set; } = string.Empty;

    public string Direction { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public int TotalChunks { get; set; }

    public int LastAckedChunkIndex { get; set; } = -1;

    public DateTime EnqueuedUtc { get; set; }
}
