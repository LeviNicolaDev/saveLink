using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.ApplicationModel;
using SaveLink.App.Localization;
using SaveLink.App.Persistence;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Network;

namespace SaveLink.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    private const string StatusInProgress = "InProgress";
    private const int MaxActivityItems = 10;
    private readonly AppDbContext _contexto;
    private readonly IPairedDeviceRepository _repositorioDispositivos;
    private readonly ILogger<DashboardViewModel> _logger;
    private readonly ITransportRouter? _roteadorTransporte;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private CancellationTokenSource? _monitoringCts;
    private Task? _monitoringTask;
    private string? _arquivoAnterior;
    private long _bytesConfirmadosAnterior;
    private DateTimeOffset _amostraAnteriorUtc;

    private int _connectedDevicesCount;
    private int _lanDevicesCount;
    private int _relayDevicesCount;
    private int _offlineDevicesCount;
    private string _currentSpeed = "0 KB/s";
    private string _pingText = string.Empty;
    private string _transportStatus = string.Empty;
    private Color _transportColor = Color.FromArgb("#808080");
    private string _activeTransferName = string.Empty;
    private double _transferProgress;
    private string _transferProgressText = "0%";

    public int ConnectedDevicesCount
    {
        get => _connectedDevicesCount;
        private set => SetProperty(ref _connectedDevicesCount, value);
    }

    public int LanDevicesCount
    {
        get => _lanDevicesCount;
        private set => SetProperty(ref _lanDevicesCount, value);
    }

    public int RelayDevicesCount
    {
        get => _relayDevicesCount;
        private set => SetProperty(ref _relayDevicesCount, value);
    }

    public int OfflineDevicesCount
    {
        get => _offlineDevicesCount;
        private set => SetProperty(ref _offlineDevicesCount, value);
    }

    public string CurrentSpeed
    {
        get => _currentSpeed;
        private set => SetProperty(ref _currentSpeed, value);
    }

    public string PingText
    {
        get => _pingText;
        private set => SetProperty(ref _pingText, value);
    }

    public string TransportStatus
    {
        get => _transportStatus;
        private set => SetProperty(ref _transportStatus, value);
    }

    public Color TransportColor
    {
        get => _transportColor;
        private set => SetProperty(ref _transportColor, value);
    }

    public string ActiveTransferName
    {
        get => _activeTransferName;
        private set => SetProperty(ref _activeTransferName, value);
    }

    public double TransferProgress
    {
        get => _transferProgress;
        private set => SetProperty(ref _transferProgress, value);
    }

    public string TransferProgressText
    {
        get => _transferProgressText;
        private set => SetProperty(ref _transferProgressText, value);
    }

    public ObservableCollection<ActivityLogItem> Activities { get; } = [];

    public bool HasActivities => Activities.Count > 0;

    public DashboardViewModel(
        AppDbContext contexto,
        IPairedDeviceRepository repositorioDispositivos,
        ILogger<DashboardViewModel> logger,
        ITransportRouter? roteadorTransporte = null)
    {
        _contexto = contexto;
        _repositorioDispositivos = repositorioDispositivos;
        _logger = logger;
        _roteadorTransporte = roteadorTransporte;
        PingText = LocalizedStringExtension.ObterTexto("Dashboard_PingUnavailable");
        TransportStatus = LocalizedStringExtension.ObterTexto("Dashboard_TransportOffline");
        ActiveTransferName = LocalizedStringExtension.ObterTexto("Dashboard_NoActiveTransfer");
        TransferProgressText = 0.ToString("P0");
    }

    [RelayCommand]
    private void StartMonitoring()
    {
        if (_monitoringTask is { IsCompleted: false })
        {
            return;
        }

        _monitoringCts?.Dispose();
        _monitoringCts = new CancellationTokenSource();
        _monitoringTask = MonitorAsync(_monitoringCts.Token);
    }

    [RelayCommand]
    private async Task StopMonitoringAsync()
    {
        if (_monitoringCts is null)
        {
            return;
        }

        await _monitoringCts.CancelAsync();

        if (_monitoringTask is not null)
        {
            await _monitoringTask;
        }

        _monitoringCts.Dispose();
        _monitoringCts = null;
        _monitoringTask = null;
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _refreshGate.WaitAsync(cancellationToken);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dispositivos = await _repositorioDispositivos.GetAuthorizedAsync(cancellationToken);
            var conexao = await _contexto.GetConnectionAsync();
            var transferencias = await conexao.Table<TransferQueueEntity>()
                .OrderByDescending(item => item.UpdatedAt)
                .ToListAsync();
            cancellationToken.ThrowIfCancellationRequested();

            var agoraUtc = DateTimeOffset.UtcNow;
            var transferenciaAtiva = transferencias.FirstOrDefault(item =>
                string.Equals(item.Status, StatusInProgress, StringComparison.OrdinalIgnoreCase));
            var velocidadeBytesPorSegundo = CalcularVelocidade(transferenciaAtiva, agoraUtc);
            var snapshot = CriarSnapshot(dispositivos.Count, transferenciaAtiva, transferencias, velocidadeBytesPorSegundo);

            if (Application.Current is not null && !MainThread.IsMainThread)
            {
                await MainThread.InvokeOnMainThreadAsync(() => AplicarSnapshot(snapshot));
            }
            else
            {
                AplicarSnapshot(snapshot);
            }
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task MonitorAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RefreshAsync(cancellationToken);

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await RefreshAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Dashboard metrics monitoring failed.");
        }
    }

    private long CalcularVelocidade(TransferQueueEntity? transferenciaAtiva, DateTimeOffset agoraUtc)
    {
        if (transferenciaAtiva is null || transferenciaAtiva.TotalChunks <= 0 || transferenciaAtiva.FileSizeBytes <= 0)
        {
            RedefinirAmostra();
            return 0;
        }

        var chunksConfirmados = Math.Clamp(transferenciaAtiva.LastAckedChunkIndex + 1, 0, transferenciaAtiva.TotalChunks);
        var bytesConfirmados = transferenciaAtiva.FileSizeBytes * chunksConfirmados / transferenciaAtiva.TotalChunks;
        var segundosDecorridos = (agoraUtc - _amostraAnteriorUtc).TotalSeconds;
        var velocidade = transferenciaAtiva.FileHash == _arquivoAnterior && segundosDecorridos > 0
            ? Math.Max(0, (long)((bytesConfirmados - _bytesConfirmadosAnterior) / segundosDecorridos))
            : 0;

        _arquivoAnterior = transferenciaAtiva.FileHash;
        _bytesConfirmadosAnterior = bytesConfirmados;
        _amostraAnteriorUtc = agoraUtc;
        return velocidade;
    }

    private void RedefinirAmostra()
    {
        _arquivoAnterior = null;
        _bytesConfirmadosAnterior = 0;
        _amostraAnteriorUtc = default;
    }

    private DashboardSnapshot CriarSnapshot(
        int dispositivosAutorizados,
        TransferQueueEntity? transferenciaAtiva,
        IReadOnlyList<TransferQueueEntity> transferencias,
        long velocidadeBytesPorSegundo)
    {
        var transporteAtivo = _roteadorTransporte?.ActiveTransport;
        var dispositivosConectados = transporteAtivo is null ? 0 : Math.Min(1, dispositivosAutorizados);
        var progresso = transferenciaAtiva is null || transferenciaAtiva.TotalChunks <= 0
            ? 0
            : Math.Clamp((transferenciaAtiva.LastAckedChunkIndex + 1d) / transferenciaAtiva.TotalChunks, 0, 1);
        var atividades = transferencias
            .Take(MaxActivityItems)
            .Select(CriarItemDeAtividade)
            .ToArray();

        return new DashboardSnapshot(
            dispositivosConectados,
            transporteAtivo == TransportType.LAN ? dispositivosConectados : 0,
            transporteAtivo == TransportType.Relay ? dispositivosConectados : 0,
            Math.Max(0, dispositivosAutorizados - dispositivosConectados),
            FormatarVelocidade(velocidadeBytesPorSegundo),
            transporteAtivo,
            transferenciaAtiva,
            progresso,
            atividades);
    }

    private void AplicarSnapshot(DashboardSnapshot snapshot)
    {
        ConnectedDevicesCount = snapshot.DispositivosConectados;
        LanDevicesCount = snapshot.DispositivosLan;
        RelayDevicesCount = snapshot.DispositivosRelay;
        OfflineDevicesCount = snapshot.DispositivosOffline;
        CurrentSpeed = snapshot.Velocidade;
        TransportStatus = snapshot.TransporteAtivo switch
        {
            TransportType.LAN => LocalizedStringExtension.ObterTexto("Dashboard_TransportLan"),
            TransportType.Relay => LocalizedStringExtension.ObterTexto("Dashboard_TransportRelay"),
            _ => LocalizedStringExtension.ObterTexto("Dashboard_TransportOffline")
        };
        TransportColor = snapshot.TransporteAtivo switch
        {
            TransportType.LAN => Color.FromArgb("#2D9B6F"),
            TransportType.Relay => Color.FromArgb("#2878C7"),
            _ => Color.FromArgb("#808080")
        };
        ActiveTransferName = snapshot.TransferenciaAtiva is null
            ? LocalizedStringExtension.ObterTexto("Dashboard_NoActiveTransfer")
            : Path.GetFileName(snapshot.TransferenciaAtiva.RelativePath);
        TransferProgress = snapshot.Progresso;
        TransferProgressText = snapshot.Progresso.ToString("P0");

        Activities.Clear();

        foreach (var atividade in snapshot.Atividades)
        {
            Activities.Add(atividade);
        }

        OnPropertyChanged(nameof(HasActivities));
    }

    private static ActivityLogItem CriarItemDeAtividade(TransferQueueEntity transferencia)
    {
        var status = transferencia.Status.ToUpperInvariant() switch
        {
            "INPROGRESS" => LocalizedStringExtension.ObterTexto("Dashboard_ActivityInProgress"),
            "COMPLETED" => LocalizedStringExtension.ObterTexto("Dashboard_ActivityCompleted"),
            "FAILED" => LocalizedStringExtension.ObterTexto("Dashboard_ActivityFailed"),
            "QUEUED" => LocalizedStringExtension.ObterTexto("Dashboard_ActivityQueued"),
            _ => LocalizedStringExtension.ObterTexto("Dashboard_ActivityUnknown")
        };

        return new ActivityLogItem(
            Path.GetFileName(transferencia.RelativePath),
            status,
            transferencia.UpdatedAt.ToLocalTime().ToString("g"));
    }

    private static string FormatarVelocidade(long bytesPorSegundo)
    {
        var velocidadeKb = Math.Max(0, bytesPorSegundo) / 1024d;

        return velocidadeKb >= 1024
            ? $"{velocidadeKb / 1024:0.##} MB/s"
            : $"{velocidadeKb:0.##} KB/s";
    }

    private sealed record DashboardSnapshot(
        int DispositivosConectados,
        int DispositivosLan,
        int DispositivosRelay,
        int DispositivosOffline,
        string Velocidade,
        TransportType? TransporteAtivo,
        TransferQueueEntity? TransferenciaAtiva,
        double Progresso,
        IReadOnlyList<ActivityLogItem> Atividades);
}

public sealed record ActivityLogItem(string FileName, string Status, string UpdatedAt);
