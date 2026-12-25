using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SaveLink.App.Localization;
using SaveLink.App.Services;

namespace SaveLink.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly InMemoryLogSink _logSink;
    private SyncScopeOption _selectedSyncScope;
    private string _syncRootPath;
    private string _networkPortText;
    private bool _relayEnabled;
    private string _errorMessage = string.Empty;
    private string _portErrorMessage = string.Empty;

    public SyncScopeOption SelectedSyncScope
    {
        get => _selectedSyncScope;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            if (SetProperty(ref _selectedSyncScope, value))
            {
                _settings.SyncScope = value.Value;
            }
        }
    }

    public string SyncRootPath
    {
        get => _syncRootPath;
        set
        {
            if (!SetProperty(ref _syncRootPath, value))
            {
                return;
            }

            if (!Path.IsPathFullyQualified(value))
            {
                ErrorMessage = LocalizedStringExtension.ObterTexto("Settings_InvalidSyncRoot");
                return;
            }

            try
            {
                _settings.SyncRootPath = value;
                ErrorMessage = string.Empty;
            }
            catch (ArgumentException)
            {
                ErrorMessage = LocalizedStringExtension.ObterTexto("Settings_InvalidSyncRoot");
            }
        }
    }

    public string NetworkPortText
    {
        get => _networkPortText;
        set
        {
            if (!SetProperty(ref _networkPortText, value))
            {
                return;
            }

            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port) &&
                port is >= 1 and <= 65535)
            {
                _settings.NetworkPort = port;
                PortErrorMessage = string.Empty;
                return;
            }

            PortErrorMessage = LocalizedStringExtension.ObterTexto("Settings_InvalidPort");
        }
    }

    public bool RelayEnabled
    {
        get => _relayEnabled;
        set
        {
            if (SetProperty(ref _relayEnabled, value))
            {
                _settings.RelayEnabled = value;
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public string PortErrorMessage
    {
        get => _portErrorMessage;
        private set => SetProperty(ref _portErrorMessage, value);
    }

    public ObservableCollection<SystemLogEntry> Logs { get; } = [];
    public IReadOnlyList<SyncScopeOption> SyncScopes { get; }

    public SettingsViewModel(AppSettings settings, InMemoryLogSink logSink)
    {
        _settings = settings;
        _logSink = logSink;
        SyncScopes = new[]
        {
            new SyncScopeOption(AppSettings.ScopeFolder, LocalizedStringExtension.ObterTexto("Settings_ScopeFolder")),
            new SyncScopeOption(AppSettings.ScopeSelectedFiles, LocalizedStringExtension.ObterTexto("Settings_ScopeSelectedFiles"))
        };
        _selectedSyncScope = SyncScopes.First(option => option.Value == settings.SyncScope);
        _syncRootPath = settings.SyncRootPath;
        _networkPortText = settings.NetworkPort.ToString(CultureInfo.InvariantCulture);
        _relayEnabled = settings.RelayEnabled;
    }

    [RelayCommand]
    private void RefreshLogs()
    {
        Logs.Clear();

        foreach (var entry in _logSink.GetSnapshot().Reverse())
        {
            Logs.Add(entry);
        }
    }
}

public sealed record SyncScopeOption(string Value, string Label);
