using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Storage;

namespace SaveLink.App.Services;

public sealed class AppSettings : ObservableObject
{
    public const string ScopeFolder = "Folder";
    public const string ScopeSelectedFiles = "SelectedFiles";
    public const int DefaultNetworkPort = 45991;
    private const string SyncScopeKey = "syncScope";
    private const string SyncRootPathKey = "syncRootPath";
    private const string NetworkPortKey = "networkPort";
    private const string RelayEnabledKey = "relayEnabled";
    private readonly IPreferences _preferences;
    private string _syncScope;
    private string _syncRootPath;
    private int _networkPort;
    private bool _relayEnabled;

    public AppSettings(IPreferences preferences)
    {
        _preferences = preferences;
        var syncScope = preferences.Get(SyncScopeKey, ScopeFolder);
        _syncScope = syncScope is ScopeFolder or ScopeSelectedFiles ? syncScope : ScopeFolder;
        var syncRootPath = preferences.Get<string?>(SyncRootPathKey, null)
            ?? Path.Combine(FileSystem.AppDataDirectory, "sync");
        _syncRootPath = Path.GetFullPath(syncRootPath);
        var networkPort = preferences.Get(NetworkPortKey, DefaultNetworkPort);
        _networkPort = networkPort is >= 1 and <= 65535 ? networkPort : DefaultNetworkPort;
        _relayEnabled = preferences.Get(RelayEnabledKey, true);
    }

    public string SyncScope
    {
        get => _syncScope;
        set
        {
            if (value is not ScopeFolder and not ScopeSelectedFiles)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (_syncScope == value)
            {
                return;
            }

            _preferences.Set(SyncScopeKey, value);
            SetProperty(ref _syncScope, value);
        }
    }

    public string SyncRootPath
    {
        get => _syncRootPath;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            var caminhoCompleto = Path.GetFullPath(value);

            if (string.Equals(_syncRootPath, caminhoCompleto, StringComparison.Ordinal))
            {
                return;
            }

            _preferences.Set(SyncRootPathKey, caminhoCompleto);
            SetProperty(ref _syncRootPath, caminhoCompleto);
        }
    }

    public int NetworkPort
    {
        get => _networkPort;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 65535);

            if (_networkPort == value)
            {
                return;
            }

            _preferences.Set(NetworkPortKey, value);
            SetProperty(ref _networkPort, value);
        }
    }

    public bool RelayEnabled
    {
        get => _relayEnabled;
        set
        {
            if (_relayEnabled == value)
            {
                return;
            }

            _preferences.Set(RelayEnabledKey, value);
            SetProperty(ref _relayEnabled, value);
        }
    }
}
