using Microsoft.Maui.Storage;
using SaveLink.App.Services;
using SaveLink.Core.Interfaces;

namespace SaveLink.App.Tests;

public sealed class BackgroundSyncCoordinatorTests
{
    [Fact]
    public async Task ReconcileAsync_QuandoDiretorioRaizNaoExiste_DeveCriarDiretorioEDelegarReconcilicao()
    {
        var caminhoRaiz = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var configuracoes = new AppSettings(new FakePreferences(caminhoRaiz));
        var reconciliador = new FakeSyncReconciler();
        var coordenador = new BackgroundSyncCoordinator(configuracoes, reconciliador);

        try
        {
            await coordenador.ReconcileAsync();

            Assert.True(Directory.Exists(caminhoRaiz));
            Assert.Equal(caminhoRaiz, reconciliador.CaminhoRaizRecebido);
        }
        finally
        {
            if (Directory.Exists(caminhoRaiz))
            {
                Directory.Delete(caminhoRaiz, recursive: true);
            }
        }
    }

    private sealed class FakeSyncReconciler : ISyncReconciler
    {
        public string? CaminhoRaizRecebido { get; private set; }

        public Task ReconcileAsync(string rootPath, CancellationToken cancellationToken = default)
        {
            CaminhoRaizRecebido = rootPath;
            return Task.CompletedTask;
        }

        public Task RunPeriodicallyAsync(string rootPath, CancellationToken cancellationToken = default)
        {
            CaminhoRaizRecebido = rootPath;
            return Task.CompletedTask;
        }
    }

    private sealed class FakePreferences(string caminhoRaiz) : IPreferences
    {
        public bool ContainsKey(string key, string? sharedName = null) => key == "syncRootPath";

        public void Remove(string key, string? sharedName = null)
        {
        }

        public void Clear(string? sharedName = null)
        {
        }

        public T Get<T>(string key, T defaultValue, string? sharedName = null)
        {
            return key == "syncRootPath" && typeof(T) == typeof(string)
                ? (T)(object)caminhoRaiz
                : defaultValue;
        }

        public void Set<T>(string key, T value, string? sharedName = null)
        {
        }
    }
}
