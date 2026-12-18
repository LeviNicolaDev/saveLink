namespace SaveLink.Core.Domain;

public sealed record DispositivoPareado(
    Guid IdDispositivo,
    string NomeDispositivo,
    string ChavePublica,
    DateTime UltimaAtividadeUtc,
    bool EstaAutorizado,
    string? EnderecoIpLocal = null,
    int? PortaTcp = null);
