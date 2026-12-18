using System.Buffers;
using System.Buffers.Binary;
using System.Net.Sockets;

namespace SaveLink.Core.Network;

public sealed class LanTcpConnection : IAsyncDisposable, IDisposable
{
    private const int HeaderLength = sizeof(uint) + sizeof(byte);
    private const int CopyBufferSize = 64 * 1024;
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _receiveLock = new(1, 1);
    private int _disposed;

    internal LanTcpConnection(TcpClient client)
    {
        _client = client;
        _stream = client.GetStream();
    }

    public async Task SendAsync(
        byte messageType,
        Stream payload,
        uint payloadSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (!payload.CanRead)
        {
            throw new ArgumentException("O stream do payload precisa permitir leitura.", nameof(payload));
        }

        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var frameCompleted = false;

        try
        {
            var header = new byte[HeaderLength];
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0, sizeof(uint)), payloadSize);
            header[sizeof(uint)] = messageType;
            await _stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
            await CopyToNetworkStreamAsync(payload, payloadSize, cancellationToken).ConfigureAwait(false);
            frameCompleted = true;
        }
        finally
        {
            if (!frameCompleted)
            {
                Dispose();
            }

            _sendLock.Release();
        }
    }

    public async Task<byte> ReceiveAsync(
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        if (!destination.CanWrite)
        {
            throw new ArgumentException("O stream de destino precisa permitir escrita.", nameof(destination));
        }

        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _receiveLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var frameCompleted = false;

        try
        {
            var header = new byte[HeaderLength];
            await ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
            var payloadSize = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0, sizeof(uint)));
            await CopyFromNetworkStreamAsync(destination, payloadSize, cancellationToken).ConfigureAwait(false);
            frameCompleted = true;
            return header[sizeof(uint)];
        }
        finally
        {
            if (!frameCompleted)
            {
                Dispose();
            }

            _receiveLock.Release();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _client.Dispose();
        }
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task CopyToNetworkStreamAsync(
        Stream payload,
        uint payloadSize,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(CopyBufferSize);

        try
        {
            var remainingBytes = payloadSize;

            while (remainingBytes > 0)
            {
                var bytesToRead = (int)Math.Min((uint)buffer.Length, remainingBytes);
                var bytesRead = await payload.ReadAsync(
                    buffer.AsMemory(0, bytesToRead),
                    cancellationToken).ConfigureAwait(false);

                if (bytesRead == 0)
                {
                    throw new EndOfStreamException("O stream terminou antes do tamanho declarado do payload.");
                }

                await _stream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                remainingBytes -= (uint)bytesRead;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private async Task CopyFromNetworkStreamAsync(
        Stream destination,
        uint payloadSize,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(CopyBufferSize);

        try
        {
            var remainingBytes = payloadSize;

            while (remainingBytes > 0)
            {
                var bytesToRead = (int)Math.Min((uint)buffer.Length, remainingBytes);
                var bytesRead = await _stream.ReadAsync(
                    buffer.AsMemory(0, bytesToRead),
                    cancellationToken).ConfigureAwait(false);

                if (bytesRead == 0)
                {
                    throw new EndOfStreamException("A conexão foi encerrada antes do tamanho declarado do payload.");
                }

                await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                remainingBytes -= (uint)bytesRead;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private async Task ReadExactlyAsync(Memory<byte> destination, CancellationToken cancellationToken)
    {
        var bytesReadTotal = 0;

        while (bytesReadTotal < destination.Length)
        {
            var bytesRead = await _stream.ReadAsync(
                destination[bytesReadTotal..],
                cancellationToken).ConfigureAwait(false);

            if (bytesRead == 0)
            {
                throw new EndOfStreamException("A conexão foi encerrada antes da leitura completa do cabeçalho TCP.");
            }

            bytesReadTotal += bytesRead;
        }
    }
}
