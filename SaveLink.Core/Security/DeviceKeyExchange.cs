using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SaveLink.Core.Security;

public sealed class DeviceKeyExchange : IDisposable
{
    private const int SharedKeyLengthBytes = 32;
    private const int PinLength = 6;
    private const int MaximumQrPayloadLength = 4096;
    private const int MaximumPublicKeyLength = 1024;
    private const string P256CurveOid = "1.2.840.10045.3.1.7";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly byte[] HkdfInfo = "saveLink/device-pairing/v1"u8.ToArray();
    private readonly object _syncRoot = new();
    private readonly byte[] _publicKey;
    private readonly DateTimeOffset _expiresAtUtc;
    private readonly string _qrPayload;
    private ECDiffieHellman? _privateKey;
    private bool _isPaired;
    private bool _isDisposed;

    public DeviceKeyExchange(Guid deviceId, string deviceName, TimeSpan? qrValidity = null)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do dispositivo não pode ser vazio.", nameof(deviceId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(deviceName);
        var validity = qrValidity ?? TimeSpan.FromMinutes(5);

        if (validity <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(qrValidity), "A validade do QR deve ser positiva.");
        }

        DeviceId = deviceId;
        DeviceName = deviceName;
        OneTimePin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        _expiresAtUtc = DateTimeOffset.UtcNow.Add(validity);
        _privateKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        _publicKey = _privateKey.ExportSubjectPublicKeyInfo();
        _qrPayload = JsonSerializer.Serialize(
            new DevicePairingQrPayload(
                DeviceId,
                DeviceName,
                Convert.ToBase64String(_publicKey),
                OneTimePin,
                _expiresAtUtc),
            JsonOptions);
    }

    public Guid DeviceId { get; }

    public string DeviceName { get; }

    public string OneTimePin { get; }

    public bool IsPaired
    {
        get
        {
            lock (_syncRoot)
            {
                return _isPaired;
            }
        }
    }

    public string CreatePairingQrPayload()
    {
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_isPaired)
            {
                throw new InvalidOperationException("O QR de pareamento já foi consumido.");
            }

            if (_expiresAtUtc <= DateTimeOffset.UtcNow)
            {
                throw new CryptographicException("O QR de pareamento expirou.");
            }

            return _qrPayload;
        }
    }

    public byte[] DeriveSharedKey(string qrPayload, string oneTimePin)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(qrPayload);
        ArgumentException.ThrowIfNullOrWhiteSpace(oneTimePin);

        if (qrPayload.Length > MaximumQrPayloadLength)
        {
            throw new ArgumentOutOfRangeException(nameof(qrPayload), "O payload do QR excede o tamanho permitido.");
        }

        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_isPaired)
            {
                throw new InvalidOperationException("Este dispositivo já foi pareado.");
            }

            if (_expiresAtUtc <= DateTimeOffset.UtcNow)
            {
                throw new CryptographicException("O QR de pareamento local expirou.");
            }

            var payload = DesserializarPayload(qrPayload);
            ValidarPayload(payload);
            ValidarPin(payload.OneTimePin, oneTimePin);

            if (payload.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                throw new CryptographicException("O QR de pareamento remoto expirou.");
            }

            if (payload.DeviceId == DeviceId)
            {
                throw new CryptographicException("Um dispositivo não pode parear consigo mesmo.");
            }

            var chavePublicaRemota = DecodificarChavePublica(payload.PublicKey);
            using var ecdhRemoto = ECDiffieHellman.Create();
            ecdhRemoto.ImportSubjectPublicKeyInfo(chavePublicaRemota, out var bytesConsumidos);

            if (bytesConsumidos != chavePublicaRemota.Length ||
                ecdhRemoto.ExportParameters(includePrivateParameters: false).Curve.Oid.Value != P256CurveOid)
            {
                throw new CryptographicException("A chave pública remota não é uma chave ECDH P-256 válida.");
            }

            using var chavePublicaRemotaEcdh = ecdhRemoto.PublicKey;
            var chavePrivada = _privateKey ?? throw new InvalidOperationException("A chave privada de pareamento não está disponível.");
            var segredoCompartilhado = chavePrivada.DeriveRawSecretAgreement(chavePublicaRemotaEcdh);

            try
            {
                var chaveDerivada = DerivarChaveSimetrica(segredoCompartilhado, chavePublicaRemota);
                _isPaired = true;
                chavePrivada.Dispose();
                _privateKey = null;

                return chaveDerivada;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(segredoCompartilhado);
            }
        }
    }

    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_isDisposed)
            {
                return;
            }

            _privateKey?.Dispose();
            _privateKey = null;
            _isDisposed = true;
        }
    }

    private static DevicePairingQrPayload DesserializarPayload(string qrPayload)
    {
        try
        {
            return JsonSerializer.Deserialize<DevicePairingQrPayload>(qrPayload, JsonOptions)
                ?? throw new ArgumentException("O payload do QR está vazio.", nameof(qrPayload));
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("O payload do QR não contém um formato válido.", nameof(qrPayload), exception);
        }
    }

    private static void ValidarPayload(DevicePairingQrPayload payload)
    {
        if (payload.DeviceId == Guid.Empty ||
            string.IsNullOrWhiteSpace(payload.DeviceName) ||
            string.IsNullOrWhiteSpace(payload.PublicKey) ||
            payload.PublicKey.Length > MaximumPublicKeyLength ||
            !EhPinValido(payload.OneTimePin))
        {
            throw new CryptographicException("O payload do QR contém dados inválidos.");
        }
    }

    private static void ValidarPin(string pinEsperado, string pinInformado)
    {
        if (!EhPinValido(pinInformado) ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(pinEsperado),
                Encoding.ASCII.GetBytes(pinInformado)))
        {
            throw new CryptographicException("O PIN de pareamento é inválido.");
        }
    }

    private static bool EhPinValido(string pin)
    {
        return pin is { Length: PinLength } && pin.All(char.IsAsciiDigit);
    }

    private static byte[] DecodificarChavePublica(string publicKey)
    {
        try
        {
            return Convert.FromBase64String(publicKey);
        }
        catch (FormatException exception)
        {
            throw new CryptographicException("A chave pública do QR não está em Base64 válido.", exception);
        }
    }

    private byte[] DerivarChaveSimetrica(ReadOnlySpan<byte> segredoCompartilhado, ReadOnlySpan<byte> chavePublicaRemota)
    {
        var chaveDerivada = new byte[SharedKeyLengthBytes];
        var derivacaoConcluida = false;

        try
        {
            Span<byte> salt = stackalloc byte[_publicKey.Length + chavePublicaRemota.Length];

            if (_publicKey.AsSpan().SequenceCompareTo(chavePublicaRemota) <= 0)
            {
                _publicKey.CopyTo(salt);
                chavePublicaRemota.CopyTo(salt[_publicKey.Length..]);
            }
            else
            {
                chavePublicaRemota.CopyTo(salt);
                _publicKey.CopyTo(salt[chavePublicaRemota.Length..]);
            }

            HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                segredoCompartilhado,
                chaveDerivada,
                salt,
                HkdfInfo);
            derivacaoConcluida = true;

            return chaveDerivada;
        }
        finally
        {
            if (!derivacaoConcluida)
            {
                CryptographicOperations.ZeroMemory(chaveDerivada);
            }
        }
    }
}
