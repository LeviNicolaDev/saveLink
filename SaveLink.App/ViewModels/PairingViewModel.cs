using System.Security.Cryptography;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using SaveLink.App.Localization;
using SaveLink.App.Views;
using SaveLink.Core.Security;
using ZXing.Net.Maui;

namespace SaveLink.App.ViewModels;

public sealed partial class PairingViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly DeviceKeyExchange _deviceKeyExchange;
    private readonly ISecureKeyStore _secureKeyStore;
    private readonly ILogger<PairingViewModel> _logger;
    private readonly SemaphoreSlim _pairingGate = new(1, 1);

    private string _statusMessage = string.Empty;
    private string _cameraMessage = string.Empty;
    private string _manualQrPayload = string.Empty;
    private string _manualPin = string.Empty;
    private bool _isQrTabSelected = true;
    private bool _isPairTabSelected;
    private bool _isScannerVisible;
    private bool _isProcessing;
    private bool _isPaired;

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public string CameraMessage
    {
        get => _cameraMessage;
        private set
        {
            if (SetProperty(ref _cameraMessage, value))
            {
                OnPropertyChanged(nameof(HasCameraMessage));
            }
        }
    }

    public string ManualQrPayload
    {
        get => _manualQrPayload;
        set => SetProperty(ref _manualQrPayload, value);
    }

    public string ManualPin
    {
        get => _manualPin;
        set => SetProperty(ref _manualPin, value);
    }

    public bool IsQrTabSelected
    {
        get => _isQrTabSelected;
        private set => SetProperty(ref _isQrTabSelected, value);
    }

    public bool IsPairTabSelected
    {
        get => _isPairTabSelected;
        private set => SetProperty(ref _isPairTabSelected, value);
    }

    public bool IsScannerVisible
    {
        get => _isScannerVisible;
        private set => SetProperty(ref _isScannerVisible, value);
    }

    public bool IsProcessing
    {
        get => _isProcessing;
        private set
        {
            if (SetProperty(ref _isProcessing, value))
            {
                OnPropertyChanged(nameof(CanStartManualPairing));
            }
        }
    }

    public bool IsPaired
    {
        get => _isPaired;
        private set
        {
            if (SetProperty(ref _isPaired, value))
            {
                OnPropertyChanged(nameof(CanStartManualPairing));
            }
        }
    }

    public PairingViewModel(
        DeviceKeyExchange deviceKeyExchange,
        ISecureKeyStore secureKeyStore,
        ILogger<PairingViewModel> logger)
    {
        _deviceKeyExchange = deviceKeyExchange;
        _secureKeyStore = secureKeyStore;
        _logger = logger;
        PairingQrPayload = deviceKeyExchange.CreatePairingQrPayload();
        OneTimePin = deviceKeyExchange.OneTimePin;
    }

    public string PairingQrPayload { get; }

    public string OneTimePin { get; }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public bool HasCameraMessage => !string.IsNullOrWhiteSpace(CameraMessage);

    public bool CanStartManualPairing => !IsProcessing && !IsPaired;

    [RelayCommand]
    private void SelecionarAbaQr()
    {
        IsQrTabSelected = true;
        IsPairTabSelected = false;
        IsScannerVisible = false;
        CameraMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SelecionarAbaLeituraAsync()
    {
        IsQrTabSelected = false;
        IsPairTabSelected = true;
        IsScannerVisible = false;

        if (!BarcodeScanning.IsSupported)
        {
            CameraMessage = LocalizedStringExtension.ObterTexto("Pairing_CameraUnavailable");
            return;
        }

        var permissao = await Permissions.CheckStatusAsync<Permissions.Camera>();

        if (permissao != PermissionStatus.Granted)
        {
            permissao = await Permissions.RequestAsync<Permissions.Camera>();
        }

        IsScannerVisible = permissao == PermissionStatus.Granted;
        CameraMessage = IsScannerVisible
            ? string.Empty
            : LocalizedStringExtension.ObterTexto("Pairing_CameraPermissionDenied");
    }

    [RelayCommand]
    private async Task ParearManualmenteAsync()
    {
        if (string.IsNullOrWhiteSpace(ManualQrPayload))
        {
            StatusMessage = LocalizedStringExtension.ObterTexto("Pairing_ManualQrRequired");
            return;
        }

        if (!EhPinValido(ManualPin))
        {
            StatusMessage = LocalizedStringExtension.ObterTexto("Pairing_InvalidPin");
            return;
        }

        await ProcessarPareamentoAsync(ManualQrPayload, ManualPin);
    }

    [RelayCommand]
    private Task ProcessarQrLidoAsync(BarcodeDetectionEventArgs eventArgs)
    {
        var qrPayload = eventArgs.Results.FirstOrDefault()?.Value;

        if (string.IsNullOrWhiteSpace(qrPayload))
        {
            return Task.CompletedTask;
        }

        return MainThread.InvokeOnMainThreadAsync(() => ProcessarQrLidoNaUiAsync(qrPayload));
    }

    [RelayCommand]
    private async Task ContinuarParaPainelAsync()
    {
        var shell = Shell.Current ?? throw new InvalidOperationException("A navegação do aplicativo não está disponível.");
        await shell.GoToAsync(nameof(DashboardPage));
    }

    private async Task ProcessarQrLidoNaUiAsync(string qrPayload)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<DevicePairingQrPayload>(qrPayload, JsonOptions)
                ?? throw new JsonException("O QR Code não contém um payload válido.");
            await ProcessarPareamentoAsync(qrPayload, payload.OneTimePin);
        }
        catch (JsonException exception)
        {
            RegistrarFalhaDePareamento(exception);
        }
    }

    private async Task ProcessarPareamentoAsync(string qrPayload, string pin)
    {
        if (IsPaired || !await _pairingGate.WaitAsync(0))
        {
            return;
        }

        IsProcessing = true;
        StatusMessage = string.Empty;
        byte[]? chaveCompartilhada = null;

        try
        {
            var payload = JsonSerializer.Deserialize<DevicePairingQrPayload>(qrPayload, JsonOptions)
                ?? throw new JsonException("O QR Code não contém um payload válido.");
            chaveCompartilhada = _deviceKeyExchange.DeriveSharedKey(qrPayload, pin);
            await _secureKeyStore.SaveSharedKeyAsync(payload.DeviceId.ToString("N"), chaveCompartilhada);
            IsPaired = true;
            IsScannerVisible = false;
            Preferences.Default.Set("onboardingCompleted", true);
            StatusMessage = LocalizedStringExtension.ObterTexto("Pairing_Success");
        }
        catch (Exception exception) when (EhFalhaDePareamento(exception))
        {
            RegistrarFalhaDePareamento(exception);
        }
        finally
        {
            if (chaveCompartilhada is not null)
            {
                CryptographicOperations.ZeroMemory(chaveCompartilhada);
            }

            IsProcessing = false;
            _pairingGate.Release();
        }
    }

    private void RegistrarFalhaDePareamento(Exception exception)
    {
        _logger.LogWarning(exception, "Device key exchange failed.");
        StatusMessage = LocalizedStringExtension.ObterTexto("Pairing_ExchangeFailed");
    }

    private static bool EhFalhaDePareamento(Exception exception)
    {
        return exception is ArgumentException
            or CryptographicException
            or InvalidOperationException
            or JsonException
            or NotSupportedException
            or IOException;
    }

    private static bool EhPinValido(string pin)
    {
        return pin is { Length: 6 } && pin.All(char.IsAsciiDigit);
    }
}
