namespace SaveLink.Core.Domain;

public sealed record AckPayload(
    Guid MessageId,
    Guid DeviceId,
    bool Accepted,
    string? ErrorMessage);
