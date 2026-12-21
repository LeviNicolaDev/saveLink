using Android.Content;
using AndroidX.Work;

namespace SaveLink.App;

internal static class BackgroundReconciliationScheduler
{
    private const string NomeTrabalho = "savelink-periodic-reconciliation";

    public static void Schedule(Context contexto)
    {
        var requisicao = PeriodicWorkRequest.Builder
            .From<SyncReconciliationWorker>(TimeSpan.FromMinutes(15))
            .Build();
        WorkManager.GetInstance(contexto).EnqueueUniquePeriodicWork(
            NomeTrabalho,
            ExistingPeriodicWorkPolicy.Keep,
            requisicao);
    }
}
