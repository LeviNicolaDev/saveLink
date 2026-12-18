using System.Security.Cryptography;
using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class SyncReconcilerTests : IAsyncLifetime
{
    private readonly string _diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly RepositorioMetadadosFalso _repositorio = new();

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_diretorioTemporario);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_diretorioTemporario, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ReconcileAsync_QuandoArquivoNovoExiste_DeveSalvarMetadadosEHash()
    {
        var conteudo = "conteúdo local";
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "notes.txt");
        await File.WriteAllTextAsync(caminhoArquivo, conteudo);

        await CriarServico().ReconcileAsync(_diretorioTemporario);

        var arquivoRastreado = Assert.Single(_repositorio.Arquivos);
        Assert.Equal("notes.txt", arquivoRastreado.RelativePath);
        Assert.Equal(new FileInfo(caminhoArquivo).Length, arquivoRastreado.FileSizeBytes);
        Assert.Equal(new FileInfo(caminhoArquivo).LastWriteTimeUtc, arquivoRastreado.LastModifiedUtc);
        Assert.Equal(await CalcularHashEsperadoAsync(caminhoArquivo), arquivoRastreado.FileHash);
        Assert.False(arquivoRastreado.IsDeleted);
    }

    [Fact]
    public async Task ReconcileAsync_QuandoArquivoFoiAlteradoOffline_DeveAtualizarMetadadosEHash()
    {
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "notes.txt");
        await File.WriteAllTextAsync(caminhoArquivo, "conteúdo atualizado e maior");
        var dataAntiga = DateTime.UtcNow.AddDays(-1);
        var hashAntigo = new string('0', 64);
        _repositorio.Adicionar(new TrackedFileItem("notes.txt", hashAntigo, 3, dataAntiga, false, false));

        await CriarServico().ReconcileAsync(_diretorioTemporario);

        var arquivoRastreado = Assert.Single(_repositorio.Arquivos);
        Assert.NotEqual(hashAntigo, arquivoRastreado.FileHash);
        Assert.Equal(new FileInfo(caminhoArquivo).Length, arquivoRastreado.FileSizeBytes);
        Assert.Equal(new FileInfo(caminhoArquivo).LastWriteTimeUtc, arquivoRastreado.LastModifiedUtc);
        Assert.False(arquivoRastreado.IsDeleted);
    }

    [Fact]
    public async Task ReconcileAsync_QuandoTamanhoPermaneceIgualEDataDeModificacaoMuda_DeveAtualizarHash()
    {
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "notes.txt");
        await File.WriteAllTextAsync(caminhoArquivo, "new");
        var hashAntigo = new string('0', 64);
        _repositorio.Adicionar(new TrackedFileItem(
            "notes.txt",
            hashAntigo,
            3,
            DateTime.UtcNow.AddDays(-1),
            false,
            false));

        await CriarServico().ReconcileAsync(_diretorioTemporario);

        var arquivoRastreado = Assert.Single(_repositorio.Arquivos);
        Assert.Equal(3, arquivoRastreado.FileSizeBytes);
        Assert.NotEqual(hashAntigo, arquivoRastreado.FileHash);
        Assert.Equal(await CalcularHashEsperadoAsync(caminhoArquivo), arquivoRastreado.FileHash);
    }

    [Fact]
    public async Task ReconcileAsync_QuandoArquivoFoiExcluidoOffline_DeveSalvarTombstone()
    {
        _repositorio.Adicionar(new TrackedFileItem(
            "removed.txt",
            new string('a', 64),
            12,
            DateTime.UtcNow.AddDays(-1),
            false,
            false));

        await CriarServico().ReconcileAsync(_diretorioTemporario);

        var arquivoRastreado = Assert.Single(_repositorio.Arquivos);
        Assert.True(arquivoRastreado.IsDeleted);
    }

    [Fact]
    public async Task ReconcileAsync_QuandoArquivoEstaIgnorado_DevePreservarSeuRegistro()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_diretorioTemporario, ".savelinkignore"),
            "ignored/**");
        _repositorio.Adicionar(new TrackedFileItem(
            "ignored/removed.txt",
            new string('b', 64),
            12,
            DateTime.UtcNow.AddDays(-1),
            false,
            false));

        await CriarServico().ReconcileAsync(_diretorioTemporario);

        var arquivoRastreado = _repositorio.Arquivos.Single(arquivo =>
            arquivo.RelativePath == "ignored/removed.txt");
        Assert.False(arquivoRastreado.IsDeleted);
    }

    private SyncReconciler CriarServico() => new(_repositorio);

    private static async Task<string> CalcularHashEsperadoAsync(string caminhoArquivo)
    {
        await using var fluxoArquivo = File.OpenRead(caminhoArquivo);
        var hash = await SHA256.HashDataAsync(fluxoArquivo);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed class RepositorioMetadadosFalso : IFileMetadataRepository
    {
        private readonly Dictionary<string, TrackedFileItem> _arquivos = new(StringComparer.Ordinal);

        public IReadOnlyCollection<TrackedFileItem> Arquivos => _arquivos.Values;

        public void Adicionar(TrackedFileItem arquivo) => _arquivos.Add(arquivo.RelativePath, arquivo);

        public Task<TrackedFileItem?> GetByPathAsync(
            string relativePath,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _arquivos.TryGetValue(relativePath, out var arquivo);
            return Task.FromResult(arquivo);
        }

        public Task<IReadOnlyList<TrackedFileItem>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<TrackedFileItem>>(_arquivos.Values.ToArray());
        }

        public Task SaveAsync(TrackedFileItem file, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _arquivos[file.RelativePath] = file;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _arquivos.Remove(relativePath);
            return Task.CompletedTask;
        }
    }
}
