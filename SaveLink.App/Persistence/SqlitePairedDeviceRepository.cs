using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;

namespace SaveLink.App.Persistence;

public sealed class SqlitePairedDeviceRepository(AppDbContext contexto) : IPairedDeviceRepository
{
    public async Task<DispositivoPareado?> GetByIdAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo não pode ser vazio.", nameof(deviceId));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var entidade = await conexao.Table<PairedDeviceEntity>()
            .Where(item => item.IdDispositivo == deviceId)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        return entidade is null ? null : ToDomain(entidade);
    }

    public async Task<IReadOnlyList<DispositivoPareado>> GetAuthorizedAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var entidades = await conexao.Table<PairedDeviceEntity>()
            .Where(item => item.EstaAutorizado)
            .OrderBy(item => item.NomeDispositivo)
            .ToListAsync()
            .ConfigureAwait(false);

        return entidades.Select(ToDomain).ToArray();
    }

    public async Task UpdateNetworkEndpointAsync(
        Guid deviceId,
        string ipAddress,
        int tcpPort,
        CancellationToken cancellationToken = default)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo não pode ser vazio.", nameof(deviceId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ipAddress);

        if (tcpPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(tcpPort));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var linhasAtualizadas = await conexao.ExecuteAsync(
                "UPDATE PairedDeviceEntity SET EnderecoIpLocal = ?, PortaTcp = ?, UltimaAtividadeUtc = ? WHERE IdDispositivo = ? AND EstaAutorizado = 1",
                ipAddress,
                tcpPort,
                DateTime.UtcNow,
                deviceId)
            .ConfigureAwait(false);

        if (linhasAtualizadas != 1)
        {
            throw new KeyNotFoundException("O dispositivo pareado autorizado não foi encontrado.");
        }
    }

    private static DispositivoPareado ToDomain(PairedDeviceEntity entidade) => new(
        entidade.IdDispositivo,
        entidade.NomeDispositivo,
        entidade.ChavePublica,
        entidade.UltimaAtividadeUtc,
        entidade.EstaAutorizado,
        entidade.EnderecoIpLocal,
        entidade.PortaTcp);
}
