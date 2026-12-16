namespace SaveLink.Core.Services;

public interface IServicoDivisaoArquivo
{
    public const int TamanhoBlocoPadrao = 131072;
    public const int TamanhoBlocoMinimo = 65536;
    public const int TamanhoBlocoMaximo = 262144;

    Task<ResultadoDivisaoArquivo> DividirArquivoAsync(
        string caminhoArquivo,
        int tamanhoBloco = TamanhoBlocoPadrao,
        CancellationToken tokenCancelamento = default);

    Task<ResultadoDivisaoArquivo> DividirArquivoAsync(
        string caminhoArquivo,
        int tamanhoBloco,
        int indiceInicialBloco,
        CancellationToken tokenCancelamento = default);
}
