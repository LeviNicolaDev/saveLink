using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SaveLink.App.Services;

namespace SaveLink.App;

[Service(ForegroundServiceType = ForegroundService.TypeDataSync, Exported = false)]
public sealed class SyncForegroundService : Service
{
    private const int IdNotificacao = 101;
    private const string IdCanalNotificacao = "savelink-sync";
    private CancellationTokenSource? _cancelamento;
    private Task? _tarefaReconcilicao;
    private ILogger<SyncForegroundService>? _logger;

    public override void OnCreate()
    {
        base.OnCreate();
        CriarCanalNotificacao();
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var notificacao = CriarNotificacao();
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            StartForeground(IdNotificacao, notificacao, ForegroundService.TypeDataSync);
        }
        else
        {
            StartForeground(IdNotificacao, notificacao);
        }

        if (_tarefaReconcilicao is not { IsCompleted: false })
        {
            _cancelamento?.Dispose();
            _cancelamento = new CancellationTokenSource();
            _tarefaReconcilicao = Task.Run(() => ExecutarReconcilicaoContinuamenteAsync(_cancelamento.Token));
        }

        return StartCommandResult.Sticky;
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override void OnDestroy()
    {
        _cancelamento?.Cancel();
        _cancelamento?.Dispose();
        _cancelamento = null;
        base.OnDestroy();
    }

    private async Task ExecutarReconcilicaoContinuamenteAsync(CancellationToken cancellationToken)
    {
        try
        {
            var provedorServicos = MainApplication.ServiceProvider
                ?? throw new InvalidOperationException("The MAUI service provider is unavailable.");
            _logger = provedorServicos.GetRequiredService<ILogger<SyncForegroundService>>();
            await provedorServicos.GetRequiredService<BackgroundSyncCoordinator>()
                .RunContinuouslyAsync(cancellationToken);
        }
        catch (System.OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (_logger is null)
            {
                Android.Util.Log.Error(nameof(SyncForegroundService), exception.ToString());
            }
            else
            {
                _logger.LogError(exception, "Foreground background synchronization failed.");
            }

            StopSelf();
        }
    }

    private void CriarCanalNotificacao()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O)
        {
            return;
        }

        var canal = new NotificationChannel(
            IdCanalNotificacao,
            "SaveLink synchronization",
            NotificationImportance.Low);
        var gerenciadorNotificacoes = GetSystemService(NotificationService) as NotificationManager
            ?? throw new InvalidOperationException("The notification manager is unavailable.");
        gerenciadorNotificacoes.CreateNotificationChannel(canal);
    }

    private Notification CriarNotificacao()
    {
        var intent = new Intent(this, typeof(MainActivity));
        var pendingIntent = PendingIntent.GetActivity(
            this,
            0,
            intent,
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        return new NotificationCompat.Builder(this, IdCanalNotificacao)
            .SetContentTitle("SaveLink")
            .SetContentText("Sincronização em segundo plano ativa")
            .SetSmallIcon(Resource.Drawable.ic_stat_sync)
            .SetContentIntent(pendingIntent)
            .SetOngoing(true)
            .SetCategory(NotificationCompat.CategoryService)
            .Build();
    }
}
