using Microsoft.Maui.Storage;
using SaveLink.App.Services;

namespace SaveLink.App.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void Settings_QuandoAlteradas_DevePersistirEAtualizarEstadoEmMemoria()
    {
        var preferencias = new FakePreferences();
        preferencias.Set("syncRootPath", Path.GetTempPath());
        var settings = new AppSettings(preferencias);
        var propriedadesAlteradas = new List<string>();
        settings.PropertyChanged += (_, args) => propriedadesAlteradas.Add(args.PropertyName!);
        var caminhoSincronizado = Path.Combine(Path.GetTempPath(), "savelink-sync");

        settings.SyncScope = AppSettings.ScopeSelectedFiles;
        settings.SyncRootPath = caminhoSincronizado;
        settings.NetworkPort = 61234;
        settings.RelayEnabled = false;

        Assert.Equal(AppSettings.ScopeSelectedFiles, settings.SyncScope);
        Assert.Equal(Path.GetFullPath(caminhoSincronizado), settings.SyncRootPath);
        Assert.Equal(61234, settings.NetworkPort);
        Assert.False(settings.RelayEnabled);
        Assert.Equal(AppSettings.ScopeSelectedFiles, preferencias.Get("syncScope", string.Empty));
        Assert.Equal(Path.GetFullPath(caminhoSincronizado), preferencias.Get("syncRootPath", string.Empty));
        Assert.Equal(61234, preferencias.Get("networkPort", 0));
        Assert.False(preferencias.Get("relayEnabled", true));
        Assert.Equal(4, propriedadesAlteradas.Count);
    }

    private sealed class FakePreferences : IPreferences
    {
        private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);

        public bool ContainsKey(string key, string? sharedName = null) => _values.ContainsKey(key);

        public void Remove(string key, string? sharedName = null) => _values.Remove(key);

        public void Clear(string? sharedName = null) => _values.Clear();

        public T Get<T>(string key, T defaultValue, string? sharedName = null)
        {
            return _values.TryGetValue(key, out var value) && value is T typedValue
                ? typedValue
                : defaultValue;
        }

        public void Set<T>(string key, T value, string? sharedName = null)
        {
            _values[key] = value!;
        }
    }
}
