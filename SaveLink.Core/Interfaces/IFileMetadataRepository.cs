using SaveLink.Core.Domain;

namespace SaveLink.Core.Interfaces;

public interface IFileMetadataRepository
{
    Task<TrackedFileItem?> GetByPathAsync(string relativePath, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TrackedFileItem>> GetAllAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(TrackedFileItem file, CancellationToken cancellationToken = default);

    Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default);
}
