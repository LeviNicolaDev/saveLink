using System.Text.Json.Nodes;
using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class LocalTrashManagerTests : IAsyncLifetime
{
    private readonly string _diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_diretorioTemporario);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        if (Directory.Exists(_diretorioTemporario))
        {
            Directory.Delete(_diretorioTemporario, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task MoveToTrashAsync_QuandoArquivoExiste_DeveMoverERegistrarOrigemETimestamp()
    {
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "notes.txt");
        await File.WriteAllTextAsync(caminhoArquivo, "conteúdo");
        var gerenciador = new LocalTrashManager(_diretorioTemporario);

        var id = await gerenciador.MoveToTrashAsync("notes.txt");
        var caminhoNaLixeira = Path.Combine(_diretorioTemporario, ".savelink_trash", id);
        var caminhoManifesto = Path.Combine(_diretorioTemporario, ".savelink_trash", "manifest.json");
        var manifesto = JsonNode.Parse(await File.ReadAllTextAsync(caminhoManifesto))!;
        var item = manifesto["items"]![0]!;

        Assert.False(File.Exists(caminhoArquivo));
        Assert.Equal("conteúdo", await File.ReadAllTextAsync(caminhoNaLixeira));
        Assert.Equal("notes.txt", item["relativePath"]!.GetValue<string>());
        Assert.True(DateTimeOffset.TryParse(item["deletedAtUtc"]!.GetValue<string>(), out _));
    }

    [Fact]
    public async Task RestoreFromTrashAsync_QuandoDiretorioOriginalFoiRemovido_DeveRestaurarLocalizacaoExata()
    {
        var diretorioOriginal = Path.Combine(_diretorioTemporario, "nested", "folder");
        Directory.CreateDirectory(diretorioOriginal);
        var caminhoArquivo = Path.Combine(diretorioOriginal, "notes.txt");
        await File.WriteAllTextAsync(caminhoArquivo, "conteúdo");
        var gerenciador = new LocalTrashManager(_diretorioTemporario);
        var id = await gerenciador.MoveToTrashAsync("nested/folder/notes.txt");
        Directory.Delete(diretorioOriginal, recursive: true);

        await gerenciador.RestoreFromTrashAsync(id);

        Assert.Equal("conteúdo", await File.ReadAllTextAsync(caminhoArquivo));
        var manifesto = JsonNode.Parse(await File.ReadAllTextAsync(
            Path.Combine(_diretorioTemporario, ".savelink_trash", "manifest.json")))!;
        Assert.Empty(manifesto["items"]!.AsArray());
    }

    [Fact]
    public async Task GetItemsAsync_QuandoHaItensNaLixeira_DeveListarOrigemEDataDeExclusao()
    {
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, "notes.txt"), "conteúdo");
        var gerenciador = new LocalTrashManager(_diretorioTemporario);
        var id = await gerenciador.MoveToTrashAsync("notes.txt");

        var itensObtidos = await gerenciador.GetItemsAsync();

        var itemObtido = Assert.Single(itensObtidos);
        Assert.Equal(id, itemObtido.Id);
        Assert.Equal("notes.txt", itemObtido.RelativePath);
        Assert.True(itemObtido.DeletedAtUtc <= DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task DeletePermanentlyAsync_QuandoItemExiste_DeveExcluirArquivoEManifesto()
    {
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, "notes.txt"), "conteúdo");
        var gerenciador = new LocalTrashManager(_diretorioTemporario);
        var id = await gerenciador.MoveToTrashAsync("notes.txt");
        var caminhoNaLixeira = Path.Combine(_diretorioTemporario, ".savelink_trash", id);

        await gerenciador.DeletePermanentlyAsync(id);

        Assert.False(File.Exists(caminhoNaLixeira));
        Assert.Empty(await gerenciador.GetItemsAsync());
    }

    [Fact]
    public async Task PurgeExpiredTrashAsync_QuandoHaItensDentroEForaDaRetencao_DeveExpurgarSomenteOsExpirados()
    {
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, "expired.txt"), "antigo");
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, "recent.txt"), "recente");
        var gerenciador = new LocalTrashManager(_diretorioTemporario);
        var idExpirado = await gerenciador.MoveToTrashAsync("expired.txt");
        var idRecente = await gerenciador.MoveToTrashAsync("recent.txt");
        var caminhoManifesto = Path.Combine(_diretorioTemporario, ".savelink_trash", "manifest.json");
        var manifesto = JsonNode.Parse(await File.ReadAllTextAsync(caminhoManifesto))!;
        manifesto["items"]![0]!["deletedAtUtc"] = DateTimeOffset.UtcNow.AddDays(-8).ToString("O");
        await File.WriteAllTextAsync(caminhoManifesto, manifesto.ToJsonString());

        await gerenciador.PurgeExpiredTrashAsync();

        Assert.False(File.Exists(Path.Combine(_diretorioTemporario, ".savelink_trash", idExpirado)));
        Assert.True(File.Exists(Path.Combine(_diretorioTemporario, ".savelink_trash", idRecente)));
        var manifestoAtualizado = JsonNode.Parse(await File.ReadAllTextAsync(caminhoManifesto))!;
        Assert.Single(manifestoAtualizado["items"]!.AsArray());
        Assert.Equal(idRecente, manifestoAtualizado["items"]![0]!["id"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData(".savelink_trash/manifest.json")]
    public async Task MoveToTrashAsync_QuandoCaminhoSaiDaRaizOuApontaParaLixeira_DeveRejeitar(
        string caminhoRelativo)
    {
        var gerenciador = new LocalTrashManager(_diretorioTemporario);

        await Assert.ThrowsAsync<ArgumentException>(
            () => gerenciador.MoveToTrashAsync(caminhoRelativo));
    }
}
