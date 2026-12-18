using Microsoft.AspNetCore.SignalR;

namespace SaveLink.Relay;

public sealed class SyncRelayHub(DeviceConnectionRegistry connectionRegistry) : Hub
{
    private static readonly object DeviceIdContextKey = new();

    public Task RegisterDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            throw new HubException("Device ID is required.");
        }

        if (Context.Items.TryGetValue(DeviceIdContextKey, out var existingDeviceId)
            && existingDeviceId is string registeredDeviceId
            && registeredDeviceId != deviceId)
        {
            throw new HubException("This connection is already registered.");
        }

        if (!connectionRegistry.TryRegister(deviceId, Context.ConnectionId))
        {
            throw new HubException("Device is already connected.");
        }

        Context.Items[DeviceIdContextKey] = deviceId;
        return Task.CompletedTask;
    }

    public async Task ForwardEnvelope(string targetDeviceId, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (!Context.Items.TryGetValue(DeviceIdContextKey, out var senderDeviceId)
            || senderDeviceId is not string registeredDeviceId
            || !connectionRegistry.IsRegistered(registeredDeviceId, Context.ConnectionId))
        {
            throw new HubException("Register this connection before forwarding an envelope.");
        }

        if (!connectionRegistry.TryGetConnectionId(targetDeviceId, out var targetConnectionId))
        {
            throw new HubException("Target device is not connected.");
        }

        await Clients.Client(targetConnectionId).SendAsync(
            "EnvelopeReceived",
            payload,
            Context.ConnectionAborted);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(DeviceIdContextKey, out var deviceId)
            && deviceId is string registeredDeviceId)
        {
            connectionRegistry.Remove(registeredDeviceId, Context.ConnectionId);
        }

        return base.OnDisconnectedAsync(exception);
    }
}
