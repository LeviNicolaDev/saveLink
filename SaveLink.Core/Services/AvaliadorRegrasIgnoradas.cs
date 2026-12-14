using System.Text;
using System.Text.RegularExpressions;

namespace SaveLink.Core.Services;

public sealed class AvaliadorRegrasIgnoradas : IAvaliadorRegrasIgnoradas
{
    private static readonly string[] NomesExcluidosPorSeguranca = [".savelink_trash"];
    private static readonly string[] SufixosExcluidosPorSeguranca = [".part", "-wal", "-shm"];
    private readonly IReadOnlyList<RegraIgnorar> _regras;

    private AvaliadorRegrasIgnoradas(IReadOnlyList<RegraIgnorar> regras)
    {
        _regras = regras;
    }

    public static async Task<AvaliadorRegrasIgnoradas> CarregarAsync(
        string diretorioRaiz,
        CancellationToken tokenCancelamento = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diretorioRaiz);
        tokenCancelamento.ThrowIfCancellationRequested();

        var caminhoDiretorioRaiz = Path.GetFullPath(diretorioRaiz);

        if (!Directory.Exists(caminhoDiretorioRaiz))
        {
            throw new DirectoryNotFoundException(
                $"O diretório raiz das regras de exclusão não existe: {caminhoDiretorioRaiz}");
        }

        var regras = new List<RegraIgnorar>();
        await CarregarRegrasDosDiretoriosAsync(caminhoDiretorioRaiz, regras, tokenCancelamento);
        return new AvaliadorRegrasIgnoradas(regras.AsReadOnly());
    }

    public bool DeveIgnorar(string caminhoRelativo)
    {
        var caminhoNormalizado = NormalizarCaminhoRelativo(caminhoRelativo);

        if (EstaExcluidoPorSeguranca(caminhoNormalizado))
        {
            return true;
        }

        var deveIgnorar = false;

        foreach (var regra in _regras)
        {
            if (regra.Corresponde(caminhoNormalizado))
            {
                deveIgnorar = !regra.EstaNegada;
            }
        }

        return deveIgnorar;
    }

    internal static string NormalizarCaminhoRelativo(string caminhoRelativo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caminhoRelativo);
        var caminhoNormalizado = caminhoRelativo.Replace('\\', '/');

        if (Path.IsPathRooted(caminhoRelativo) || caminhoNormalizado.StartsWith('/') ||
            (caminhoNormalizado.Length >= 2 && char.IsLetter(caminhoNormalizado[0]) && caminhoNormalizado[1] == ':'))
        {
            throw new ArgumentException("O caminho deve ser relativo.", nameof(caminhoRelativo));
        }

        var segmentos = caminhoNormalizado.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segmentos.Length == 0 || segmentos.Any(segmento => segmento is "." or ".."))
        {
            throw new ArgumentException(
                "O caminho deve apontar para um local dentro da raiz de sincronização.",
                nameof(caminhoRelativo));
        }

        return string.Join('/', segmentos);
    }

    internal static bool EstaExcluidoPorSeguranca(string caminhoNormalizado)
    {
        return caminhoNormalizado
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Any(segmento =>
                NomesExcluidosPorSeguranca.Contains(segmento, StringComparer.OrdinalIgnoreCase) ||
                SufixosExcluidosPorSeguranca.Any(sufixo =>
                    segmento.EndsWith(sufixo, StringComparison.OrdinalIgnoreCase)));
    }

    private static async Task CarregarRegrasDosDiretoriosAsync(
        string diretorioRaiz,
        List<RegraIgnorar> regras,
        CancellationToken tokenCancelamento)
    {
        var diretoriosPendentes = new Stack<string>();
        diretoriosPendentes.Push(diretorioRaiz);

        while (diretoriosPendentes.TryPop(out var diretorioAtual))
        {
            tokenCancelamento.ThrowIfCancellationRequested();
            await CarregarRegrasDoDiretorioAsync(diretorioRaiz, diretorioAtual, regras, tokenCancelamento);
            AdicionarSubdiretorios(diretorioAtual, diretoriosPendentes);
        }
    }

    private static async Task CarregarRegrasDoDiretorioAsync(
        string diretorioRaiz,
        string diretorioAtual,
        List<RegraIgnorar> regras,
        CancellationToken tokenCancelamento)
    {
        var caminhoArquivoRegras = Path.Combine(diretorioAtual, ".savelinkignore");

        if (!File.Exists(caminhoArquivoRegras))
        {
            return;
        }

        var linhas = await File.ReadAllLinesAsync(caminhoArquivoRegras, tokenCancelamento);
        var caminhoBase = ObterCaminhoBase(diretorioRaiz, diretorioAtual);

        foreach (var linha in linhas)
        {
            var regra = RegraIgnorar.Analisar(linha, caminhoBase);

            if (regra is not null)
            {
                regras.Add(regra);
            }
        }
    }

    private static string ObterCaminhoBase(string diretorioRaiz, string diretorioAtual)
    {
        var caminhoBase = Path.GetRelativePath(diretorioRaiz, diretorioAtual);

        return caminhoBase == "."
            ? string.Empty
            : caminhoBase.Replace('\\', '/');
    }

    private static void AdicionarSubdiretorios(string diretorio, Stack<string> diretoriosPendentes)
    {
        var subdiretorios = Directory
            .EnumerateDirectories(diretorio)
            .Where(subdiretorio => (File.GetAttributes(subdiretorio) & FileAttributes.ReparsePoint) == 0)
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .ToArray();

        for (var indice = subdiretorios.Length - 1; indice >= 0; indice--)
        {
            diretoriosPendentes.Push(subdiretorios[indice]);
        }
    }

    private sealed class RegraIgnorar
    {
        private readonly Regex _padrao;
        private readonly string _caminhoBase;

        private RegraIgnorar(string caminhoBase, Regex padrao, bool estaNegada)
        {
            _caminhoBase = caminhoBase;
            _padrao = padrao;
            EstaNegada = estaNegada;
        }

        public bool EstaNegada { get; }

        public static RegraIgnorar? Analisar(string linha, string caminhoBase)
        {
            var padrao = linha.Trim();

            if (padrao.Length == 0 || padrao.StartsWith('#'))
            {
                return null;
            }

            var estaNegada = padrao.StartsWith('!');
            padrao = RemoverNegacao(padrao, estaNegada).Replace('\\', '/').TrimStart('/');

            if (padrao.Length == 0)
            {
                return null;
            }

            padrao = padrao.TrimEnd('/');
            var expressaoRegular = CriarExpressaoRegular(padrao);
            return new RegraIgnorar(caminhoBase, expressaoRegular, estaNegada);
        }

        public bool Corresponde(string caminhoRelativo)
        {
            var caminhoDoPadrao = caminhoRelativo;

            if (_caminhoBase.Length > 0)
            {
                if (!caminhoRelativo.StartsWith(_caminhoBase + "/", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                caminhoDoPadrao = caminhoRelativo[(_caminhoBase.Length + 1)..];
            }

            return _padrao.IsMatch(caminhoDoPadrao);
        }

        private static string RemoverNegacao(string padrao, bool estaNegada)
        {
            return estaNegada
                ? padrao[1..].TrimStart()
                : padrao;
        }

        private static Regex CriarExpressaoRegular(string padrao)
        {
            var temSeparadorDiretorio = padrao.Contains('/');
            var construtorExpressao = new StringBuilder("^");

            if (!temSeparadorDiretorio)
            {
                construtorExpressao.Append("(?:.*/)?");
            }

            for (var indice = 0; indice < padrao.Length; indice++)
            {
                AdicionarCaractereDoPadrao(construtorExpressao, padrao, ref indice);
            }

            construtorExpressao.Append("(?:/.*)?$");
            return new Regex(
                construtorExpressao.ToString(),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        }

        private static void AdicionarCaractereDoPadrao(
            StringBuilder construtorExpressao,
            string padrao,
            ref int indice)
        {
            var caractere = padrao[indice];

            if (caractere == '*')
            {
                AdicionarCuringa(construtorExpressao, padrao, ref indice);
                return;
            }

            construtorExpressao.Append(caractere == '?'
                ? "[^/]"
                : Regex.Escape(caractere.ToString()));
        }

        private static void AdicionarCuringa(StringBuilder construtorExpressao, string padrao, ref int indice)
        {
            if (indice + 1 >= padrao.Length || padrao[indice + 1] != '*')
            {
                construtorExpressao.Append("[^/]*");
                return;
            }

            if (indice + 2 < padrao.Length && padrao[indice + 2] == '/')
            {
                construtorExpressao.Append("(?:.*/)?");
                indice += 2;
                return;
            }

            construtorExpressao.Append(".*");
            indice++;
        }
    }
}
