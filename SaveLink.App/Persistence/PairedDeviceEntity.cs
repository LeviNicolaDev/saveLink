using SQLite;

namespace SaveLink.App.Persistence;

[Table("PairedDeviceEntity")]
public sealed class PairedDeviceEntity
{
    [PrimaryKey]
    public Guid IdDispositivo { get; set; }

    public string NomeDispositivo { get; set; } = string.Empty;

    public string ChavePublica { get; set; } = string.Empty;

    public DateTime UltimaAtividadeUtc { get; set; }

    public bool EstaAutorizado { get; set; }

    public string? EnderecoIpLocal { get; set; }

    public int? PortaTcp { get; set; }
}
