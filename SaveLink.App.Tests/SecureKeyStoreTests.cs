using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Storage;
using SaveLink.App.Security;

namespace SaveLink.App.Tests;

public sealed class SecureKeyStoreTests
{
    [Fact]
    public async Task GetPrivateKeyAsync_QuandoChaveFoiSalva_DeveLerDoArmazenamentoSeguro()
    {
        var armazenamento = new ArmazenamentoSeguroFalso();
        var cofre = new SecureKeyStore(armazenamento, NullLogger<SecureKeyStore>.Instance);
        var chaveEsperada = new byte[] { 1, 2, 3, 4, 5 };

        await cofre.SavePrivateKeyAsync("dispositivo-a", chaveEsperada);
        var chaveObtida = await cofre.GetPrivateKeyAsync("dispositivo-a");

        Assert.Equal(chaveEsperada, chaveObtida);
        Assert.Equal(Convert.ToBase64String(chaveEsperada), armazenamento.Valores["savelink/private-key/dispositivo-a"]);
    }

    [Fact]
    public async Task GetPrivateKeyAsync_QuandoArmazenamentoFalha_DeveSolicitarNovoPareamentoSemLancarExcecao()
    {
        var armazenamento = new ArmazenamentoSeguroFalso
        {
            FalharLeitura = true,
            FalharRemocaoTotal = true
        };
        var cofre = new SecureKeyStore(armazenamento, NullLogger<SecureKeyStore>.Instance);

        var chaveObtida = await cofre.GetPrivateKeyAsync("dispositivo-a");

        Assert.Null(chaveObtida);
        Assert.Equal(1, armazenamento.ContagemRemocaoTotal);
    }

    [Fact]
    public async Task GetPrivateKeyAsync_QuandoValorArmazenadoNaoEstaEmBase64_DeveSolicitarNovoPareamento()
    {
        var armazenamento = new ArmazenamentoSeguroFalso();
        armazenamento.Valores["savelink/private-key/dispositivo-a"] = "inválido";
        var cofre = new SecureKeyStore(armazenamento, NullLogger<SecureKeyStore>.Instance);

        var chaveObtida = await cofre.GetPrivateKeyAsync("dispositivo-a");

        Assert.Null(chaveObtida);
        Assert.Equal(1, armazenamento.ContagemRemocaoTotal);
    }

    [Fact]
    public async Task GetPrivateKeyAsync_QuandoChaveArmazenadaEstaVazia_DeveSolicitarNovoPareamento()
    {
        var armazenamento = new ArmazenamentoSeguroFalso();
        armazenamento.Valores["savelink/private-key/dispositivo-a"] = string.Empty;
        var cofre = new SecureKeyStore(armazenamento, NullLogger<SecureKeyStore>.Instance);

        var chaveObtida = await cofre.GetPrivateKeyAsync("dispositivo-a");

        Assert.Null(chaveObtida);
        Assert.Equal(1, armazenamento.ContagemRemocaoTotal);
    }

    [Fact]
    public async Task RemoveKeyAsync_QuandoChaveExiste_DeveRemoverSomenteEssaChave()
    {
        var armazenamento = new ArmazenamentoSeguroFalso();
        var cofre = new SecureKeyStore(armazenamento, NullLogger<SecureKeyStore>.Instance);
        await cofre.SavePrivateKeyAsync("dispositivo-a", new byte[] { 1, 2, 3 });
        await cofre.SavePrivateKeyAsync("dispositivo-b", new byte[] { 4, 5, 6 });

        await cofre.RemoveKeyAsync("dispositivo-a");

        Assert.Null(await cofre.GetPrivateKeyAsync("dispositivo-a"));
        Assert.Equal(new byte[] { 4, 5, 6 }, await cofre.GetPrivateKeyAsync("dispositivo-b"));
    }

    private sealed class ArmazenamentoSeguroFalso : ISecureStorage
    {
        public Dictionary<string, string> Valores { get; } = new();

        public bool FalharLeitura { get; init; }

        public bool FalharRemocaoTotal { get; init; }

        public int ContagemRemocaoTotal { get; private set; }

        public Task<string?> GetAsync(string key)
        {
            if (FalharLeitura)
            {
                throw new InvalidOperationException("Falha simulada do armazenamento seguro.");
            }

            Valores.TryGetValue(key, out var valor);

            return Task.FromResult(valor);
        }

        public Task SetAsync(string key, string value)
        {
            Valores[key] = value;

            return Task.CompletedTask;
        }

        public bool Remove(string key)
        {
            return Valores.Remove(key);
        }

        public void RemoveAll()
        {
            ContagemRemocaoTotal++;

            if (FalharRemocaoTotal)
            {
                throw new InvalidOperationException("Falha simulada ao limpar o armazenamento seguro.");
            }

            Valores.Clear();
        }
    }
}
