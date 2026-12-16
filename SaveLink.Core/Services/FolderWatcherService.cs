using System.Collections.Concurrent;

namespace SaveLink.Core.Services;

public sealed class FolderWatcherService : IDisposable, IAsyncDisposable
{
    private static readonly TimeSpan IntervaloDebounce = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan IntervaloVerificacaoLock = TimeSpan.FromMilliseconds(100);
    private readonly EscopoSincronizacao _escopo;
    private readonly FileSystemWatcher _observador;
    private readonly object _sincronizacao = new();
    private readonly Dictionary<string, PendenciaAlteracao> _pendencias;
    private readonly ConcurrentDictionary<Task, byte> _tarefasEmExecucao = new();
    private readonly CancellationTokenSource _cancelamento = new();
    private bool _iniciado;
    private bool _descartado;

    public FolderWatcherService(EscopoSincronizacao escopo)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        _escopo = escopo;
        _pendencias = new Dictionary<string, PendenciaAlteracao>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        _observador = new FileSystemWatcher(escopo.DiretorioRaiz)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName |
                NotifyFilters.DirectoryName |
                NotifyFilters.LastWrite |
                NotifyFilters.Size
        };
        _observador.Created += AoAlterarArquivo;
        _observador.Changed += AoAlterarArquivo;
        _observador.Deleted += AoAlterarArquivo;
        _observador.Renamed += AoRenomearArquivo;
        _observador.Error += AoOcorrerErroNoObservador;
    }

    public event EventHandler<FolderChangeEventArgs>? ChangeDetected;

    public event EventHandler<FolderWatcherErrorEventArgs>? ProcessingFailed;

    public void Start()
    {
        lock (_sincronizacao)
        {
            ObjectDisposedException.ThrowIf(_descartado, this);

            if (_iniciado)
            {
                return;
            }

            _observador.EnableRaisingEvents = true;
            _iniciado = true;
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        Task[] tarefas;

        lock (_sincronizacao)
        {
            if (_descartado)
            {
                return;
            }

            _descartado = true;
            _observador.EnableRaisingEvents = false;
            _observador.Dispose();
            _cancelamento.Cancel();

            foreach (var pendencia in _pendencias.Values)
            {
                pendencia.Timer.Dispose();
            }

            _pendencias.Clear();
            tarefas = _tarefasEmExecucao.Keys.ToArray();
        }

        await Task.WhenAll(tarefas);
        _cancelamento.Dispose();
    }

    private void AoAlterarArquivo(object sender, FileSystemEventArgs evento)
    {
        if (!CaminhoPodeSerSincronizado(evento.FullPath))
        {
            return;
        }

        AgendarAlteracao(new FolderChangeEventArgs(evento.FullPath, evento.ChangeType));
    }

    private void AoRenomearArquivo(object sender, RenamedEventArgs evento)
    {
        var caminhoNovoPermitido = CaminhoPodeSerSincronizado(evento.FullPath);
        var caminhoAntigoPermitido = CaminhoPodeSerSincronizado(evento.OldFullPath);

        if (!caminhoNovoPermitido && !caminhoAntigoPermitido)
        {
            return;
        }

        var alteracao = caminhoNovoPermitido
            ? new FolderChangeEventArgs(
                evento.FullPath,
                WatcherChangeTypes.Renamed,
                caminhoAntigoPermitido ? evento.OldFullPath : null)
            : new FolderChangeEventArgs(evento.OldFullPath, WatcherChangeTypes.Deleted);

        AgendarAlteracao(alteracao);
    }

    private void AoOcorrerErroNoObservador(object sender, ErrorEventArgs evento)
    {
        ProcessingFailed?.Invoke(this, new FolderWatcherErrorEventArgs(evento.GetException()));
    }

    private bool CaminhoPodeSerSincronizado(string caminhoCompleto)
    {
        if (Directory.Exists(caminhoCompleto))
        {
            return false;
        }

        var caminhoRelativo = Path.GetRelativePath(_escopo.DiretorioRaiz, caminhoCompleto);

        if (Path.IsPathRooted(caminhoRelativo) ||
            caminhoRelativo == ".." ||
            caminhoRelativo.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
            caminhoRelativo.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal))
        {
            return false;
        }

        return !_escopo.DeveIgnorar(caminhoRelativo.Replace('\\', '/'));
    }

    private void AgendarAlteracao(FolderChangeEventArgs alteracao)
    {
        lock (_sincronizacao)
        {
            if (_descartado)
            {
                return;
            }

            if (_pendencias.TryGetValue(alteracao.FullPath, out var pendencia))
            {
                pendencia.Atualizar(alteracao, IntervaloDebounce);
                return;
            }

            pendencia = new PendenciaAlteracao(this, alteracao, IntervaloDebounce);
            _pendencias.Add(alteracao.FullPath, pendencia);
        }
    }

    private void AoExpirarDebounce(PendenciaAlteracao pendencia)
    {
        lock (_sincronizacao)
        {
            if (_descartado ||
                !_pendencias.TryGetValue(pendencia.Alteracao.FullPath, out var atual) ||
                !ReferenceEquals(atual, pendencia))
            {
                return;
            }

            pendencia.MarcarDebounceConcluido();

            if (pendencia.EstaProcessando)
            {
                return;
            }

            pendencia.IniciarProcessamento();
            var tarefa = Task.Run(() => ProcessarAlteracaoAsync(pendencia));
            _tarefasEmExecucao.TryAdd(tarefa, 0);
            _ = tarefa.ContinueWith(
                tarefaConcluida =>
                {
                    _tarefasEmExecucao.TryRemove(tarefaConcluida, out _);
                    _ = tarefaConcluida.Exception;
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private async Task ProcessarAlteracaoAsync(PendenciaAlteracao pendencia)
    {
        try
        {
            while (true)
            {
                _cancelamento.Token.ThrowIfCancellationRequested();
                Task sinalDebounce;
                long versaoAtual;
                FolderChangeEventArgs alteracaoParaVerificar;

                lock (_sincronizacao)
                {
                    if (_descartado ||
                        !_pendencias.TryGetValue(pendencia.Alteracao.FullPath, out var atual) ||
                        !ReferenceEquals(atual, pendencia))
                    {
                        return;
                    }

                    sinalDebounce = pendencia.GetSinalDebounce();
                    versaoAtual = pendencia.Versao;
                    alteracaoParaVerificar = pendencia.Alteracao;
                }

                await sinalDebounce.WaitAsync(_cancelamento.Token);
                var arquivoDisponivel = await AguardarArquivoDisponivelAsync(
                    alteracaoParaVerificar,
                    _cancelamento.Token);

                FolderChangeEventArgs? alteracao = null;

                lock (_sincronizacao)
                {
                    if (_descartado ||
                        !_pendencias.TryGetValue(alteracaoParaVerificar.FullPath, out var atual) ||
                        !ReferenceEquals(atual, pendencia))
                    {
                        return;
                    }

                    if (pendencia.Versao != versaoAtual || !pendencia.DebounceConcluido)
                    {
                        continue;
                    }

                    _pendencias.Remove(alteracaoParaVerificar.FullPath);
                    pendencia.Timer.Dispose();

                    if (arquivoDisponivel)
                    {
                        alteracao = pendencia.Alteracao;
                    }
                }

                if (alteracao is null)
                {
                    return;
                }

                ChangeDetected?.Invoke(this, alteracao);
                return;
            }
        }
        catch (OperationCanceledException) when (_cancelamento.IsCancellationRequested)
        {
        }
        catch (Exception erro)
        {
            ProcessingFailed?.Invoke(this, new FolderWatcherErrorEventArgs(erro));
        }
    }

    private static async Task<bool> AguardarArquivoDisponivelAsync(
        FolderChangeEventArgs alteracao,
        CancellationToken tokenCancelamento)
    {
        if (alteracao.ChangeType == WatcherChangeTypes.Deleted)
        {
            return true;
        }

        while (File.Exists(alteracao.FullPath))
        {
            tokenCancelamento.ThrowIfCancellationRequested();

            try
            {
                await using var fluxoArquivo = new FileStream(
                    alteracao.FullPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.None,
                    bufferSize: 1,
                    FileOptions.Asynchronous);
                return true;
            }
            catch (IOException)
            {
                await Task.Delay(IntervaloVerificacaoLock, tokenCancelamento);
            }
        }

        return false;
    }

    private sealed class PendenciaAlteracao
    {
        private TaskCompletionSource _sinalDebounce = NovoSinalDebounce();

        public PendenciaAlteracao(
            FolderWatcherService servico,
            FolderChangeEventArgs alteracao,
            TimeSpan intervaloDebounce)
        {
            Alteracao = alteracao;
            Timer = new Timer(
                static estado =>
                {
                    var pendencia = (PendenciaAlteracao)estado!;
                    pendencia.Servico.AoExpirarDebounce(pendencia);
                },
                this,
                intervaloDebounce,
                Timeout.InfiniteTimeSpan);
            Servico = servico;
        }

        private FolderWatcherService Servico { get; }

        public FolderChangeEventArgs Alteracao { get; private set; }

        public Timer Timer { get; }

        public long Versao { get; private set; }

        public bool DebounceConcluido { get; private set; }

        public bool EstaProcessando { get; private set; }

        public Task GetSinalDebounce() => _sinalDebounce.Task;

        public void Atualizar(FolderChangeEventArgs alteracao, TimeSpan intervaloDebounce)
        {
            Alteracao = alteracao;
            Versao++;
            DebounceConcluido = false;
            _sinalDebounce = NovoSinalDebounce();
            Timer.Change(intervaloDebounce, Timeout.InfiniteTimeSpan);
        }

        public void MarcarDebounceConcluido()
        {
            DebounceConcluido = true;
            _sinalDebounce.TrySetResult();
        }

        public void IniciarProcessamento() => EstaProcessando = true;

        private static TaskCompletionSource NovoSinalDebounce() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

public sealed class FolderChangeEventArgs : EventArgs
{
    public FolderChangeEventArgs(string fullPath, WatcherChangeTypes changeType, string? oldFullPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        FullPath = fullPath;
        ChangeType = changeType;
        OldFullPath = oldFullPath;
    }

    public string FullPath { get; }

    public WatcherChangeTypes ChangeType { get; }

    public string? OldFullPath { get; }
}

public sealed class FolderWatcherErrorEventArgs : EventArgs
{
    public FolderWatcherErrorEventArgs(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Exception = exception;
    }

    public Exception Exception { get; }
}
