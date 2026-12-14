namespace SaveLink.Core.Services;

public sealed record ResultadoDivisaoArquivo(
    string HashArquivoSha256,
    IReadOnlyList<InformacaoBlocoArquivo> Blocos);
