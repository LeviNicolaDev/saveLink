using System.Net;
using System.Net.Sockets;
using SaveLink.Core.Network;

namespace SaveLink.Tests;

public sealed class LanTcpTransportTests
{
    [Fact]
    public async Task SendAsync_QuandoPayloadUltrapassaBuffer_DeveTransferirQuadroCompleto()
    {
        await using var listener = new LanTcpListener(0);
        listener.Start();
        var tarefaAceitar = listener.AcceptAsync();
        await using var conexaoCliente = await new LanTcpClient()
            .ConnectAsync(IPAddress.Loopback, listener.Port);
        await using var conexaoServidor = await tarefaAceitar;
        var tamanhoPayload = 256 * 1024 + 31;
        using var origem = new GeneratedPayloadStream(tamanhoPayload);
        using var destino = new PayloadInspectionStream();

        await conexaoCliente.SendAsync(0x2A, origem, (uint)tamanhoPayload);
        var tipoMensagem = await conexaoServidor.ReceiveAsync(destino);

        Assert.Equal(0x2A, tipoMensagem);
        Assert.Equal(tamanhoPayload, destino.Length);
        Assert.Equal((byte)0, destino.FirstByte);
        Assert.Equal((byte)((tamanhoPayload - 1) % 251), destino.LastByte);
    }

    [Fact]
    public async Task ReceiveAsync_QuandoRecebeCabecalhoBigEndian_DeveInterpretarTamanhoETipo()
    {
        await using var listener = new LanTcpListener(0);
        listener.Start();
        using var remetente = new TcpClient();
        var tarefaAceitar = listener.AcceptAsync();
        await remetente.ConnectAsync(IPAddress.Loopback, listener.Port);
        await using var conexaoServidor = await tarefaAceitar;
        using var destino = new MemoryStream();
        var quadro = new byte[] { 0, 0, 0, 3, 0x7F, 10, 20, 30 };

        await remetente.GetStream().WriteAsync(quadro);
        var tipoMensagem = await conexaoServidor.ReceiveAsync(destino);

        Assert.Equal(0x7F, tipoMensagem);
        Assert.Equal(new byte[] { 10, 20, 30 }, destino.ToArray());
    }

    [Fact]
    public async Task ReceiveAsync_QuandoConexaoCaiDurantePayload_DeveLancarFimDeStream()
    {
        await using var listener = new LanTcpListener(0);
        listener.Start();
        using var remetente = new TcpClient();
        var tarefaAceitar = listener.AcceptAsync();
        await remetente.ConnectAsync(IPAddress.Loopback, listener.Port);
        await using var conexaoServidor = await tarefaAceitar;
        using var destino = new MemoryStream();
        var quadroTruncado = new byte[] { 0, 0, 0, 3, 0x7F, 10, 20 };

        await remetente.GetStream().WriteAsync(quadroTruncado);
        remetente.Dispose();

        await Assert.ThrowsAsync<EndOfStreamException>(() => conexaoServidor.ReceiveAsync(destino));
    }

    private sealed class GeneratedPayloadStream(int length) : Stream
    {
        private long _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var bytesRead = (int)Math.Min(count, length - _position);

            for (var index = 0; index < bytesRead; index++)
            {
                buffer[offset + index] = (byte)((_position + index) % 251);
            }

            _position += bytesRead;
            return bytesRead;
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bytesRead = (int)Math.Min(buffer.Length, length - _position);

            for (var index = 0; index < bytesRead; index++)
            {
                buffer.Span[index] = (byte)((_position + index) % 251);
            }

            _position += bytesRead;
            return ValueTask.FromResult(bytesRead);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }
    }

    private sealed class PayloadInspectionStream : Stream
    {
        private long _length;

        public override long Length => _length;

        public byte FirstByte { get; private set; }

        public byte LastByte { get; private set; }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Position
        {
            get => _length;
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (buffer.IsEmpty)
            {
                return;
            }

            if (_length == 0)
            {
                FirstByte = buffer[0];
            }

            LastByte = buffer[^1];
            _length += buffer.Length;
        }

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }
    }
}
