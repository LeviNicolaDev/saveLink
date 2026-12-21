using SaveLink.Core.Domain;

namespace SaveLink.Core.Services;

public interface ITrashManager
{
    Task<string> MoveToTrashAsync(string relativePath, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TrashItem>> GetItemsAsync(CancellationToken cancellationToken = default);

    Task DeletePermanentlyAsync(string trashItemGuid, CancellationToken cancellationToken = default);

    Task PurgeExpiredTrashAsync(CancellationToken cancellationToken = default);

    Task PurgeExpiredTrashAsync(TimeSpan retentionPeriod, CancellationToken cancellationToken = default);

    Task RestoreFromTrashAsync(string trashItemGuid, CancellationToken cancellationToken = default);
}
