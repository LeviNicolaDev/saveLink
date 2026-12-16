namespace SaveLink.Core.Interfaces;

public interface ISyncReconciler
{
    Task ReconcileAsync(string rootPath, CancellationToken cancellationToken = default);

    Task RunPeriodicallyAsync(string rootPath, CancellationToken cancellationToken = default);
}
