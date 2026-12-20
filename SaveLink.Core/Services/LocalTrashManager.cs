using System.Text.Json;
using SaveLink.Core.Domain;

namespace SaveLink.Core.Services;

public sealed class LocalTrashManager : ITrashManager
{
    private static readonly TimeSpan PeriodoRetencaoPadrao = TimeSpan.FromDays(7);
    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    private readonly string _diretorioRaiz;
    private readonly string _diretorioLixeira;
    private readonly SemaphoreSlim _semaforo = new(1, 1);
    private readonly StringComparison _comparacaoCaminhos;

    public LocalTrashManager(string diretorioRaiz)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diretorioRaiz);

        _diretorioRaiz = Path.TrimEndingDirectorySeparator(Path.GetFullPath(diretorioRaiz));
        _diretorioLixeira = Path.Combine(_diretorioRaiz, ".savelink_trash");
        _comparacaoCaminhos = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
    }

    public async Task<string> MoveToTrashAsync(
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        await _semaforo.WaitAsync(cancellationToken);

        try
        {
            ValidarRaiz();
            var caminhoOrigem = ResolverCaminho(relativePath);
            ValidarPaisSemLinksSimbolicos(caminhoOrigem);

            if (!File.Exists(caminhoOrigem))
            {
                throw new FileNotFoundException("O arquivo a mover para a lixeira não existe.", caminhoOrigem);
            }

            CriarDiretorioLixeira();
            var itens = await CarregarManifestoAsync(cancellationToken);
            var id = Guid.NewGuid().ToString("N");
            var caminhoLixeira = Path.Combine(_diretorioLixeira, id);
            var item = new ItemLixeira(id, NormalizarCaminho(relativePath), DateTimeOffset.UtcNow);

            File.Move(caminhoOrigem, caminhoLixeira);

            try
            {
                itens.Add(item);
                await SalvarManifestoAsync(itens, cancellationToken);
                return id;
            }
            catch (Exception erroPersistencia)
            {
                try
                {
                    File.Move(caminhoLixeira, caminhoOrigem);
                }
                catch (Exception erroRestauracao)
                {
                    throw new AggregateException(erroPersistencia, erroRestauracao);
                }

                throw;
            }
        }
        finally
        {
            _semaforo.Release();
        }
    }

    public async Task<IReadOnlyList<TrashItem>> GetItemsAsync(CancellationToken cancellationToken = default)
    {
        await _semaforo.WaitAsync(cancellationToken);

        try
        {
            ValidarRaiz();

            if (!Directory.Exists(_diretorioLixeira))
            {
                return [];
            }

            CriarDiretorioLixeira();
            var itens = await CarregarManifestoAsync(cancellationToken);

            return itens
                .OrderByDescending(item => item.DeletedAtUtc)
                .Select(item => new TrashItem(item.Id, item.RelativePath, item.DeletedAtUtc))
                .ToArray();
        }
        finally
        {
            _semaforo.Release();
        }
    }

    public async Task DeletePermanentlyAsync(
        string trashItemGuid,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trashItemGuid);
        await _semaforo.WaitAsync(cancellationToken);

        try
        {
            ValidarRaiz();
            CriarDiretorioLixeira();
            var itens = await CarregarManifestoAsync(cancellationToken);
            var id = NormalizarId(trashItemGuid);
            var item = itens.FirstOrDefault(
                item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

            if (item is null)
            {
                throw new FileNotFoundException("O item não foi encontrado na lixeira.", trashItemGuid);
            }

            var caminhoLixeira = ResolverCaminhoLixeira(item.Id);

            if (File.Exists(caminhoLixeira))
            {
                File.Delete(caminhoLixeira);
            }

            itens.Remove(item);
            await SalvarManifestoAsync(itens, cancellationToken);
        }
        finally
        {
            _semaforo.Release();
        }
    }

    public Task PurgeExpiredTrashAsync(CancellationToken cancellationToken = default) =>
        PurgeExpiredTrashAsync(PeriodoRetencaoPadrao, cancellationToken);

    public async Task PurgeExpiredTrashAsync(
        TimeSpan retentionPeriod,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(retentionPeriod, TimeSpan.Zero);
        await _semaforo.WaitAsync(cancellationToken);

        try
        {
            ValidarRaiz();
            CriarDiretorioLixeira();
            var itens = await CarregarManifestoAsync(cancellationToken);
            var limiteExpurgo = DateTimeOffset.UtcNow - retentionPeriod;
            var itensExpirados = itens
                .Where(item => item.DeletedAtUtc < limiteExpurgo)
                .ToArray();

            if (itensExpirados.Length == 0)
            {
                return;
            }

            foreach (var item in itensExpirados)
            {
                var caminhoLixeira = ResolverCaminhoLixeira(item.Id);

                if (File.Exists(caminhoLixeira))
                {
                    File.Delete(caminhoLixeira);
                }

                itens.Remove(item);
            }

            await SalvarManifestoAsync(itens, cancellationToken);
        }
        finally
        {
            _semaforo.Release();
        }
    }

    public async Task RestoreFromTrashAsync(
        string trashItemGuid,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trashItemGuid);
        await _semaforo.WaitAsync(cancellationToken);

        try
        {
            ValidarRaiz();
            CriarDiretorioLixeira();
            var itens = await CarregarManifestoAsync(cancellationToken);
            var id = NormalizarId(trashItemGuid);
            var item = itens.FirstOrDefault(
                item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

            if (item is null)
            {
                throw new FileNotFoundException("O item não foi encontrado na lixeira.", trashItemGuid);
            }

            var caminhoOrigem = ResolverCaminho(item.RelativePath);
            ValidarPaisSemLinksSimbolicos(caminhoOrigem);
            var diretorioOrigem = Path.GetDirectoryName(caminhoOrigem)!;
            Directory.CreateDirectory(diretorioOrigem);
            var caminhoLixeira = ResolverCaminhoLixeira(item.Id);

            if (!File.Exists(caminhoLixeira))
            {
                throw new FileNotFoundException("O arquivo da lixeira não existe.", caminhoLixeira);
            }

            File.Move(caminhoLixeira, caminhoOrigem);

            try
            {
                itens.Remove(item);
                await SalvarManifestoAsync(itens, cancellationToken);
            }
            catch (Exception erroPersistencia)
            {
                try
                {
                    File.Move(caminhoOrigem, caminhoLixeira);
                }
                catch (Exception erroRestauracao)
                {
                    throw new AggregateException(erroPersistencia, erroRestauracao);
                }

                throw;
            }
        }
        finally
        {
            _semaforo.Release();
        }
    }

    private void ValidarRaiz()
    {
        if (!Directory.Exists(_diretorioRaiz))
        {
            throw new DirectoryNotFoundException($"A raiz de sincronização não existe: {_diretorioRaiz}");
        }
    }

    private string ResolverCaminho(string relativePath)
    {
        var caminhoNormalizado = NormalizarCaminho(relativePath);
        var caminhoCompleto = Path.GetFullPath(
            Path.Combine(_diretorioRaiz, caminhoNormalizado.Replace('/', Path.DirectorySeparatorChar)));
        var prefixoRaiz = Path.EndsInDirectorySeparator(_diretorioRaiz)
            ? _diretorioRaiz
            : _diretorioRaiz + Path.DirectorySeparatorChar;

        if (!caminhoCompleto.StartsWith(prefixoRaiz, _comparacaoCaminhos))
        {
            throw new ArgumentException("O caminho deve permanecer dentro da raiz de sincronização.", nameof(relativePath));
        }

        return caminhoCompleto;
    }

    private static string NormalizarCaminho(string relativePath)
    {
        var caminhoNormalizado = AvaliadorRegrasIgnoradas.NormalizarCaminhoRelativo(relativePath);

        if (caminhoNormalizado
            .Split('/')
            .Any(segmento => string.Equals(segmento, ".savelink_trash", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("A lixeira não pode ser movida para dentro de si mesma.", nameof(relativePath));
        }

        return caminhoNormalizado;
    }

    private void ValidarPaisSemLinksSimbolicos(string caminho)
    {
        var diretorioAtual = Path.GetDirectoryName(caminho);

        while (diretorioAtual is not null &&
               !string.Equals(diretorioAtual, _diretorioRaiz, _comparacaoCaminhos))
        {
            if (Directory.Exists(diretorioAtual) &&
                (File.GetAttributes(diretorioAtual) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("O caminho não pode atravessar um link simbólico.");
            }

            diretorioAtual = Path.GetDirectoryName(diretorioAtual);
        }

        if (File.Exists(caminho) && (File.GetAttributes(caminho) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException("O arquivo não pode ser um link simbólico.");
        }
    }

    private void CriarDiretorioLixeira()
    {
        Directory.CreateDirectory(_diretorioLixeira);

        if ((File.GetAttributes(_diretorioLixeira) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException("O diretório da lixeira não pode ser um link simbólico.");
        }

        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(_diretorioLixeira, File.GetAttributes(_diretorioLixeira) | FileAttributes.Hidden);
        }
    }

    private string ResolverCaminhoLixeira(string id)
    {
        return Path.Combine(_diretorioLixeira, NormalizarId(id));
    }

    private static string NormalizarId(string id)
    {
        if (!Guid.TryParseExact(id, "N", out var guid))
        {
            throw new ArgumentException("O identificador do item da lixeira é inválido.", nameof(id));
        }

        return guid.ToString("N");
    }

    private async Task<List<ItemLixeira>> CarregarManifestoAsync(CancellationToken cancellationToken)
    {
        var caminhoManifesto = Path.Combine(_diretorioLixeira, "manifest.json");

        if (!File.Exists(caminhoManifesto))
        {
            return [];
        }

        var conteudo = await File.ReadAllTextAsync(caminhoManifesto, cancellationToken);
        var manifesto = JsonSerializer.Deserialize<ManifestoLixeira>(conteudo, OpcoesJson)
            ?? throw new InvalidDataException("O manifesto da lixeira está vazio ou inválido.");

        return manifesto.Items
            ?? throw new InvalidDataException("O manifesto da lixeira não contém uma lista de itens.");
    }

    private async Task SalvarManifestoAsync(
        List<ItemLixeira> itens,
        CancellationToken cancellationToken)
    {
        var caminhoManifesto = Path.Combine(_diretorioLixeira, "manifest.json");
        var caminhoTemporario = Path.Combine(_diretorioLixeira, $"manifest-{Guid.NewGuid():N}.tmp");
        var conteudo = JsonSerializer.Serialize(new ManifestoLixeira(itens), OpcoesJson);

        await File.WriteAllTextAsync(caminhoTemporario, conteudo, cancellationToken);
        File.Move(caminhoTemporario, caminhoManifesto, overwrite: true);
    }

    private sealed record ManifestoLixeira(List<ItemLixeira> Items);

    private sealed record ItemLixeira(string Id, string RelativePath, DateTimeOffset DeletedAtUtc);
}
