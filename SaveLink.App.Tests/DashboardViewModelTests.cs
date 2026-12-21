using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Graphics;
using SaveLink.App.Persistence;
using SaveLink.App.ViewModels;
using SaveLink.Core.Domain;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Network;

namespace SaveLink.App.Tests;

public sealed class DashboardViewModelTests
{
    [Fact]
    public async Task RefreshAsync_QuandoHaTransferenciaEmAndamento_DeveExibirProgressoHistoricoEEstadoOffline()
    {
        var diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(diretorioTemporario);
        var contexto = new AppDbContext(Path.Combine(diretorioTemporario, "savelink.db"));
        SQLite.SQLiteAsyncConnection? conexao = null;

        try
        {
            conexao = await contexto.GetConnectionAsync();
            await conexao.InsertAsync(new TransferQueueEntity
            {
                FileHash = "hash-arquivo",
                RelativePath = Path.Combine("documentos", "relatorio.pdf"),
                FileSizeBytes = 8192,
                TotalChunks = 4,
                LastAckedChunkIndex = 1,
                Status = "InProgress",
                UpdatedAt = DateTime.UtcNow
            });

            var dispositivos = new FakePairedDeviceRepository(
                new List<DispositivoPareado>
                {
                    new(Guid.NewGuid(), "Laptop", "public-key", DateTime.UtcNow, true)
                });
            var viewModel = new DashboardViewModel(contexto, dispositivos, NullLogger<DashboardViewModel>.Instance);

            await viewModel.RefreshAsync();

            Assert.Equal(0.5, viewModel.TransferProgress);
            Assert.Equal("relatorio.pdf", viewModel.ActiveTransferName);
            Assert.Equal(1, viewModel.OfflineDevicesCount);
            Assert.Equal(0, viewModel.ConnectedDevicesCount);
            Assert.Equal(Color.FromArgb("#808080"), viewModel.TransportColor);
            Assert.Single(viewModel.Activities);
            Assert.Equal(
                SaveLink.App.Localization.LocalizedStringExtension.ObterTexto("Dashboard_ActivityInProgress"),
                viewModel.Activities[0].Status);
        }
        finally
        {
            if (conexao is not null)
            {
                await conexao.CloseAsync();
            }

            Directory.Delete(diretorioTemporario, true);
        }
    }

    [Theory]
    [InlineData(TransportType.LAN, "#2D9B6F")]
    [InlineData(TransportType.Relay, "#2878C7")]
    public async Task RefreshAsync_QuandoHaTransporteAtivo_DeveClassificarDispositivoEUsarCorDoTransporte(
        TransportType transporteAtivo,
        string corEsperada)
    {
        var diretorioTemporario = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(diretorioTemporario);
        var contexto = new AppDbContext(Path.Combine(diretorioTemporario, "savelink.db"));
        SQLite.SQLiteAsyncConnection? conexao = null;

        try
        {
            conexao = await contexto.GetConnectionAsync();
            var dispositivos = new FakePairedDeviceRepository(
                new List<DispositivoPareado>
                {
                    new(Guid.NewGuid(), "Laptop", "public-key", DateTime.UtcNow, true),
                    new(Guid.NewGuid(), "Desktop", "public-key", DateTime.UtcNow, true)
                });
            var roteador = new FakeTransportRouter(transporteAtivo);
            var viewModel = new DashboardViewModel(
                contexto,
                dispositivos,
                NullLogger<DashboardViewModel>.Instance,
                roteador);

            await viewModel.RefreshAsync();

            Assert.Equal(1, viewModel.ConnectedDevicesCount);
            Assert.Equal(transporteAtivo == TransportType.LAN ? 1 : 0, viewModel.LanDevicesCount);
            Assert.Equal(transporteAtivo == TransportType.Relay ? 1 : 0, viewModel.RelayDevicesCount);
            Assert.Equal(1, viewModel.OfflineDevicesCount);
            Assert.Equal(Color.FromArgb(corEsperada), viewModel.TransportColor);
        }
        finally
        {
            if (conexao is not null)
            {
                await conexao.CloseAsync();
            }

            Directory.Delete(diretorioTemporario, true);
        }
    }

    private sealed class FakeTransportRouter(TransportType? activeTransport) : ITransportRouter
    {
        public TransportType? ActiveTransport { get; } = activeTransport;

        public Task ConnectAsync(Guid remoteDeviceId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RefreshTransportAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SendChunkAsync(
            byte messageType,
            byte[] chunk,
            long fileSize,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakePairedDeviceRepository(IReadOnlyList<DispositivoPareado> dispositivos)
        : IPairedDeviceRepository
    {
        public Task<DispositivoPareado?> GetByIdAsync(Guid deviceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(dispositivos.FirstOrDefault(item => item.IdDispositivo == deviceId));
        }

        public Task<IReadOnlyList<DispositivoPareado>> GetAuthorizedAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(dispositivos);
        }

        public Task UpdateNetworkEndpointAsync(
            Guid deviceId,
            string ipAddress,
            int tcpPort,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
