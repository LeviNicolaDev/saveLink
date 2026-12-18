using System.Net;
using System.Net.Sockets;

namespace SaveLink.Core.Network;

public sealed class LanTcpListener : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _shutdownTokenSource = new();
    private int _started;
    private int _disposed;

    public LanTcpListener(int port)
    {
        if (port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        _listener = new TcpListener(IPAddress.Any, port);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("O listener TCP já foi iniciado.");
        }

        try
        {
            _listener.Start();
        }
        catch
        {
            Volatile.Write(ref _started, 0);
            throw;
        }
    }

    public async Task<LanTcpConnection> AcceptAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (Volatile.Read(ref _started) == 0)
        {
            throw new InvalidOperationException("O listener TCP ainda não foi iniciado.");
        }

        using var acceptTokenSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _shutdownTokenSource.Token);

        try
        {
            var client = await _listener.AcceptTcpClientAsync(acceptTokenSource.Token).ConfigureAwait(false);
            return new LanTcpConnection(client);
        }
        catch (SocketException exception) when (_shutdownTokenSource.IsCancellationRequested)
        {
            throw new OperationCanceledException("O listener TCP foi encerrado.", exception);
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _shutdownTokenSource.Cancel();
            _listener.Stop();
            _shutdownTokenSource.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}
