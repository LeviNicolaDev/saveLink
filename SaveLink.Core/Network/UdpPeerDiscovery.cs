using System.Buffers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Security;

namespace SaveLink.Core.Network;

public sealed class UdpPeerDiscovery : IAsyncDisposable
{
    public const int DiscoveryPort = 45990;
    public const string MulticastAddress = "239.255.42.99";
    public static readonly TimeSpan BeaconInterval = TimeSpan.FromSeconds(5);
    private const byte BeaconVersion = 1;
    private const int BeaconDataLength = 37;
    private const int SignatureLength = 32;
    private const int BeaconLength = BeaconDataLength + SignatureLength;
    private static readonly IPAddress GroupAddress = IPAddress.Parse(MulticastAddress);
    private static readonly IPEndPoint GroupEndPoint = new(GroupAddress, DiscoveryPort);
    private readonly Guid _deviceId;
    private readonly int _tcpPort;
    private readonly IPairedDeviceRepository _pairedDeviceRepository;
    private readonly ISecureKeyStore _secureKeyStore;
    private readonly object _syncRoot = new();
    private Socket? _socket;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _runTask;

    public UdpPeerDiscovery(
        Guid deviceId,
        int tcpPort,
        IPairedDeviceRepository pairedDeviceRepository,
        ISecureKeyStore secureKeyStore)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo não pode ser vazio.", nameof(deviceId));
        }

        if (tcpPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(tcpPort));
        }

        ArgumentNullException.ThrowIfNull(pairedDeviceRepository);
        ArgumentNullException.ThrowIfNull(secureKeyStore);
        _deviceId = deviceId;
        _tcpPort = tcpPort;
        _pairedDeviceRepository = pairedDeviceRepository;
        _secureKeyStore = secureKeyStore;
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_syncRoot)
        {
            if (_runTask is not null)
            {
                throw new InvalidOperationException("A descoberta UDP já foi iniciada.");
            }

            var socket = CreateSocket();
            _socket = socket;
            _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _runTask = RunAsync(socket, _cancellationTokenSource.Token);
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task? runTask;

        lock (_syncRoot)
        {
            _cancellationTokenSource?.Cancel();
            runTask = _runTask;
        }

        if (runTask is null)
        {
            return;
        }

        try
        {
            await runTask.ConfigureAwait(false);
        }
        finally
        {
            lock (_syncRoot)
            {
                _socket = null;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
                _runTask = null;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    internal async Task ProcessBeaconAsync(
        ReadOnlyMemory<byte> beacon,
        IPAddress sourceAddress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceAddress);

        if (!TryReadBeacon(beacon, out var dadosBeacon) ||
            dadosBeacon.TargetDeviceId != _deviceId ||
            dadosBeacon.SourceDeviceId == _deviceId)
        {
            return;
        }

        var dispositivo = await _pairedDeviceRepository
            .GetByIdAsync(dadosBeacon.SourceDeviceId, cancellationToken)
            .ConfigureAwait(false);

        if (dispositivo is not { EstaAutorizado: true })
        {
            return;
        }

        var chave = await _secureKeyStore
            .GetSharedKeyAsync(CreateSharedKeyId(dadosBeacon.SourceDeviceId), cancellationToken)
            .ConfigureAwait(false);

        if (chave is null)
        {
            return;
        }

        try
        {
            if (chave.Length != SignatureLength)
            {
                return;
            }

            Span<byte> assinaturaEsperada = stackalloc byte[SignatureLength];
            HMACSHA256.HashData(chave, dadosBeacon.SignedData, assinaturaEsperada);

            if (!CryptographicOperations.FixedTimeEquals(assinaturaEsperada, dadosBeacon.Signature))
            {
                return;
            }

            await _pairedDeviceRepository
                .UpdateNetworkEndpointAsync(
                    dadosBeacon.SourceDeviceId,
                    sourceAddress.ToString(),
                    dadosBeacon.TcpPort,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(chave);
        }
    }

    internal static byte[] CreateBeacon(
        Guid sourceDeviceId,
        Guid targetDeviceId,
        int tcpPort,
        ReadOnlySpan<byte> key)
    {
        if (sourceDeviceId == Guid.Empty || targetDeviceId == Guid.Empty)
        {
            throw new ArgumentException("Os identificadores do beacon não podem ser vazios.");
        }

        if (tcpPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(tcpPort));
        }

        if (key.Length != SignatureLength)
        {
            throw new ArgumentException("A chave compartilhada deve ter 32 bytes.", nameof(key));
        }

        var beacon = new byte[BeaconLength];
        beacon[0] = BeaconVersion;
        sourceDeviceId.TryWriteBytes(beacon.AsSpan(1, 16));
        targetDeviceId.TryWriteBytes(beacon.AsSpan(17, 16));
        BinaryPrimitives.WriteInt32BigEndian(beacon.AsSpan(33, sizeof(int)), tcpPort);
        HMACSHA256.HashData(key, beacon.AsSpan(0, BeaconDataLength), beacon.AsSpan(BeaconDataLength));

        return beacon;
    }

    public static string CreateSharedKeyId(Guid deviceId)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo não pode ser vazio.", nameof(deviceId));
        }

        return $"paired-device-shared-key-{deviceId:N}";
    }

    private static Socket CreateSocket()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        try
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            socket.SetSocketOption(
                SocketOptionLevel.IP,
                SocketOptionName.AddMembership,
                new MulticastOption(GroupAddress));
            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);

            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async Task RunAsync(Socket socket, CancellationToken cancellationToken)
    {
        using var execucaoCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var tarefaEscuta = ListenAsync(socket, execucaoCts.Token);
        var tarefaAnuncio = AnnounceAsync(socket, execucaoCts.Token);

        try
        {
            await Task.WhenAny(tarefaEscuta, tarefaAnuncio).ConfigureAwait(false);
            execucaoCts.Cancel();
            await Task.WhenAll(tarefaEscuta, tarefaAnuncio).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            socket.Dispose();
        }
    }

    private async Task ListenAsync(Socket socket, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BeaconLength);

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var origem = new IPEndPoint(IPAddress.Any, 0);
                var resultado = await socket
                    .ReceiveFromAsync(buffer.AsMemory(0, BeaconLength), SocketFlags.None, origem, cancellationToken)
                    .ConfigureAwait(false);

                if (resultado.RemoteEndPoint is IPEndPoint endpoint)
                {
                    await ProcessBeaconAsync(
                            buffer.AsMemory(0, resultado.ReceivedBytes),
                            endpoint.Address,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private async Task AnnounceAsync(Socket socket, CancellationToken cancellationToken)
    {
        using var temporizador = new PeriodicTimer(BeaconInterval);

        do
        {
            var dispositivos = await _pairedDeviceRepository
                .GetAuthorizedAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var dispositivo in dispositivos)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!dispositivo.EstaAutorizado || dispositivo.IdDispositivo == _deviceId)
                {
                    continue;
                }

                var chave = await _secureKeyStore
                    .GetSharedKeyAsync(CreateSharedKeyId(dispositivo.IdDispositivo), cancellationToken)
                    .ConfigureAwait(false);

                if (chave is null)
                {
                    continue;
                }

                try
                {
                    if (chave.Length != SignatureLength)
                    {
                        continue;
                    }

                    var beacon = CreateBeacon(_deviceId, dispositivo.IdDispositivo, _tcpPort, chave);
                    await socket
                        .SendToAsync(beacon, SocketFlags.None, GroupEndPoint, cancellationToken)
                        .ConfigureAwait(false);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(chave);
                }
            }
        }
        while (await temporizador.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
    }

    private static bool TryReadBeacon(ReadOnlyMemory<byte> beacon, out BeaconData dadosBeacon)
    {
        dadosBeacon = default;

        if (beacon.Length != BeaconLength || beacon.Span[0] != BeaconVersion)
        {
            return false;
        }

        var dadosAssinados = beacon[..BeaconDataLength].ToArray();
        var sourceDeviceId = new Guid(beacon.Span[1..17]);
        var targetDeviceId = new Guid(beacon.Span[17..33]);
        var tcpPort = BinaryPrimitives.ReadInt32BigEndian(beacon.Span[33..BeaconDataLength]);

        if (sourceDeviceId == Guid.Empty || targetDeviceId == Guid.Empty || tcpPort is < 1 or > 65535)
        {
            return false;
        }

        dadosBeacon = new BeaconData(
            sourceDeviceId,
            targetDeviceId,
            tcpPort,
            dadosAssinados,
            beacon[BeaconDataLength..].ToArray());

        return true;
    }

    private readonly record struct BeaconData(
        Guid SourceDeviceId,
        Guid TargetDeviceId,
        int TcpPort,
        byte[] SignedData,
        byte[] Signature);
}
