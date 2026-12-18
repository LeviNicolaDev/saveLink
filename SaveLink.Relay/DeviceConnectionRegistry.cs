using System.Collections.Concurrent;

namespace SaveLink.Relay;

public sealed class DeviceConnectionRegistry
{
    private readonly ConcurrentDictionary<string, string> _connectionIdsByDevice = new(StringComparer.Ordinal);

    public bool TryRegister(string deviceId, string connectionId)
    {
        return _connectionIdsByDevice.TryAdd(deviceId, connectionId)
            || _connectionIdsByDevice.TryGetValue(deviceId, out var connectionExistente)
            && connectionExistente == connectionId;
    }

    public bool TryGetConnectionId(string deviceId, out string connectionId)
    {
        return _connectionIdsByDevice.TryGetValue(deviceId, out connectionId!);
    }

    public bool IsRegistered(string deviceId, string connectionId)
    {
        return _connectionIdsByDevice.TryGetValue(deviceId, out var connectionRegistrada)
            && connectionRegistrada == connectionId;
    }

    public void Remove(string deviceId, string connectionId)
    {
        ((ICollection<KeyValuePair<string, string>>)_connectionIdsByDevice)
            .Remove(new KeyValuePair<string, string>(deviceId, connectionId));
    }
}
