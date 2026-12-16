using System.Buffers;
using System.Security.Cryptography;
using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class FileChunkingServiceTests : IAsyncLifetime
{
    private const int TamanhoBloco = 65536;
    private readonly string _diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_diretorioTemporario);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_diretorioTemporario, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task DividirArquivoAsync_QuandoBlocosSaoReconstruidos_DevePreservarHashOriginal()
    {
        var caminhoArquivoOriginal = Path.Combine(_diretorioTemporario, "source.bin");
        var caminhoArquivoReconstruido = Path.Combine(_diretorioTemporario, "reconstructed.bin");
        var tamanhoArquivo = TamanhoBloco * 2 + 19;
        await CriarArquivoAsync(caminhoArquivoOriginal, tamanhoArquivo);
        var servico = new ServicoDivisaoArquivo();

        var resultado = await servico.DividirArquivoAsync(caminhoArquivoOriginal, TamanhoBloco);

        Assert.Equal(3, resultado.Blocos.Count);
        Assert.Collection(
            resultado.Blocos,
            bloco => Assert.Equal((0, 0L, TamanhoBloco), (bloco.IndiceBloco, bloco.Deslocamento, bloco.Comprimento)),
            bloco => Assert.Equal((1, (long)TamanhoBloco, TamanhoBloco), (bloco.IndiceBloco, bloco.Deslocamento, bloco.Comprimento)),
            bloco => Assert.Equal((2, (long)TamanhoBloco * 2, 19), (bloco.IndiceBloco, bloco.Deslocamento, bloco.Comprimento)));

        var resultadoReconstrucao = await ReconstruirArquivoAsync(
            caminhoArquivoOriginal,
            caminhoArquivoReconstruido,
            resultado.Blocos);
        var hashOriginal = await CalcularHashSha256Async(caminhoArquivoOriginal);
        var hashReconstruido = await CalcularHashSha256Async(caminhoArquivoReconstruido);

        Assert.Equal(tamanhoArquivo, resultadoReconstrucao.Tamanho);
        Assert.Equal(hashOriginal, resultado.HashArquivoSha256);
        Assert.Equal(hashOriginal, resultadoReconstrucao.HashSha256);
        Assert.Equal(hashOriginal, hashReconstruido);
    }

    [Fact]
    public async Task DividirArquivoAsync_QuandoRetomaAposChunkConfirmado_DeveRetornarSomenteChunksPendentes()
    {
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "resume.bin");
        await CriarArquivoAsync(caminhoArquivo, TamanhoBloco * 2 + 19);
        var servico = new ServicoDivisaoArquivo();

        var resultado = await servico.DividirArquivoAsync(caminhoArquivo, TamanhoBloco, 2);

        Assert.Collection(
            resultado.Blocos,
            bloco => Assert.Equal((2, (long)TamanhoBloco * 2, 19), (bloco.IndiceBloco, bloco.Deslocamento, bloco.Comprimento)));
        Assert.Equal(await CalcularHashSha256Async(caminhoArquivo), resultado.HashArquivoSha256);
    }

    [Fact]
    public async Task DividirArquivoAsync_QuandoArquivoGrande_DeveProcessarTodosOsBlocos()
    {
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "large.bin");
        var tamanhoArquivo = 101 * 1024 * 1024;
        await CriarArquivoAsync(caminhoArquivo, tamanhoArquivo);
        var servico = new ServicoDivisaoArquivo();

        var resultado = await servico.DividirArquivoAsync(caminhoArquivo);

        await using var fluxoArquivo = new FileStream(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hashEsperado = Convert.ToHexString(await SHA256.HashDataAsync(fluxoArquivo)).ToLowerInvariant();

        Assert.Equal(808, resultado.Blocos.Count);
        Assert.Equal((long)tamanhoArquivo, resultado.Blocos.Sum(bloco => (long)bloco.Comprimento));
        Assert.Equal(hashEsperado, resultado.HashArquivoSha256);
    }

    [Fact]
    public async Task DividirArquivoAsync_QuandoArquivoVazio_DeveRetornarHashDoConteudoVazio()
    {
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "empty.bin");
        await File.WriteAllBytesAsync(caminhoArquivo, []);
        var servico = new ServicoDivisaoArquivo();

        var resultado = await servico.DividirArquivoAsync(caminhoArquivo, TamanhoBloco);

        Assert.Empty(resultado.Blocos);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", resultado.HashArquivoSha256);
    }

    [Theory]
    [InlineData(65535)]
    [InlineData(262145)]
    public async Task DividirArquivoAsync_QuandoTamanhoBlocoSaiDoLimite_DeveLancarExcecao(int tamanhoBloco)
    {
        var servico = new ServicoDivisaoArquivo();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => servico.DividirArquivoAsync("unused.bin", tamanhoBloco));
    }

    private async Task CriarArquivoAsync(string caminhoArquivo, int tamanhoArquivo)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(TamanhoBloco);
        var bytesGravados = 0;

        try
        {
            await using var fluxoArquivo = new FileStream(
                caminhoArquivo,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            while (bytesGravados < tamanhoArquivo)
            {
                var quantidadeBytes = Math.Min(buffer.Length, tamanhoArquivo - bytesGravados);
                PreencherBuffer(buffer, quantidadeBytes, bytesGravados);
                await fluxoArquivo.WriteAsync(buffer.AsMemory(0, quantidadeBytes));
                bytesGravados += quantidadeBytes;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private async Task<(long Tamanho, string HashSha256)> ReconstruirArquivoAsync(
        string caminhoArquivoOriginal,
        string caminhoArquivoReconstruido,
        IReadOnlyList<InformacaoBlocoArquivo> blocos)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(TamanhoBloco);
        using var hashArquivo = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long tamanhoReconstruido = 0;

        try
        {
            await using var fluxoOriginal = new FileStream(
                caminhoArquivoOriginal,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using var fluxoReconstruido = new FileStream(
                caminhoArquivoReconstruido,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            foreach (var bloco in blocos)
            {
                fluxoOriginal.Position = bloco.Deslocamento;
                using var hashBloco = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await CopiarBlocoAsync(fluxoOriginal, fluxoReconstruido, buffer, bloco, hashArquivo, hashBloco);
                var hashBlocoCalculado = ConverterHashSha256(hashBloco.GetHashAndReset());
                Assert.Equal(bloco.HashSha256, hashBlocoCalculado);
                tamanhoReconstruido = checked(tamanhoReconstruido + bloco.Comprimento);
            }

            return (tamanhoReconstruido, ConverterHashSha256(hashArquivo.GetHashAndReset()));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static async Task CopiarBlocoAsync(
        Stream fluxoOrigem,
        Stream fluxoDestino,
        byte[] buffer,
        InformacaoBlocoArquivo bloco,
        IncrementalHash hashArquivo,
        IncrementalHash hashBloco)
    {
        var bytesRestantes = bloco.Comprimento;

        while (bytesRestantes > 0)
        {
            var bytesLidos = await fluxoOrigem.ReadAsync(buffer.AsMemory(0, Math.Min(bytesRestantes, buffer.Length)));
            Assert.True(bytesLidos > 0);
            await fluxoDestino.WriteAsync(buffer.AsMemory(0, bytesLidos));
            hashArquivo.AppendData(buffer.AsSpan(0, bytesLidos));
            hashBloco.AppendData(buffer.AsSpan(0, bytesLidos));
            bytesRestantes -= bytesLidos;
        }
    }

    private static async Task<string> CalcularHashSha256Async(string caminhoArquivo)
    {
        await using var fluxoArquivo = new FileStream(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hash = await SHA256.HashDataAsync(fluxoArquivo);

        return ConverterHashSha256(hash);
    }

    private static string ConverterHashSha256(byte[] hash)
    {
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void PreencherBuffer(byte[] buffer, int quantidadeBytes, int deslocamentoInicial)
    {
        for (var indice = 0; indice < quantidadeBytes; indice++)
        {
            buffer[indice] = (byte)((deslocamentoInicial + indice) % 251);
        }
    }
}
