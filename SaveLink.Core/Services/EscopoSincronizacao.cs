namespace SaveLink.Core.Services;

public enum ModoEscopoSincronizacao
{
    PastaCompleta,
    ArquivosSelecionados
}

public sealed class EscopoSincronizacao
{
    private readonly IAvaliadorRegrasIgnoradas _avaliadorRegrasIgnoradas;
    private readonly HashSet<string> _caminhosSelecionados;
    private readonly IReadOnlyCollection<string> _caminhosSelecionadosSomenteLeitura;

    public EscopoSincronizacao(string diretorioRaiz, IAvaliadorRegrasIgnoradas avaliadorRegrasIgnoradas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diretorioRaiz);
        ArgumentNullException.ThrowIfNull(avaliadorRegrasIgnoradas);

        DiretorioRaiz = Path.GetFullPath(diretorioRaiz);
        Modo = ModoEscopoSincronizacao.PastaCompleta;
        _avaliadorRegrasIgnoradas = avaliadorRegrasIgnoradas;
        _caminhosSelecionados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _caminhosSelecionadosSomenteLeitura = Array.AsReadOnly(Array.Empty<string>());
    }

    public EscopoSincronizacao(
        string diretorioRaiz,
        IEnumerable<string> caminhosSelecionados,
        IAvaliadorRegrasIgnoradas avaliadorRegrasIgnoradas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diretorioRaiz);
        ArgumentNullException.ThrowIfNull(caminhosSelecionados);
        ArgumentNullException.ThrowIfNull(avaliadorRegrasIgnoradas);

        DiretorioRaiz = Path.GetFullPath(diretorioRaiz);
        Modo = ModoEscopoSincronizacao.ArquivosSelecionados;
        _avaliadorRegrasIgnoradas = avaliadorRegrasIgnoradas;
        _caminhosSelecionados = caminhosSelecionados
            .Select(AvaliadorRegrasIgnoradas.NormalizarCaminhoRelativo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _caminhosSelecionadosSomenteLeitura = Array.AsReadOnly(
            _caminhosSelecionados.Order(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    public string DiretorioRaiz { get; }

    public ModoEscopoSincronizacao Modo { get; }

    public IReadOnlyCollection<string> CaminhosSelecionados => _caminhosSelecionadosSomenteLeitura;

    public bool DeveIgnorar(string caminhoRelativo)
    {
        var caminhoNormalizado = AvaliadorRegrasIgnoradas.NormalizarCaminhoRelativo(caminhoRelativo);

        if (AvaliadorRegrasIgnoradas.EstaExcluidoPorSeguranca(caminhoNormalizado) ||
            _avaliadorRegrasIgnoradas.DeveIgnorar(caminhoNormalizado))
        {
            return true;
        }

        return Modo == ModoEscopoSincronizacao.ArquivosSelecionados &&
            !_caminhosSelecionados.Contains(caminhoNormalizado);
    }

    public bool DeveIncluir(string caminhoRelativo) => !DeveIgnorar(caminhoRelativo);
}
