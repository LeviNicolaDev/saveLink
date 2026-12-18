using System.Security.Cryptography;
using System.Text.Json;
using SaveLink.Core.Security;

namespace SaveLink.Tests;

public sealed class DeviceKeyExchangeTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void DeriveSharedKey_QuandoDispositivosPareiam_DeveDerivarChavesIdenticas()
    {
        using var dispositivoA = CriarDispositivo("A");
        using var dispositivoB = CriarDispositivo("B");
        var qrA = dispositivoA.CreatePairingQrPayload();
        var qrB = dispositivoB.CreatePairingQrPayload();
        var chaveA = dispositivoA.DeriveSharedKey(qrB, LerPayload(qrB).OneTimePin);
        var chaveB = dispositivoB.DeriveSharedKey(qrA, LerPayload(qrA).OneTimePin);

        try
        {
            Assert.Equal(32, chaveA.Length);
            Assert.Equal(chaveA, chaveB);
            Assert.True(dispositivoA.IsPaired);
            Assert.True(dispositivoB.IsPaired);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(chaveA);
            CryptographicOperations.ZeroMemory(chaveB);
        }
    }

    [Fact]
    public void CreatePairingQrPayload_QuandoGerado_DeveConterIdentidadeChavePinEExpiracao()
    {
        using var dispositivo = CriarDispositivo("Celular");

        var payload = LerPayload(dispositivo.CreatePairingQrPayload());

        Assert.Equal(dispositivo.DeviceId, payload.DeviceId);
        Assert.Equal(dispositivo.DeviceName, payload.DeviceName);
        Assert.Equal(dispositivo.OneTimePin, payload.OneTimePin);
        Assert.Equal(6, payload.OneTimePin.Length);
        Assert.All(payload.OneTimePin, caractere => Assert.InRange(caractere, '0', '9'));
        Assert.False(string.IsNullOrWhiteSpace(payload.PublicKey));
        Assert.True(payload.ExpiresAtUtc > DateTimeOffset.UtcNow);
    }

    [Fact]
    public void DeriveSharedKey_QuandoPinIncorreto_DeveRejeitarAntesDeImportarChavePublica()
    {
        using var dispositivo = CriarDispositivo("A");
        var payloadInvalido = new DevicePairingQrPayload(
            Guid.NewGuid(),
            "B",
            "%%%",
            "123456",
            DateTimeOffset.UtcNow.AddMinutes(1));
        var qrInvalido = JsonSerializer.Serialize(payloadInvalido, JsonOptions);

        var excecao = Assert.Throws<CryptographicException>(
            () => dispositivo.DeriveSharedKey(qrInvalido, "654321"));

        Assert.Contains("PIN", excecao.Message);
        Assert.False(dispositivo.IsPaired);
    }

    [Fact]
    public void DeriveSharedKey_QuandoPinCorretoAposTentativaInvalida_DevePermitirPareamento()
    {
        using var dispositivoA = CriarDispositivo("A");
        using var dispositivoB = CriarDispositivo("B");
        var qrA = dispositivoA.CreatePairingQrPayload();
        var qrB = dispositivoB.CreatePairingQrPayload();
        var pinIncorreto = CriarPinIncorreto(LerPayload(qrB).OneTimePin);

        Assert.Throws<CryptographicException>(
            () => dispositivoA.DeriveSharedKey(qrB, pinIncorreto));

        var chaveA = dispositivoA.DeriveSharedKey(qrB, LerPayload(qrB).OneTimePin);
        var chaveB = dispositivoB.DeriveSharedKey(qrA, LerPayload(qrA).OneTimePin);

        try
        {
            Assert.Equal(chaveA, chaveB);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(chaveA);
            CryptographicOperations.ZeroMemory(chaveB);
        }
    }

    [Fact]
    public void DeriveSharedKey_QuandoQrExpirou_DeveRejeitarSemConsumirDispositivo()
    {
        using var dispositivoA = CriarDispositivo("A");
        using var dispositivoB = CriarDispositivo("B");
        var payloadExpirado = LerPayload(dispositivoB.CreatePairingQrPayload()) with
        {
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(-1)
        };
        var qrExpirado = JsonSerializer.Serialize(payloadExpirado, JsonOptions);

        Assert.Throws<CryptographicException>(
            () => dispositivoA.DeriveSharedKey(qrExpirado, payloadExpirado.OneTimePin));
        Assert.False(dispositivoA.IsPaired);
    }

    [Fact]
    public void DeriveSharedKey_QuandoPareamentoConcluido_DeveInvalidarNovasTentativas()
    {
        using var dispositivoA = CriarDispositivo("A");
        using var dispositivoB = CriarDispositivo("B");
        var qrA = dispositivoA.CreatePairingQrPayload();
        var qrB = dispositivoB.CreatePairingQrPayload();
        var chave = dispositivoA.DeriveSharedKey(qrB, LerPayload(qrB).OneTimePin);

        CryptographicOperations.ZeroMemory(chave);

        Assert.Throws<InvalidOperationException>(
            () => dispositivoA.CreatePairingQrPayload());
        Assert.Throws<InvalidOperationException>(
            () => dispositivoA.DeriveSharedKey(qrB, LerPayload(qrB).OneTimePin));
    }

    private static DeviceKeyExchange CriarDispositivo(string nome)
    {
        return new DeviceKeyExchange(Guid.NewGuid(), nome);
    }

    private static string CriarPinIncorreto(string pin)
    {
        return pin[0] == '0' ? $"1{pin[1..]}" : $"0{pin[1..]}";
    }

    private static DevicePairingQrPayload LerPayload(string qrPayload)
    {
        return JsonSerializer.Deserialize<DevicePairingQrPayload>(qrPayload, JsonOptions)
            ?? throw new InvalidOperationException("O QR de teste não foi desserializado.");
    }
}
