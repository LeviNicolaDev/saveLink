using SQLite;

namespace SaveLink.App.Persistence;

public sealed class AppDbContext
{
    private readonly SQLiteAsyncConnection _connection;
    private readonly Lazy<Task> _initialization;

    public AppDbContext(string? databasePath = null)
    {
        var caminhoBanco = databasePath ?? Path.Combine(FileSystem.AppDataDirectory, "savelink.db");
        var diretorioBanco = Path.GetDirectoryName(caminhoBanco);

        if (!string.IsNullOrEmpty(diretorioBanco))
        {
            Directory.CreateDirectory(diretorioBanco);
        }

        _connection = new SQLiteAsyncConnection(
            caminhoBanco,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create);
        _initialization = new Lazy<Task>(InicializarBancoAsync);
    }

    public Task InitializeAsync() => _initialization.Value;

    public async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        return _connection;
    }

    private async Task InicializarBancoAsync()
    {
        await _connection.ExecuteScalarAsync<int>("PRAGMA busy_timeout=5000;").ConfigureAwait(false);
        var modoJournal = await _connection.ExecuteScalarAsync<string>("PRAGMA journal_mode=WAL;").ConfigureAwait(false);

        if (!string.Equals(modoJournal, "wal", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"SQLite WAL initialization failed. Current journal mode: {modoJournal}");
        }

        await _connection.ExecuteAsync("PRAGMA synchronous=NORMAL;").ConfigureAwait(false);
        await _connection.CreateTableAsync<TrackedFileEntity>().ConfigureAwait(false);
        await _connection.CreateTableAsync<TransferQueueEntity>().ConfigureAwait(false);
        await _connection.CreateTableAsync<PairedDeviceEntity>().ConfigureAwait(false);
    }
}
