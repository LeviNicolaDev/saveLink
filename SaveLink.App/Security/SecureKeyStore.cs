using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using SaveLink.Core.Security;

namespace SaveLink.App.Security;

public sealed class SecureKeyStore(ISecureStorage secureStorage, ILogger<SecureKeyStore> logger) : ISecureKeyStore
{
    private const string PrivateKeyStoragePrefix = "savelink/private-key/";
    private const string SharedKeyStoragePrefix = "savelink/shared-key/";
    private const int MaximumStorageValueLength = 8 * 1024;
    private const int MaximumKeyLength = MaximumStorageValueLength * 3 / 4;

    public Task SavePrivateKeyAsync(
        string keyId,
        byte[] keyData,
        CancellationToken cancellationToken = default) =>
        SaveKeyAsync(PrivateKeyStoragePrefix, keyId, keyData, cancellationToken);

    public Task<byte[]?> GetPrivateKeyAsync(
        string keyId,
        CancellationToken cancellationToken = default) =>
        GetKeyAsync(PrivateKeyStoragePrefix, keyId, cancellationToken);

    public Task RemoveKeyAsync(string keyId, CancellationToken cancellationToken = default) =>
        RemoveKeyAsync(PrivateKeyStoragePrefix, keyId, cancellationToken);

    public Task SaveSharedKeyAsync(
        string keyId,
        byte[] keyData,
        CancellationToken cancellationToken = default) =>
        SaveKeyAsync(SharedKeyStoragePrefix, keyId, keyData, cancellationToken);

    public Task<byte[]?> GetSharedKeyAsync(
        string keyId,
        CancellationToken cancellationToken = default) =>
        GetKeyAsync(SharedKeyStoragePrefix, keyId, cancellationToken);

    public Task RemoveSharedKeyAsync(string keyId, CancellationToken cancellationToken = default) =>
        RemoveKeyAsync(SharedKeyStoragePrefix, keyId, cancellationToken);

    private async Task SaveKeyAsync(
        string prefix,
        string keyId,
        byte[] keyData,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentNullException.ThrowIfNull(keyData);
        cancellationToken.ThrowIfCancellationRequested();
        ValidarTamanhoDaChave(prefix, keyId, keyData.Length);

        var chaveCodificada = Convert.ToBase64String(keyData);
        await secureStorage.SetAsync(CriarIdArmazenamento(prefix, keyId), chaveCodificada).ConfigureAwait(false);
    }

    private async Task<byte[]?> GetKeyAsync(string prefix, string keyId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        cancellationToken.ThrowIfCancellationRequested();
        var idArmazenamento = CriarIdArmazenamento(prefix, keyId);

        string? chaveCodificada;

        try
        {
            chaveCodificada = await secureStorage.GetAsync(idArmazenamento).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "A chave segura não pôde ser lida; é necessário parear novamente.");
            LimparArmazenamentoInacessivel();
            return null;
        }

        if (chaveCodificada is null)
        {
            return null;
        }

        try
        {
            if (chaveCodificada.Length > MaximumStorageValueLength)
            {
                throw new FormatException("O valor armazenado excede o tamanho permitido.");
            }

            var chave = Convert.FromBase64String(chaveCodificada);

            if (chave.Length == 0)
            {
                throw new FormatException("O valor armazenado não contém uma chave válida.");
            }

            return chave;
        }
        catch (FormatException exception)
        {
            logger.LogWarning(exception, "A chave segura armazenada está inválida; é necessário parear novamente.");
            LimparArmazenamentoInacessivel();
            return null;
        }
    }

    private Task RemoveKeyAsync(string prefix, string keyId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        cancellationToken.ThrowIfCancellationRequested();
        secureStorage.Remove(CriarIdArmazenamento(prefix, keyId));

        return Task.CompletedTask;
    }

    private static string CriarIdArmazenamento(string prefix, string keyId)
    {
        var storageKey = $"{prefix}{keyId}";

        if (storageKey.Length > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(keyId), "O identificador da chave excede o limite do armazenamento seguro.");
        }

        return storageKey;
    }

    private static void ValidarTamanhoDaChave(string prefix, string keyId, int tamanho)
    {
        CriarIdArmazenamento(prefix, keyId);

        if (tamanho is <= 0 or > MaximumKeyLength)
        {
            throw new ArgumentOutOfRangeException(nameof(tamanho), "O tamanho da chave não é suportado pelo armazenamento seguro.");
        }
    }

    private void LimparArmazenamentoInacessivel()
    {
        try
        {
            secureStorage.RemoveAll();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Não foi possível limpar o armazenamento seguro; o pareamento precisa ser refeito.");
        }
    }
}
