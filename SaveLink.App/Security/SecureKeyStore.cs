using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using SaveLink.Core.Security;

namespace SaveLink.App.Security;

public sealed class SecureKeyStore(ISecureStorage secureStorage, ILogger<SecureKeyStore> logger) : ISecureKeyStore
{
    private const string StorageKeyPrefix = "savelink/private-key/";
    private const int MaximumStorageValueLength = 8 * 1024;
    private const int MaximumPrivateKeyLength = MaximumStorageValueLength * 3 / 4;

    public async Task SavePrivateKeyAsync(
        string keyId,
        byte[] keyData,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentNullException.ThrowIfNull(keyData);
        cancellationToken.ThrowIfCancellationRequested();
        ValidarTamanhoDaChave(keyId, keyData.Length);

        var chaveCodificada = Convert.ToBase64String(keyData);
        await secureStorage.SetAsync(CriarIdArmazenamento(keyId), chaveCodificada).ConfigureAwait(false);
    }

    public async Task<byte[]?> GetPrivateKeyAsync(
        string keyId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        cancellationToken.ThrowIfCancellationRequested();
        var idArmazenamento = CriarIdArmazenamento(keyId);

        string? chaveCodificada;

        try
        {
            chaveCodificada = await secureStorage.GetAsync(idArmazenamento).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "A chave privada não pôde ser lida; é necessário parear novamente.");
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
                throw new FormatException("O valor armazenado não contém uma chave privada.");
            }

            return chave;
        }
        catch (FormatException exception)
        {
            logger.LogWarning(exception, "A chave privada armazenada está inválida; é necessário parear novamente.");
            LimparArmazenamentoInacessivel();
            return null;
        }
    }

    public Task RemoveKeyAsync(string keyId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        cancellationToken.ThrowIfCancellationRequested();

        secureStorage.Remove(CriarIdArmazenamento(keyId));

        return Task.CompletedTask;
    }

    private static string CriarIdArmazenamento(string keyId)
    {
        var storageKey = $"{StorageKeyPrefix}{keyId}";

        if (storageKey.Length > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(keyId), "O identificador da chave excede o limite do armazenamento seguro.");
        }

        return storageKey;
    }

    private static void ValidarTamanhoDaChave(string keyId, int tamanho)
    {
        CriarIdArmazenamento(keyId);

        if (tamanho is <= 0 or > MaximumPrivateKeyLength)
        {
            throw new ArgumentOutOfRangeException(nameof(tamanho), "O tamanho da chave privada não é suportado pelo armazenamento seguro.");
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
