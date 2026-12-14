using SaveLink.Core.Domain;

namespace SaveLink.Tests;

public sealed class VectorClockTests
{
    [Fact]
    public void Incrementar_QuandoHaDoisDispositivos_DeveAvancarSomenteOsRelogiosIndicados()
    {
        var idPrimeiroDispositivo = Guid.NewGuid();
        var idSegundoDispositivo = Guid.NewGuid();
        var relogio = new VectorClock();

        relogio.Incrementar(idPrimeiroDispositivo);
        relogio.Incrementar(idPrimeiroDispositivo);
        relogio.Incrementar(idSegundoDispositivo);

        Assert.Equal(2, relogio.ObterNumeroSequencial(idPrimeiroDispositivo));
        Assert.Equal(1, relogio.ObterNumeroSequencial(idSegundoDispositivo));
    }

    [Fact]
    public void Mesclar_QuandoRelogiosTemValoresDiferentes_DeveManterMaiorNumeroPorDispositivo()
    {
        var idPrimeiroDispositivo = Guid.NewGuid();
        var idSegundoDispositivo = Guid.NewGuid();
        var relogioLocal = new VectorClock(new Dictionary<Guid, long>
        {
            [idPrimeiroDispositivo] = 2,
            [idSegundoDispositivo] = 4
        });
        var relogioRemoto = new VectorClock(new Dictionary<Guid, long>
        {
            [idPrimeiroDispositivo] = 5,
            [idSegundoDispositivo] = 1
        });

        relogioLocal.Mesclar(relogioRemoto);

        Assert.Equal(5, relogioLocal.ObterNumeroSequencial(idPrimeiroDispositivo));
        Assert.Equal(4, relogioLocal.ObterNumeroSequencial(idSegundoDispositivo));
        Assert.Equal(5, relogioRemoto.ObterNumeroSequencial(idPrimeiroDispositivo));
        Assert.Equal(1, relogioRemoto.ObterNumeroSequencial(idSegundoDispositivo));
    }

    [Theory]
    [InlineData(1, 0, RelacaoRelogioVetorial.AconteceuDepois)]
    [InlineData(0, 1, RelacaoRelogioVetorial.AconteceuAntes)]
    [InlineData(1, 1, RelacaoRelogioVetorial.Igual)]
    public void CompararCom_QuandoHaUmDispositivo_DeveRetornarRelacaoCausal(
        long numeroLocal,
        long numeroRemoto,
        RelacaoRelogioVetorial relacaoEsperada)
    {
        var idDispositivo = Guid.NewGuid();
        var relogioLocal = new VectorClock(new Dictionary<Guid, long> { [idDispositivo] = numeroLocal });
        var relogioRemoto = new VectorClock(new Dictionary<Guid, long> { [idDispositivo] = numeroRemoto });

        var relacaoObtida = relogioLocal.CompararCom(relogioRemoto);

        Assert.Equal(relacaoEsperada, relacaoObtida);
    }

    [Fact]
    public void CompararCom_QuandoAlteracoesSaoIndependentes_DeveRetornarConcorrente()
    {
        var idPrimeiroDispositivo = Guid.NewGuid();
        var idSegundoDispositivo = Guid.NewGuid();
        var relogioLocal = new VectorClock(new Dictionary<Guid, long> { [idPrimeiroDispositivo] = 1 });
        var relogioRemoto = new VectorClock(new Dictionary<Guid, long> { [idSegundoDispositivo] = 1 });

        var relacaoObtida = relogioLocal.CompararCom(relogioRemoto);

        Assert.Equal(RelacaoRelogioVetorial.Concorrente, relacaoObtida);
    }

    [Fact]
    public void CopiaNumerosSequenciais_QuandoRelogioMuda_DevePermanecerInalterada()
    {
        var idDispositivo = Guid.NewGuid();
        var relogio = new VectorClock(new Dictionary<Guid, long> { [idDispositivo] = 3 });
        var copiaNumerosSequenciais = relogio.SequenceNumbers;

        relogio.Incrementar(idDispositivo);

        Assert.Equal(3, copiaNumerosSequenciais[idDispositivo]);
        Assert.Equal(4, relogio.ObterNumeroSequencial(idDispositivo));
    }
}
