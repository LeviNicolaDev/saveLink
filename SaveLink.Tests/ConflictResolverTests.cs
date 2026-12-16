using Microsoft.Extensions.Logging.Abstractions;
using SaveLink.Core.Domain;
using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class ConflictResolverTests
{
    [Fact]
    public void Resolver_QuandoEdicoesConcorrentesTemDatasDiferentes_DeveManterAmaisNovaEPreservarAmaisAntigaComoConflito()
    {
        var idDispositivoLocal = Guid.NewGuid();
        var idDispositivoRemoto = Guid.NewGuid();
        var metadadosLocais = CriarMetadados("docs/notes.txt", "hash-local", new DateTime(2026, 1, 3, 10, 0, 0, DateTimeKind.Utc));
        var metadadosRemotos = CriarMetadados("docs/notes.txt", "hash-remoto", new DateTime(2026, 1, 2, 9, 8, 7, DateTimeKind.Utc));
        var envelopeRemoto = CriarEnvelope(idDispositivoRemoto, metadadosRemotos);
        var relogioLocal = new VectorClock(new Dictionary<Guid, long> { [idDispositivoLocal] = 1 });

        var resultado = CriarResolver().Resolver(
            metadadosLocais,
            relogioLocal,
            envelopeRemoto,
            "Dispositivo local",
            "Laptop remoto");

        Assert.True(resultado.ConflitoResolvido);
        Assert.Equal(RelacaoRelogioVetorial.Concorrente, resultado.RelacaoVetorial);
        Assert.Equal("docs/notes.txt", resultado.VersaoLocal.RelativePath);
        Assert.Equal(
            "docs/notes_conflito_Laptop remoto_20260102_090807.txt",
            resultado.VersaoRemota.RelativePath);
        Assert.Equal(metadadosLocais.FileHash, resultado.VersaoLocal.FileHash);
        Assert.Equal(metadadosRemotos.FileHash, resultado.VersaoRemota.FileHash);
    }

    [Fact]
    public void Resolver_QuandoVersaoRemotaEmaisNova_DevePreservarVersaoLocalNoNomeDeConflito()
    {
        var idDispositivoLocal = Guid.NewGuid();
        var idDispositivoRemoto = Guid.NewGuid();
        var metadadosLocais = CriarMetadados("notes.txt", "hash-local", new DateTime(2026, 1, 2, 9, 8, 7, DateTimeKind.Utc));
        var metadadosRemotos = CriarMetadados("notes.txt", "hash-remoto", new DateTime(2026, 1, 3, 10, 0, 0, DateTimeKind.Utc));
        var envelopeRemoto = CriarEnvelope(idDispositivoRemoto, metadadosRemotos);
        var relogioLocal = new VectorClock(new Dictionary<Guid, long> { [idDispositivoLocal] = 1 });

        var resultado = CriarResolver().Resolver(
            metadadosLocais,
            relogioLocal,
            envelopeRemoto,
            "Desktop local",
            "Laptop remoto");

        Assert.Equal(
            "notes_conflito_Desktop local_20260102_090807.txt",
            resultado.VersaoLocal.RelativePath);
        Assert.Equal("notes.txt", resultado.VersaoRemota.RelativePath);
        Assert.Equal(metadadosLocais.FileHash, resultado.VersaoLocal.FileHash);
        Assert.Equal(metadadosRemotos.FileHash, resultado.VersaoRemota.FileHash);
    }

    [Fact]
    public void Resolver_QuandoDatasSaoIguais_DeveEscolherVersaoPeloHashIndependentementeDoDispositivoLocal()
    {
        var idDispositivoLocal = Guid.NewGuid();
        var idDispositivoRemoto = Guid.NewGuid();
        var dataModificacao = new DateTime(2026, 4, 5, 6, 7, 8, DateTimeKind.Utc);
        var metadadosLocais = CriarMetadados("notes.txt", "aaa", dataModificacao);
        var metadadosRemotos = CriarMetadados("notes.txt", "zzz", dataModificacao);
        var relogioLocal = new VectorClock(new Dictionary<Guid, long> { [idDispositivoLocal] = 1 });
        var envelopeRemoto = CriarEnvelope(idDispositivoRemoto, metadadosRemotos);

        var resultadoLocal = CriarResolver().Resolver(
            metadadosLocais,
            relogioLocal,
            envelopeRemoto,
            "Dispositivo A",
            "Dispositivo B");
        var resultadoRemoto = CriarResolver().Resolver(
            metadadosRemotos,
            new VectorClock(new Dictionary<Guid, long> { [idDispositivoRemoto] = 1 }),
            CriarEnvelope(idDispositivoLocal, metadadosLocais),
            "Dispositivo B",
            "Dispositivo A");

        Assert.Equal("notes_conflito_Dispositivo A_20260405_060708.txt", resultadoLocal.VersaoLocal.RelativePath);
        Assert.Equal("notes.txt", resultadoLocal.VersaoRemota.RelativePath);
        Assert.Equal("notes.txt", resultadoRemoto.VersaoLocal.RelativePath);
        Assert.Equal("notes_conflito_Dispositivo A_20260405_060708.txt", resultadoRemoto.VersaoRemota.RelativePath);
    }

    [Fact]
    public void Resolver_QuandoRelogiosSaoConcorrentesMasHashIgual_DeveManterOsNomesOriginais()
    {
        var idDispositivoLocal = Guid.NewGuid();
        var idDispositivoRemoto = Guid.NewGuid();
        var metadadosLocais = CriarMetadados("notes.txt", "hash-compartilhado", DateTime.UtcNow);
        var metadadosRemotos = CriarMetadados("notes.txt", "HASH-COMPARTILHADO", DateTime.UtcNow.AddMinutes(-1));
        var envelopeRemoto = CriarEnvelope(idDispositivoRemoto, metadadosRemotos);
        var relogioLocal = new VectorClock(new Dictionary<Guid, long> { [idDispositivoLocal] = 1 });

        var resultado = CriarResolver().Resolver(
            metadadosLocais,
            relogioLocal,
            envelopeRemoto,
            "Dispositivo local",
            "Laptop remoto");

        Assert.False(resultado.ConflitoResolvido);
        Assert.Equal("notes.txt", resultado.VersaoLocal.RelativePath);
        Assert.Equal("notes.txt", resultado.VersaoRemota.RelativePath);
    }

    private static ConflictResolver CriarResolver() =>
        new(NullLogger<ConflictResolver>.Instance);

    private static TrackedFileItem CriarMetadados(string caminho, string hash, DateTime ultimaModificacaoUtc) =>
        new(caminho, hash, 10, ultimaModificacaoUtc, false, false);

    private static SyncEnvelope CriarEnvelope(Guid idDispositivoRemoto, TrackedFileItem metadadosRemotos) =>
        new(
            Guid.NewGuid(),
            idDispositivoRemoto,
            new VectorClock(new Dictionary<Guid, long> { [idDispositivoRemoto] = 1 }),
            [metadadosRemotos]);
}
