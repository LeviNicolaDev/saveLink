namespace SaveLink.Core.Security;

public interface ISecureKeyStore
{
    Task SavePrivateKeyAsync(string keyId, byte[] keyData, CancellationToken cancellationToken = default);

    Task<byte[]?> GetPrivateKeyAsync(string keyId, CancellationToken cancellationToken = default);

    Task RemoveKeyAsync(string keyId, CancellationToken cancellationToken = default);

    Task SaveSharedKeyAsync(string keyId, byte[] keyData, CancellationToken cancellationToken = default);

    Task<byte[]?> GetSharedKeyAsync(string keyId, CancellationToken cancellationToken = default);

    Task RemoveSharedKeyAsync(string keyId, CancellationToken cancellationToken = default);
}
