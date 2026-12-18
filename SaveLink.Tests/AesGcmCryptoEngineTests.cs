using System.Security.Cryptography;
using SaveLink.Core.Security;

namespace SaveLink.Tests;

public sealed class AesGcmCryptoEngineTests
{
    private readonly AesGcmCryptoEngine _cryptoEngine = new();
    private readonly byte[] _chave = RandomNumberGenerator.GetBytes(32);
    private readonly byte[] _dadosAssociados = [10, 20, 30, 40];

    [Fact]
    public void EncryptChunk_QuandoDecifradoComMesmaChaveEContexto_DeveRestaurarTextoPlano()
    {
        byte[] textoPlano = [1, 2, 3, 4, 5];

        using var payload = _cryptoEngine.EncryptChunk(textoPlano, _chave, _dadosAssociados);
        using var resultadoDecifrado = _cryptoEngine.DecryptChunk(payload.Memory.Span, _chave, _dadosAssociados);

        Assert.Equal(textoPlano, resultadoDecifrado.Memory.ToArray());
        Assert.Equal(textoPlano.Length + 28, payload.Memory.Length);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(28)]
    public void DecryptChunk_QuandoTagOuCiphertextFoiModificado_DeveLancarAuthenticationTagMismatchException(int indiceByte)
    {
        byte[] textoPlano = [1, 2, 3, 4, 5];
        using var payloadOriginal = _cryptoEngine.EncryptChunk(textoPlano, _chave, _dadosAssociados);
        var payloadModificado = payloadOriginal.Memory.ToArray();
        payloadModificado[indiceByte] ^= 0x01;

        Assert.Throws<AuthenticationTagMismatchException>(
            () => _cryptoEngine.DecryptChunk(payloadModificado, _chave, _dadosAssociados));
    }

    [Fact]
    public void DecryptChunk_QuandoDadosAssociadosDivergem_DeveLancarAuthenticationTagMismatchException()
    {
        byte[] textoPlano = [1, 2, 3, 4, 5];
        byte[] dadosAssociadosDivergentes = [10, 20, 30, 41];
        using var payload = _cryptoEngine.EncryptChunk(textoPlano, _chave, _dadosAssociados);

        Assert.Throws<AuthenticationTagMismatchException>(
            () => _cryptoEngine.DecryptChunk(payload.Memory.Span, _chave, dadosAssociadosDivergentes));
    }

    [Fact]
    public void EncryptChunk_QuandoExecutadoDuasVezes_DeveGerarNoncesDiferentes()
    {
        byte[] textoPlano = [1, 2, 3, 4, 5];
        using var primeiroPayload = _cryptoEngine.EncryptChunk(textoPlano, _chave, _dadosAssociados);
        using var segundoPayload = _cryptoEngine.EncryptChunk(textoPlano, _chave, _dadosAssociados);

        Assert.False(
            primeiroPayload.Memory.Span[..12].SequenceEqual(segundoPayload.Memory.Span[..12]));
    }

    [Fact]
    public void EncryptChunk_QuandoChaveNaoTemTamanhoAES256_DeveLancarArgumentException()
    {
        byte[] chaveInvalida = new byte[16];

        Assert.Throws<ArgumentException>(
            () => _cryptoEngine.EncryptChunk([1, 2, 3], chaveInvalida, _dadosAssociados));
    }
}
