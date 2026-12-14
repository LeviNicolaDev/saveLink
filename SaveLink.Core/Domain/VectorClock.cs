using System.Collections.ObjectModel;

namespace SaveLink.Core.Domain;

public sealed class VectorClock
{
    private readonly Dictionary<Guid, long> _numerosSequenciais;

    public VectorClock()
        : this(new Dictionary<Guid, long>())
    {
    }

    public VectorClock(IReadOnlyDictionary<Guid, long> numerosSequenciais)
    {
        ArgumentNullException.ThrowIfNull(numerosSequenciais);

        _numerosSequenciais = new Dictionary<Guid, long>(numerosSequenciais.Count);
        foreach (var (idDispositivo, numeroSequencial) in numerosSequenciais)
        {
            if (numeroSequencial < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerosSequenciais),
                    "Os números sequenciais não podem ser negativos.");
            }

            _numerosSequenciais.Add(idDispositivo, numeroSequencial);
        }
    }

    public IReadOnlyDictionary<Guid, long> SequenceNumbers =>
        new ReadOnlyDictionary<Guid, long>(new Dictionary<Guid, long>(_numerosSequenciais));

    public long ObterNumeroSequencial(Guid idDispositivo) =>
        _numerosSequenciais.GetValueOrDefault(idDispositivo);

    public void Incrementar(Guid idDispositivo)
    {
        var numeroSequencialAtual = ObterNumeroSequencial(idDispositivo);
        _numerosSequenciais[idDispositivo] = checked(numeroSequencialAtual + 1);
    }

    public void Mesclar(VectorClock outroRelogio)
    {
        ArgumentNullException.ThrowIfNull(outroRelogio);

        foreach (var (idDispositivo, numeroSequencial) in outroRelogio._numerosSequenciais.ToArray())
        {
            _numerosSequenciais[idDispositivo] = Math.Max(
                ObterNumeroSequencial(idDispositivo),
                numeroSequencial);
        }
    }

    public RelacaoRelogioVetorial CompararCom(VectorClock outroRelogio)
    {
        ArgumentNullException.ThrowIfNull(outroRelogio);

        var encontrouNumeroMenor = false;
        var encontrouNumeroMaior = false;

        foreach (var idDispositivo in _numerosSequenciais.Keys.Concat(outroRelogio._numerosSequenciais.Keys).Distinct())
        {
            CompararNumerosSequenciais(
                idDispositivo,
                outroRelogio,
                ref encontrouNumeroMenor,
                ref encontrouNumeroMaior);

            if (encontrouNumeroMenor && encontrouNumeroMaior)
            {
                return RelacaoRelogioVetorial.Concorrente;
            }
        }

        if (encontrouNumeroMenor)
        {
            return RelacaoRelogioVetorial.AconteceuAntes;
        }

        return encontrouNumeroMaior
            ? RelacaoRelogioVetorial.AconteceuDepois
            : RelacaoRelogioVetorial.Igual;
    }

    private void CompararNumerosSequenciais(
        Guid idDispositivo,
        VectorClock outroRelogio,
        ref bool encontrouNumeroMenor,
        ref bool encontrouNumeroMaior)
    {
        var numeroAtual = ObterNumeroSequencial(idDispositivo);
        var numeroRemoto = outroRelogio.ObterNumeroSequencial(idDispositivo);

        encontrouNumeroMenor |= numeroAtual < numeroRemoto;
        encontrouNumeroMaior |= numeroAtual > numeroRemoto;
    }
}
