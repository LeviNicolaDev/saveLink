namespace SaveLink.Core.Network;

public interface IRelayTransportClient : IAsyncDisposable
{
    Task ConnectAsync(
        Uri relayUri,
        Guid localDeviceId,
        CancellationToken cancellationToken = default);

    Task ForwardEnvelopeAsync(
        Guid targetDeviceId,
        byte messageType,
        byte[] payload,
        CancellationToken cancellationToken = default);
}
