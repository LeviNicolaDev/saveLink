namespace SaveLink.Core.Services;

public sealed record InformacaoBlocoArquivo(
    int IndiceBloco,
    long Deslocamento,
    int Comprimento,
    string HashSha256);
