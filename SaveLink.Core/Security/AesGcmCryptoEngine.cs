using System.Buffers;
using System.Security.Cryptography;

namespace SaveLink.Core.Security;

public sealed class AesGcmCryptoEngine : ICryptoEngine
{
    private const int KeyLengthBytes = 32;
    private const int NonceLengthBytes = 12;
    private const int TagLengthBytes = 16;
    private const int PayloadHeaderLengthBytes = NonceLengthBytes + TagLengthBytes;

    public IMemoryOwner<byte> EncryptChunk(
        ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> associatedData)
    {
        ValidarChave(key);
        var tamanhoPayload = checked(PayloadHeaderLengthBytes + plaintext.Length);
        var bufferProprietario = AlugarBuffer(tamanhoPayload);
        var operacaoConcluida = false;

        try
        {
            var payload = bufferProprietario.Memory.Span;
            var nonce = payload[..NonceLengthBytes];
            var tag = payload.Slice(NonceLengthBytes, TagLengthBytes);
            var ciphertext = payload[PayloadHeaderLengthBytes..];
            RandomNumberGenerator.Fill(nonce);

            using var aesGcm = new AesGcm(key, TagLengthBytes);
            aesGcm.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
            operacaoConcluida = true;

            return bufferProprietario;
        }
        finally
        {
            if (!operacaoConcluida)
            {
                bufferProprietario.Dispose();
            }
        }
    }

    public IMemoryOwner<byte> DecryptChunk(
        ReadOnlySpan<byte> payload,
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> associatedData)
    {
        ValidarChave(key);

        if (payload.Length < PayloadHeaderLengthBytes)
        {
            throw new ArgumentException("O payload criptografado está incompleto.", nameof(payload));
        }

        var tamanhoTextoPlano = payload.Length - PayloadHeaderLengthBytes;
        var bufferProprietario = AlugarBuffer(tamanhoTextoPlano);
        var operacaoConcluida = false;

        try
        {
            var nonce = payload[..NonceLengthBytes];
            var tag = payload.Slice(NonceLengthBytes, TagLengthBytes);
            var ciphertext = payload[PayloadHeaderLengthBytes..];
            var plaintext = bufferProprietario.Memory.Span;

            using var aesGcm = new AesGcm(key, TagLengthBytes);
            aesGcm.Decrypt(nonce, ciphertext, tag, plaintext, associatedData);
            operacaoConcluida = true;

            return bufferProprietario;
        }
        finally
        {
            if (!operacaoConcluida)
            {
                bufferProprietario.Dispose();
            }
        }
    }

    private static void ValidarChave(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeyLengthBytes)
        {
            throw new ArgumentException("A chave AES-256 deve conter exatamente 32 bytes.", nameof(key));
        }
    }

    private static PooledCryptoBuffer AlugarBuffer(int comprimento)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(comprimento);

        return new PooledCryptoBuffer(buffer, comprimento);
    }

    private sealed class PooledCryptoBuffer(byte[] buffer, int comprimento) : IMemoryOwner<byte>
    {
        private byte[]? _buffer = buffer;

        public Memory<byte> Memory =>
            (_buffer ?? throw new ObjectDisposedException(nameof(PooledCryptoBuffer))).AsMemory(0, comprimento);

        public void Dispose()
        {
            var bufferParaRetornar = Interlocked.Exchange(ref _buffer, null);

            if (bufferParaRetornar is not null)
            {
                ArrayPool<byte>.Shared.Return(bufferParaRetornar, clearArray: true);
            }
        }
    }
}
