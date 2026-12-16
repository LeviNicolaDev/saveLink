using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class FolderWatcherServiceTests : IAsyncLifetime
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
    public async Task Start_QuandoArquivoEAlteradoRepetidamente_DeveEmitirUmaAlteracaoFinal()
    {
        var servico = await CriarServicoAsync();
        await using var observador = servico;
        var sinalAlteracao = new TaskCompletionSource<FolderChangeEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var quantidadeAlteracoes = 0;
        servico.ChangeDetected += (_, alteracao) =>
        {
            Interlocked.Increment(ref quantidadeAlteracoes);
            sinalAlteracao.TrySetResult(alteracao);
        };
        servico.Start();
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "notes.txt");

        for (var indice = 0; indice < 7; indice++)
        {
            await File.AppendAllTextAsync(caminhoArquivo, $"{indice}");
            await Task.Delay(50);
        }

        var alteracaoFinal = await sinalAlteracao.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(600);

        Assert.Equal(caminhoArquivo, alteracaoFinal.FullPath);
        Assert.Equal(1, Volatile.Read(ref quantidadeAlteracoes));
    }

    [Fact]
    public async Task Start_QuandoArquivoEstaBloqueado_DeveAguardarSuaLiberacao()
    {
        var servico = await CriarServicoAsync();
        await using var observador = servico;
        var sinalAlteracao = new TaskCompletionSource<FolderChangeEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        servico.ChangeDetected += (_, alteracao) => sinalAlteracao.TrySetResult(alteracao);
        servico.Start();
        var caminhoArquivo = Path.Combine(_diretorioTemporario, "locked.txt");
        var fluxoArquivo = new FileStream(caminhoArquivo, FileMode.Create, FileAccess.Write, FileShare.None);

        try
        {
            await fluxoArquivo.WriteAsync("locked"u8.ToArray());
            await fluxoArquivo.FlushAsync();
            await Task.Delay(650);

            Assert.False(sinalAlteracao.Task.IsCompleted);
        }
        finally
        {
            await fluxoArquivo.DisposeAsync();
        }

        var alteracao = await sinalAlteracao.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(caminhoArquivo, alteracao.FullPath);
    }

    [Fact]
    public async Task Start_QuandoArquivoCriadoEImediatamenteRenomeado_DeveEmitirSomenteOCaminhoAtual()
    {
        var servico = await CriarServicoAsync();
        await using var observador = servico;
        var sinalAlteracao = new TaskCompletionSource<FolderChangeEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var quantidadeAlteracoes = 0;
        servico.ChangeDetected += (_, alteracao) =>
        {
            Interlocked.Increment(ref quantidadeAlteracoes);
            sinalAlteracao.TrySetResult(alteracao);
        };
        servico.Start();
        var caminhoAntigo = Path.Combine(_diretorioTemporario, "transient.txt");
        var caminhoNovo = Path.Combine(_diretorioTemporario, "final.txt");

        await File.WriteAllTextAsync(caminhoAntigo, "content");
        File.Move(caminhoAntigo, caminhoNovo);
        var alteracao = await sinalAlteracao.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(600);

        Assert.Equal(caminhoNovo, alteracao.FullPath);
        Assert.Equal(1, Volatile.Read(ref quantidadeAlteracoes));
    }

    [Fact]
    public async Task Start_QuandoArquivoEstaEmDiretorioIgnorado_DeveFiltrarAntesDoDebounce()
    {
        var caminhoDiretorioIgnorado = Path.Combine(_diretorioTemporario, "ignored");
        Directory.CreateDirectory(caminhoDiretorioIgnorado);
        await File.WriteAllTextAsync(Path.Combine(_diretorioTemporario, ".savelinkignore"), "ignored/**\n");
        var servico = await CriarServicoAsync();
        await using var observador = servico;
        var quantidadeAlteracoes = 0;
        servico.ChangeDetected += (_, _) => Interlocked.Increment(ref quantidadeAlteracoes);
        servico.Start();

        await File.WriteAllTextAsync(Path.Combine(caminhoDiretorioIgnorado, "draft.txt"), "ignored");
        await Task.Delay(700);

        Assert.Equal(0, Volatile.Read(ref quantidadeAlteracoes));
    }

    [Fact]
    public async Task Start_QuandoArquivoERenomeado_DeveEmitirCaminhosNovoEAnterior()
    {
        var caminhoAntigo = Path.Combine(_diretorioTemporario, "before.txt");
        var caminhoNovo = Path.Combine(_diretorioTemporario, "after.txt");
        await File.WriteAllTextAsync(caminhoAntigo, "content");
        var servico = await CriarServicoAsync();
        await using var observador = servico;
        var sinalAlteracao = new TaskCompletionSource<FolderChangeEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        servico.ChangeDetected += (_, alteracao) => sinalAlteracao.TrySetResult(alteracao);
        servico.Start();

        File.Move(caminhoAntigo, caminhoNovo);
        var alteracao = await sinalAlteracao.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(WatcherChangeTypes.Renamed, alteracao.ChangeType);
        Assert.Equal(caminhoNovo, alteracao.FullPath);
        Assert.Equal(caminhoAntigo, alteracao.OldFullPath);
    }

    private async Task<FolderWatcherService> CriarServicoAsync()
    {
        var avaliador = await AvaliadorRegrasIgnoradas.CarregarAsync(_diretorioTemporario);
        var escopo = new EscopoSincronizacao(_diretorioTemporario, avaliador);
        return new FolderWatcherService(escopo);
    }
}
