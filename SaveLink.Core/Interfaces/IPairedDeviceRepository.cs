using SaveLink.Core.Domain;

namespace SaveLink.Core.Interfaces;

public interface IPairedDeviceRepository
{
    Task<DispositivoPareado?> GetByIdAsync(Guid deviceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DispositivoPareado>> GetAuthorizedAsync(CancellationToken cancellationToken = default);

    Task UpdateNetworkEndpointAsync(
        Guid deviceId,
        string ipAddress,
        int tcpPort,
        CancellationToken cancellationToken = default);
}
