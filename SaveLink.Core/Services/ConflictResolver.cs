using System.Globalization;
using Microsoft.Extensions.Logging;
using SaveLink.Core.Domain;

namespace SaveLink.Core.Services;

public sealed class ConflictResolver(ILogger<ConflictResolver> logger)
{
    private static readonly StringComparer ComparadorCaminhos =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public ResultadoResolucaoConflito Resolver(
        TrackedFileItem metadadosLocais,
        VectorClock relogioLocal,
        SyncEnvelope envelopeRemoto,
        string nomeDispositivoLocal,
        string nomeDispositivoRemoto)
    {
        ArgumentNullException.ThrowIfNull(metadadosLocais);
        ArgumentNullException.ThrowIfNull(relogioLocal);
        ArgumentNullException.ThrowIfNull(envelopeRemoto);
        ArgumentException.ThrowIfNullOrWhiteSpace(nomeDispositivoLocal);
        ArgumentException.ThrowIfNullOrWhiteSpace(nomeDispositivoRemoto);

        var metadadosRemotos = envelopeRemoto.Items.SingleOrDefault(metadados =>
            ComparadorCaminhos.Equals(
                NormalizarCaminho(metadados.RelativePath),
                NormalizarCaminho(metadadosLocais.RelativePath)));

        if (metadadosRemotos is null)
        {
            throw new InvalidOperationException(
                $"O envelope remoto não contém metadados para '{metadadosLocais.RelativePath}'.");
        }

        var relacaoVetorial = relogioLocal.CompararCom(envelopeRemoto.VectorClock);
        if (relacaoVetorial != RelacaoRelogioVetorial.Concorrente ||
            StringComparer.OrdinalIgnoreCase.Equals(metadadosLocais.FileHash, metadadosRemotos.FileHash))
        {
            return new ResultadoResolucaoConflito(
                relacaoVetorial,
                false,
                metadadosLocais,
                metadadosRemotos);
        }

        var manterVersaoLocal = CompararVersoes(metadadosLocais, metadadosRemotos) > 0;
        var versaoLocal = manterVersaoLocal
            ? metadadosLocais
            : metadadosLocais with
            {
                RelativePath = CriarCaminhoDeConflito(metadadosLocais, nomeDispositivoLocal)
            };
        var versaoRemota = manterVersaoLocal
            ? metadadosRemotos with
            {
                RelativePath = CriarCaminhoDeConflito(metadadosRemotos, nomeDispositivoRemoto)
            }
            : metadadosRemotos;
        var caminhoOriginal = manterVersaoLocal
            ? metadadosLocais.RelativePath
            : metadadosRemotos.RelativePath;
        var caminhoConflito = manterVersaoLocal
            ? versaoRemota.RelativePath
            : versaoLocal.RelativePath;

        logger.LogInformation(
            "Conflito de edições resolvido; a versão em {CaminhoOriginal} foi mantida com a versão concorrente em {CaminhoConflito}.",
            caminhoOriginal,
            caminhoConflito);

        return new ResultadoResolucaoConflito(
            relacaoVetorial,
            true,
            versaoLocal,
            versaoRemota);
    }

    private static int CompararVersoes(TrackedFileItem metadadosLocais, TrackedFileItem metadadosRemotos)
    {
        var comparacaoDatas = metadadosLocais.LastModifiedUtc.CompareTo(metadadosRemotos.LastModifiedUtc);
        if (comparacaoDatas != 0)
        {
            return comparacaoDatas;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(metadadosLocais.FileHash, metadadosRemotos.FileHash);
    }

    private static string CriarCaminhoDeConflito(TrackedFileItem metadados, string nomeDispositivo)
    {
        var caminhoNormalizado = NormalizarCaminho(metadados.RelativePath);
        var diretorio = Path.GetDirectoryName(caminhoNormalizado);
        var nomeArquivo = Path.GetFileNameWithoutExtension(caminhoNormalizado);
        var extensao = Path.GetExtension(caminhoNormalizado);
        var nomeDispositivoSeguro = SanitizarNomeDispositivo(nomeDispositivo);
        var dataModificacao = metadados.LastModifiedUtc.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var nomeConflito = $"{nomeArquivo}_conflito_{nomeDispositivoSeguro}_{dataModificacao}{extensao}";

        return string.IsNullOrEmpty(diretorio) ? nomeConflito : $"{diretorio}/{nomeConflito}";
    }

    private static string SanitizarNomeDispositivo(string nomeDispositivo)
    {
        const string caracteresInvalidos = "<>:\"/\\|?*";
        var nomeSeguro = string.Concat(nomeDispositivo.Select(caracter =>
            char.IsControl(caracter) || caracteresInvalidos.Contains(caracter) ? '_' : caracter)).Trim();

        if (string.IsNullOrWhiteSpace(nomeSeguro) || nomeSeguro is "." or "..")
        {
            throw new ArgumentException("O nome do dispositivo não pode formar um nome de arquivo válido.", nameof(nomeDispositivo));
        }

        return nomeSeguro;
    }

    private static string NormalizarCaminho(string caminho) => caminho.Replace('\\', '/');
}

public sealed record ResultadoResolucaoConflito(
    RelacaoRelogioVetorial RelacaoVetorial,
    bool ConflitoResolvido,
    TrackedFileItem VersaoLocal,
    TrackedFileItem VersaoRemota);
