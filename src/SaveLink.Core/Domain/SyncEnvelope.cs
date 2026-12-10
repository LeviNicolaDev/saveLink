namespace SaveLink.Core.Domain;

public sealed record SyncEnvelope(
    Guid MessageId,
    Guid SenderDeviceId,
    VectorClock VectorClock,
    IReadOnlyList<TrackedFileItem> Items);
