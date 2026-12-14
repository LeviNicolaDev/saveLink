using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class SaveLinkIgnoreEvaluatorTests : IAsyncLifetime
{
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
    public async Task DeveIgnorar_QuandoRegraGlobalTemCuringas_DeveIdentificarArquivosAninhados()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_diretorioTemporario, ".savelinkignore"),
            "# generated files\n*.tmp\ncache/**\nreport-?.txt\n**/secrets.txt\n");
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);

        Assert.True(avaliador.DeveIgnorar("draft.tmp"));
        Assert.True(avaliador.DeveIgnorar("folder/draft.tmp"));
        Assert.True(avaliador.DeveIgnorar("cache/nested/item.bin"));
        Assert.True(avaliador.DeveIgnorar("report-1.txt"));
        Assert.True(avaliador.DeveIgnorar("folder/deep/secrets.txt"));
        Assert.False(avaliador.DeveIgnorar("report-10.txt"));
        Assert.False(avaliador.DeveIgnorar("notes.txt"));
    }

    [Fact]
    public async Task DeveIgnorar_QuandoRegraEstaEmSubdiretorio_DeveAplicarSomenteNesseLocal()
    {
        var diretorioPrivado = Path.Combine(_diretorioTemporario, "private");
        Directory.CreateDirectory(diretorioPrivado);
        await File.WriteAllTextAsync(Path.Combine(diretorioPrivado, ".savelinkignore"), "*.secret\n");
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);

        Assert.True(avaliador.DeveIgnorar("private/key.secret"));
        Assert.False(avaliador.DeveIgnorar("public/key.secret"));
        Assert.False(avaliador.DeveIgnorar("key.secret"));
    }

    [Fact]
    public async Task DeveIgnorar_QuandoRegraLocalNegada_DeveSubstituirRegraGlobalAnterior()
    {
        var diretorioDocumentos = Path.Combine(_diretorioTemporario, "documents");
        Directory.CreateDirectory(diretorioDocumentos);
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, ".savelinkignore"), "*.log\n");
        await File.WriteAllTextAsync(Path.Combine(diretorioDocumentos, ".savelinkignore"), "!keep.log\n");
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);

        Assert.False(avaliador.DeveIgnorar("documents/keep.log"));
        Assert.True(avaliador.DeveIgnorar("documents/other.log"));
        Assert.True(avaliador.DeveIgnorar("other/keep.log"));
    }

    [Theory]
    [InlineData(".savelink_trash")]
    [InlineData(".savelink_trash/deleted.txt")]
    [InlineData("nested/.savelink_trash/deleted.txt")]
    [InlineData("upload.part")]
    [InlineData("nested/upload.part")]
    [InlineData("database-wal")]
    [InlineData("nested/database-shm")]
    public async Task DeveIgnorar_QuandoCaminhoEstaExcluidoPorSeguranca_DeveIgnorarMesmoComNegacao(string caminhoRelativo)
    {
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, ".savelinkignore"), "!**\n");
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);

        Assert.True(avaliador.DeveIgnorar(caminhoRelativo));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("C:\\outside.txt")]
    [InlineData("/outside.txt")]
    [InlineData("folder/../outside.txt")]
    public async Task DeveIgnorar_QuandoCaminhoRelativoEInvalido_DeveLancarExcecao(string caminhoRelativo)
    {
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);

        Assert.Throws<ArgumentException>(() => avaliador.DeveIgnorar(caminhoRelativo));
    }

    [Fact]
    public async Task CarregarAsync_QuandoDiretorioRaizNaoExiste_DeveLancarExcecao()
    {
        var diretorioInexistente = Path.Combine(_diretorioTemporario, "missing");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => AvaliadorRegrasIgnoradas.CarregarAsync(diretorioInexistente));
    }

    [Fact]
    public async Task EscopoSincronizacao_QuandoPastaCompleta_DeveAplicarRegrasDeExclusao()
    {
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, ".savelinkignore"), "*.tmp\n");
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);
        var escopo = new EscopoSincronizacao(_diretorioTemporario, avaliador);

        Assert.Equal(ModoEscopoSincronizacao.PastaCompleta, escopo.Modo);
        Assert.True(escopo.DeveIncluir("notes.txt"));
        Assert.True(escopo.DeveIgnorar("draft.tmp"));
        Assert.True(escopo.DeveIgnorar(".savelink_trash/file.txt"));
    }

    [Fact]
    public async Task EscopoSincronizacao_QuandoArquivosSaoSelecionados_DeveIncluirSomenteArquivosPermitidos()
    {
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, ".savelinkignore"), "*.tmp\n");
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);
        var escopo = new EscopoSincronizacao(
            _diretorioTemporario,
            ["notes.txt", "draft.tmp", ".savelink_trash/deleted.txt"],
            avaliador);

        Assert.Equal(ModoEscopoSincronizacao.ArquivosSelecionados, escopo.Modo);
        Assert.True(escopo.DeveIncluir("notes.txt"));
        Assert.False(escopo.DeveIncluir("other.txt"));
        Assert.True(escopo.DeveIgnorar("draft.tmp"));
        Assert.True(escopo.DeveIgnorar(".savelink_trash/deleted.txt"));
        Assert.Equal(3, escopo.CaminhosSelecionados.Count);
    }

    [Fact]
    public async Task EscopoSincronizacao_QuandoArquivoFicaForaDaRaiz_DeveRejeitarCaminho()
    {
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);

        Assert.Throws<ArgumentException>(
            () => new EscopoSincronizacao(_diretorioTemporario, ["../outside.txt"], avaliador));
    }
}
