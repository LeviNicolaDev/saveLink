namespace SaveLink.Core.Security;

public sealed record DevicePairingQrPayload(
    Guid DeviceId,
    string DeviceName,
    string PublicKey,
    string OneTimePin,
    DateTimeOffset ExpiresAtUtc);
