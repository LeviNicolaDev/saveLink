using System.Net;
using System.Net.Sockets;
using SaveLink.Core.Interfaces;

namespace SaveLink.Core.Network;

public sealed class HybridTransportRouter : ITransportRouter
{
    public const long RelayFileSizeLimit = 500L * 1024 * 1024;
    private static readonly TimeSpan DefaultLanConnectionTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan DefaultLanRetryInterval = TimeSpan.FromSeconds(5);
    private readonly LanTcpClient _lanTcpClient;
    private readonly IPairedDeviceRepository _pairedDeviceRepository;
    private readonly IRelayTransportClient _relayTransportClient;
    private readonly Uri _relayUri;
    private readonly Guid _localDeviceId;
    private readonly TimeSpan _lanConnectionTimeout;
    private readonly TimeSpan _lanRetryInterval;
    private readonly SemaphoreSlim _routeLock = new(1, 1);
    private CancellationTokenSource? _monitoringCancellationTokenSource;
    private Task? _monitoringTask;
    private LanTcpConnection? _lanConnection;
    private Guid? _remoteDeviceId;
    private int _activeTransport = -1;
    private bool _relayConnected;
    private int _disposed;

    public HybridTransportRouter(
        LanTcpClient lanTcpClient,
        IPairedDeviceRepository pairedDeviceRepository,
        IRelayTransportClient relayTransportClient,
        Uri relayUri,
        Guid localDeviceId,
        TimeSpan? lanConnectionTimeout = null,
        TimeSpan? lanRetryInterval = null)
    {
        ArgumentNullException.ThrowIfNull(lanTcpClient);
        ArgumentNullException.ThrowIfNull(pairedDeviceRepository);
        ArgumentNullException.ThrowIfNull(relayTransportClient);
        ArgumentNullException.ThrowIfNull(relayUri);

        if (!relayUri.IsAbsoluteUri)
        {
            throw new ArgumentException("A URL do Relay deve ser absoluta.", nameof(relayUri));
        }

        if (localDeviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo local não pode ser vazio.", nameof(localDeviceId));
        }

        _lanConnectionTimeout = ValidarIntervalo(lanConnectionTimeout ?? DefaultLanConnectionTimeout, nameof(lanConnectionTimeout));
        _lanRetryInterval = ValidarIntervalo(lanRetryInterval ?? DefaultLanRetryInterval, nameof(lanRetryInterval));
        _lanTcpClient = lanTcpClient;
        _pairedDeviceRepository = pairedDeviceRepository;
        _relayTransportClient = relayTransportClient;
        _relayUri = relayUri;
        _localDeviceId = localDeviceId;
    }

    public TransportType? ActiveTransport
    {
        get
        {
            var tipoTransporte = Volatile.Read(ref _activeTransport);
            return tipoTransporte < 0 ? null : (TransportType)tipoTransporte;
        }
    }

    public async Task ConnectAsync(Guid remoteDeviceId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (remoteDeviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo remoto não pode ser vazio.", nameof(remoteDeviceId));
        }

        await _routeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_remoteDeviceId is not null && _remoteDeviceId != remoteDeviceId)
            {
                throw new InvalidOperationException("Este roteador já está associado a outro dispositivo remoto.");
            }

            if (ActiveTransport is not null)
            {
                throw new InvalidOperationException("O roteador já está conectado.");
            }

            _remoteDeviceId = remoteDeviceId;
            _lanConnection = await TentarConectarLanAsync(cancellationToken).ConfigureAwait(false);

            if (_lanConnection is not null)
            {
                DefinirTransporteAtivo(TransportType.LAN);
            }
            else
            {
                await AtivarRelayAsync(cancellationToken).ConfigureAwait(false);
            }

            IniciarMonitoramentoLan();
        }
        finally
        {
            _routeLock.Release();
        }
    }

    public async Task RefreshTransportAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _routeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (ActiveTransport != TransportType.Relay || _remoteDeviceId is null)
            {
                return;
            }

            var conexaoLan = await TentarConectarLanAsync(cancellationToken).ConfigureAwait(false);

            if (conexaoLan is null)
            {
                return;
            }

            _lanConnection = conexaoLan;
            DefinirTransporteAtivo(TransportType.LAN);
        }
        finally
        {
            _routeLock.Release();
        }
    }

    public async Task SendChunkAsync(
        byte messageType,
        byte[] chunk,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(chunk);

        if (fileSize < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fileSize));
        }

        await _routeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var transporteAtivo = ActiveTransport
                ?? throw new InvalidOperationException("O roteador ainda não está conectado a um dispositivo remoto.");

            if (transporteAtivo == TransportType.LAN)
            {
                try
                {
                    await EnviarPelaLanAsync(messageType, chunk, cancellationToken).ConfigureAwait(false);
                    return;
                }
                catch (Exception exception) when (exception is IOException or SocketException)
                {
                    await AtivarRelayAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            ValidarTamanhoRelay(fileSize);
            await _relayTransportClient
                .ForwardEnvelopeAsync(_remoteDeviceId!.Value, messageType, chunk, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _routeLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _monitoringCancellationTokenSource?.Cancel();

        try
        {
            if (_monitoringTask is not null)
            {
                await _monitoringTask.ConfigureAwait(false);
            }
        }
        finally
        {
            await _routeLock.WaitAsync().ConfigureAwait(false);

            try
            {
                _lanConnection?.Dispose();
                _lanConnection = null;
                Volatile.Write(ref _activeTransport, -1);
                await _relayTransportClient.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                _routeLock.Release();
                _monitoringCancellationTokenSource?.Dispose();
            }
        }
    }

    private async Task<LanTcpConnection?> TentarConectarLanAsync(CancellationToken cancellationToken)
    {
        var dispositivo = await _pairedDeviceRepository
            .GetByIdAsync(_remoteDeviceId!.Value, cancellationToken)
            .ConfigureAwait(false);

        if (dispositivo is not { EstaAutorizado: true, EnderecoIpLocal: not null, PortaTcp: not null } ||
            dispositivo.PortaTcp is < 1 or > 65535 ||
            !IPAddress.TryParse(dispositivo.EnderecoIpLocal, out var enderecoIp))
        {
            return null;
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_lanConnectionTimeout);

        try
        {
            return await _lanTcpClient
                .ConnectAsync(enderecoIp, dispositivo.PortaTcp.Value, timeoutCts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private async Task EnviarPelaLanAsync(
        byte messageType,
        byte[] chunk,
        CancellationToken cancellationToken)
    {
        var conexao = _lanConnection
            ?? throw new InvalidOperationException("A conexão LAN ativa não está disponível.");
        using var payload = new MemoryStream(chunk, writable: false);
        await conexao.SendAsync(messageType, payload, (uint)chunk.Length, cancellationToken).ConfigureAwait(false);
    }

    private async Task AtivarRelayAsync(CancellationToken cancellationToken)
    {
        _lanConnection?.Dispose();
        _lanConnection = null;
        Volatile.Write(ref _activeTransport, -1);

        if (!_relayConnected)
        {
            await _relayTransportClient
                .ConnectAsync(_relayUri, _localDeviceId, cancellationToken)
                .ConfigureAwait(false);
            _relayConnected = true;
        }

        DefinirTransporteAtivo(TransportType.Relay);
    }

    private void IniciarMonitoramentoLan()
    {
        if (_monitoringTask is not null)
        {
            return;
        }

        _monitoringCancellationTokenSource = new CancellationTokenSource();
        _monitoringTask = MonitorarLanAsync(_monitoringCancellationTokenSource.Token);
    }

    private async Task MonitorarLanAsync(CancellationToken cancellationToken)
    {
        using var temporizador = new PeriodicTimer(_lanRetryInterval);

        try
        {
            while (await temporizador.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await RefreshTransportAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static void ValidarTamanhoRelay(long fileSize)
    {
        if (fileSize > RelayFileSizeLimit)
        {
            throw new InvalidOperationException(
                "Arquivos acima de 500 MB não podem ser enviados pelo Relay. Conecte os dispositivos à mesma rede LAN.");
        }
    }

    private void DefinirTransporteAtivo(TransportType tipoTransporte)
    {
        Volatile.Write(ref _activeTransport, (int)tipoTransporte);
    }

    private static TimeSpan ValidarIntervalo(TimeSpan intervalo, string nomeParametro)
    {
        if (intervalo <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nomeParametro);
        }

        return intervalo;
    }
}
