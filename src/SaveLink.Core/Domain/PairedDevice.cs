namespace SaveLink.Core.Domain;

public sealed record PairedDevice(
    Guid DeviceId,
    string DeviceName,
    string PublicKey,
    DateTime LastSeenUtc,
    bool IsAuthorized);
