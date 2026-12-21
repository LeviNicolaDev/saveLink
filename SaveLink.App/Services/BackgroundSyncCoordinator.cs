using SaveLink.Core.Interfaces;

namespace SaveLink.App.Services;

public sealed class BackgroundSyncCoordinator(
    AppSettings configuracoes,
    ISyncReconciler reconciliador)
{
    public Task ReconcileAsync(CancellationToken cancellationToken = default)
    {
        var caminhoRaiz = PrepararDiretorioRaiz();
        return reconciliador.ReconcileAsync(caminhoRaiz, cancellationToken);
    }

    public Task RunContinuouslyAsync(CancellationToken cancellationToken = default)
    {
        var caminhoRaiz = PrepararDiretorioRaiz();
        return reconciliador.RunPeriodicallyAsync(caminhoRaiz, cancellationToken);
    }

    private string PrepararDiretorioRaiz()
    {
        var caminhoRaiz = configuracoes.SyncRootPath;
        Directory.CreateDirectory(caminhoRaiz);
        return caminhoRaiz;
    }
}
