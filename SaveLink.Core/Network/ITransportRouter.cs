namespace SaveLink.Core.Network;

public interface ITransportRouter : IAsyncDisposable
{
    TransportType? ActiveTransport { get; }

    Task ConnectAsync(Guid remoteDeviceId, CancellationToken cancellationToken = default);

    Task RefreshTransportAsync(CancellationToken cancellationToken = default);

    Task SendChunkAsync(
        byte messageType,
        byte[] chunk,
        long fileSize,
        CancellationToken cancellationToken = default);
}
