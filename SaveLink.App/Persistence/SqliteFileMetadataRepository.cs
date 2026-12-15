using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;

namespace SaveLink.App.Persistence;

public sealed class SqliteFileMetadataRepository(AppDbContext contexto) : IFileMetadataRepository
{
    public async Task<TrackedFileItem?> GetByPathAsync(
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var entidade = await conexao.Table<TrackedFileEntity>()
            .Where(item => item.RelativePath == relativePath)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        return entidade is null ? null : ToDomain(entidade);
    }

    public async Task<IReadOnlyList<TrackedFileItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        var entidades = await conexao.Table<TrackedFileEntity>()
            .OrderBy(item => item.RelativePath)
            .ToListAsync()
            .ConfigureAwait(false);

        return entidades.Select(ToDomain).ToArray();
    }

    public async Task SaveAsync(TrackedFileItem file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrWhiteSpace(file.RelativePath);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        await conexao.InsertOrReplaceAsync(ToEntity(file)).ConfigureAwait(false);
    }

    public async Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        cancellationToken.ThrowIfCancellationRequested();

        var conexao = await contexto.GetConnectionAsync().ConfigureAwait(false);
        await conexao.DeleteAsync<TrackedFileEntity>(relativePath).ConfigureAwait(false);
    }

    private static TrackedFileItem ToDomain(TrackedFileEntity entidade) => new(
        entidade.RelativePath,
        entidade.FileHash,
        entidade.FileSizeBytes,
        entidade.LastModifiedUtc,
        entidade.IsDirectory,
        entidade.IsDeleted);

    private static TrackedFileEntity ToEntity(TrackedFileItem arquivo) => new()
    {
        RelativePath = arquivo.RelativePath,
        FileHash = arquivo.FileHash,
        FileSizeBytes = arquivo.FileSizeBytes,
        LastModifiedUtc = arquivo.LastModifiedUtc,
        IsDirectory = arquivo.IsDirectory,
        IsDeleted = arquivo.IsDeleted
    };
}
