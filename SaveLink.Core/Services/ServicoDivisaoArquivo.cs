using System.Buffers;
using System.Security.Cryptography;

namespace SaveLink.Core.Services;

public sealed class ServicoDivisaoArquivo : IServicoDivisaoArquivo
{
    public async Task<ResultadoDivisaoArquivo> DividirArquivoAsync(
        string caminhoArquivo,
        int tamanhoBloco = IServicoDivisaoArquivo.TamanhoBlocoPadrao,
        CancellationToken tokenCancelamento = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caminhoArquivo);
        ValidarTamanhoBloco(tamanhoBloco);
        tokenCancelamento.ThrowIfCancellationRequested();

        await using var fluxoArquivo = new FileStream(
            caminhoArquivo,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hashArquivo = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var blocos = await LerBlocosAsync(fluxoArquivo, tamanhoBloco, hashArquivo, tokenCancelamento);
        var hashCompleto = Convert.ToHexString(hashArquivo.GetHashAndReset()).ToLowerInvariant();

        return new ResultadoDivisaoArquivo(hashCompleto, blocos);
    }

    private static void ValidarTamanhoBloco(int tamanhoBloco)
    {
        if (tamanhoBloco is < IServicoDivisaoArquivo.TamanhoBlocoMinimo or > IServicoDivisaoArquivo.TamanhoBlocoMaximo)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tamanhoBloco),
                tamanhoBloco,
                $"O tamanho do bloco deve estar entre {IServicoDivisaoArquivo.TamanhoBlocoMinimo} e {IServicoDivisaoArquivo.TamanhoBlocoMaximo} bytes.");
        }
    }

    private static async Task<IReadOnlyList<InformacaoBlocoArquivo>> LerBlocosAsync(
        Stream fluxoArquivo,
        int tamanhoBloco,
        IncrementalHash hashArquivo,
        CancellationToken tokenCancelamento)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(tamanhoBloco);
        var blocos = new List<InformacaoBlocoArquivo>();
        long deslocamento = 0;

        try
        {
            while (true)
            {
                var bytesLidos = await LerProximoBlocoAsync(
                    fluxoArquivo,
                    buffer.AsMemory(0, tamanhoBloco),
                    tamanhoBloco,
                    tokenCancelamento);

                if (bytesLidos == 0)
                {
                    return blocos.AsReadOnly();
                }

                var informacaoBloco = CriarInformacaoBloco(
                    blocos.Count,
                    deslocamento,
                    buffer,
                    bytesLidos,
                    hashArquivo);
                blocos.Add(informacaoBloco);
                deslocamento = checked(deslocamento + bytesLidos);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static InformacaoBlocoArquivo CriarInformacaoBloco(
        int indiceBloco,
        long deslocamento,
        byte[] buffer,
        int bytesLidos,
        IncrementalHash hashArquivo)
    {
        var conteudoBloco = buffer.AsSpan(0, bytesLidos);
        hashArquivo.AppendData(conteudoBloco);
        var hashBloco = SHA256.HashData(conteudoBloco);

        return new InformacaoBlocoArquivo(
            indiceBloco,
            deslocamento,
            bytesLidos,
            Convert.ToHexString(hashBloco).ToLowerInvariant());
    }

    private static async Task<int> LerProximoBlocoAsync(
        Stream fluxoArquivo,
        Memory<byte> buffer,
        int tamanhoBloco,
        CancellationToken tokenCancelamento)
    {
        var totalBytesLidos = 0;

        while (totalBytesLidos < tamanhoBloco)
        {
            var bytesLidos = await fluxoArquivo.ReadAsync(buffer[totalBytesLidos..], tokenCancelamento);

            if (bytesLidos == 0)
            {
                break;
            }

            totalBytesLidos += bytesLidos;
        }

        return totalBytesLidos;
    }
}
