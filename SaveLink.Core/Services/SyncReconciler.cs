using System.Security.Cryptography;
using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;

namespace SaveLink.Core.Services;

public sealed class SyncReconciler(IFileMetadataRepository repositorio) : ISyncReconciler
{
    private static readonly TimeSpan IntervaloReconcilicao = TimeSpan.FromMinutes(15);
    private readonly StringComparer _comparadorCaminhos =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public async Task ReconcileAsync(string rootPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        cancellationToken.ThrowIfCancellationRequested();

        var caminhoRaiz = Path.GetFullPath(rootPath);

        if (!Directory.Exists(caminhoRaiz))
        {
            throw new DirectoryNotFoundException($"O diretório raiz da sincronização não existe: {caminhoRaiz}");
        }

        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(caminhoRaiz, cancellationToken);
        var arquivosRastreados = await repositorio.GetAllAsync(cancellationToken);
        var rastreadosPorCaminho = arquivosRastreados.ToDictionary(
            arquivo => NormalizarCaminho(arquivo.RelativePath),
            _comparadorCaminhos);
        var caminhosEncontrados = new HashSet<string>(_comparadorCaminhos);

        foreach (var caminhoArquivo in EnumerarArquivos(caminhoRaiz, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var caminhoRelativo = Path.GetRelativePath(caminhoRaiz, caminhoArquivo).Replace('\\', '/');

            if (avaliador.DeveIgnorar(caminhoRelativo))
            {
                continue;
            }

            await AtualizarMetadadosAsync(
                caminhoArquivo,
                caminhoRelativo,
                rastreadosPorCaminho,
                caminhosEncontrados,
                cancellationToken);
        }

        await RegistrarExclusoesAsync(
            arquivosRastreados,
            avaliador,
            caminhosEncontrados,
            cancellationToken);
    }

    public async Task RunPeriodicallyAsync(string rootPath, CancellationToken cancellationToken = default)
    {
        await ReconcileAsync(rootPath, cancellationToken);
        using var temporizador = new PeriodicTimer(IntervaloReconcilicao);

        while (await temporizador.WaitForNextTickAsync(cancellationToken))
        {
            await ReconcileAsync(rootPath, cancellationToken);
        }
    }

    private async Task AtualizarMetadadosAsync(
        string caminhoArquivo,
        string caminhoRelativo,
        IReadOnlyDictionary<string, TrackedFileItem> rastreadosPorCaminho,
        ISet<string> caminhosEncontrados,
        CancellationToken cancellationToken)
    {
        var informacaoArquivo = new FileInfo(caminhoArquivo);

        if (!informacaoArquivo.Exists)
        {
            return;
        }

        var caminhoNormalizado = NormalizarCaminho(caminhoRelativo);
        caminhosEncontrados.Add(caminhoNormalizado);
        rastreadosPorCaminho.TryGetValue(caminhoNormalizado, out var arquivoRastreado);

        if (arquivoRastreado is not null &&
            !arquivoRastreado.IsDeleted &&
            arquivoRastreado.FileSizeBytes == informacaoArquivo.Length &&
            arquivoRastreado.LastModifiedUtc == informacaoArquivo.LastWriteTimeUtc &&
            arquivoRastreado.FileHash is not null)
        {
            return;
        }

        var hashArquivo = await CalcularHashAsync(caminhoArquivo, cancellationToken);
        var metadados = new TrackedFileItem(
            arquivoRastreado?.RelativePath ?? caminhoRelativo,
            hashArquivo,
            informacaoArquivo.Length,
            informacaoArquivo.LastWriteTimeUtc,
            false,
            false);

        await repositorio.SaveAsync(metadados, cancellationToken);
    }

    private async Task RegistrarExclusoesAsync(
        IReadOnlyList<TrackedFileItem> arquivosRastreados,
        IAvaliadorRegrasIgnoradas avaliador,
        ISet<string> caminhosEncontrados,
        CancellationToken cancellationToken)
    {
        foreach (var arquivo in arquivosRastreados)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var caminhoNormalizado = NormalizarCaminho(arquivo.RelativePath);

            if (arquivo.IsDeleted ||
                arquivo.IsDirectory ||
                avaliador.DeveIgnorar(caminhoNormalizado) ||
                caminhosEncontrados.Contains(caminhoNormalizado))
            {
                continue;
            }

            await repositorio.SaveAsync(arquivo with { IsDeleted = true }, cancellationToken);
        }
    }

    private static IEnumerable<string> EnumerarArquivos(string caminhoRaiz, CancellationToken cancellationToken)
    {
        var diretoriosPendentes = new Stack<string>();
        diretoriosPendentes.Push(caminhoRaiz);

        while (diretoriosPendentes.TryPop(out var diretorioAtual))
        {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var caminhoArquivo in Directory.EnumerateFiles(diretorioAtual))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if ((File.GetAttributes(caminhoArquivo) & FileAttributes.ReparsePoint) == 0)
                {
                    yield return caminhoArquivo;
                }
            }

            foreach (var caminhoDiretorio in Directory.EnumerateDirectories(diretorioAtual))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if ((File.GetAttributes(caminhoDiretorio) & FileAttributes.ReparsePoint) == 0)
                {
                    diretoriosPendentes.Push(caminhoDiretorio);
                }
            }
        }
    }

    private static async Task<string> CalcularHashAsync(string caminhoArquivo, CancellationToken cancellationToken)
    {
        await using var fluxoArquivo = new FileStream(
            caminhoArquivo,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(fluxoArquivo, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string NormalizarCaminho(string caminhoRelativo) => caminhoRelativo.Replace('\\', '/');
}
