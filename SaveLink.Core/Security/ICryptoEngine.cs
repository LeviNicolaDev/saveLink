using System.Buffers;

namespace SaveLink.Core.Security;

public interface ICryptoEngine
{
    IMemoryOwner<byte> EncryptChunk(
        ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> associatedData);

    IMemoryOwner<byte> DecryptChunk(
        ReadOnlySpan<byte> payload,
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> associatedData);
}
