using Android.Content;
using AndroidX.Work;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SaveLink.App.Services;

namespace SaveLink.App;

public sealed class SyncReconciliationWorker : Worker
{
    public SyncReconciliationWorker(Context contexto, WorkerParameters parametros)
        : base(contexto, parametros)
    {
    }

    public override Result DoWork()
    {
        var provedorServicos = MainApplication.ServiceProvider;

        if (provedorServicos is null)
        {
            Android.Util.Log.Error(nameof(SyncReconciliationWorker), "The MAUI service provider is unavailable.");
            return Result.InvokeRetry();
        }

        var logger = provedorServicos.GetRequiredService<ILogger<SyncReconciliationWorker>>();

        try
        {
            provedorServicos.GetRequiredService<BackgroundSyncCoordinator>()
                .ReconcileAsync()
                .GetAwaiter()
                .GetResult();
            return Result.InvokeSuccess();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Periodic background reconciliation failed.");
            return Result.InvokeRetry();
        }
    }
}
