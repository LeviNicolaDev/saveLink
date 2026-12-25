using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;
using Microsoft.Maui.LifecycleEvents;
using SaveLink.App.Persistence;
using SaveLink.App.Services;
#if WINDOWS
using SaveLink.App.Platforms.Windows;
#endif
using SaveLink.App.ViewModels;
using SaveLink.App.Views;
using SaveLink.App.Security;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Security;
using SaveLink.Core.Services;
using Serilog;
using ZXing.Net.Maui.Controls;

namespace SaveLink.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var construtorAplicativo = MauiApp.CreateBuilder();
		construtorAplicativo
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.UseBarcodeReader()
			.ConfigureFonts(configuradorFontes =>
			{
				configuradorFontes.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				configuradorFontes.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});
#if WINDOWS
		construtorAplicativo.ConfigureLifecycleEvents(eventos =>
			eventos.AddWindows(janelas => janelas.OnWindowCreated(WindowsBackgroundIntegration.Attach)));
#endif

		var diretorioLogs = Path.Combine(FileSystem.AppDataDirectory, "logs");
		Directory.CreateDirectory(diretorioLogs);
		var logSink = new InMemoryLogSink();
		var logger = new LoggerConfiguration()
			.MinimumLevel.Information()
			.WriteTo.File(
				Path.Combine(diretorioLogs, "savelink-.log"),
				rollingInterval: RollingInterval.Day)
			.WriteTo.Sink(logSink)
			.CreateLogger();
		construtorAplicativo.Logging.ClearProviders();
		construtorAplicativo.Logging.AddSerilog(logger, dispose: true);

		construtorAplicativo.Services.AddSingleton<AppShell>();
		construtorAplicativo.Services.AddTransient<MainPage>();
		construtorAplicativo.Services.AddTransient<DashboardPage>();
		construtorAplicativo.Services.AddTransient<OnboardingPage>();
		construtorAplicativo.Services.AddTransient<PairingPage>();
		construtorAplicativo.Services.AddTransient<FileExplorerPage>();
		construtorAplicativo.Services.AddTransient<TrashPage>();
		construtorAplicativo.Services.AddTransient<SettingsPage>();
		construtorAplicativo.Services.AddTransient<DashboardViewModel>();
		construtorAplicativo.Services.AddTransient<OnboardingViewModel>();
		construtorAplicativo.Services.AddTransient<PairingViewModel>();
		construtorAplicativo.Services.AddTransient<FileExplorerViewModel>();
		construtorAplicativo.Services.AddTransient<TrashViewModel>();
		construtorAplicativo.Services.AddTransient<SettingsViewModel>();
		construtorAplicativo.Services.AddTransient(
			_ => new DeviceKeyExchange(Guid.NewGuid(), DeviceInfo.Current.Name));
		construtorAplicativo.Services.AddSingleton<AppDbContext>();
		construtorAplicativo.Services.AddSingleton<IPreferences>(_ => Preferences.Default);
		construtorAplicativo.Services.AddSingleton<AppSettings>();
		construtorAplicativo.Services.AddSingleton(logSink);
		construtorAplicativo.Services.AddSingleton<TrashManagerFactory>();
		construtorAplicativo.Services.AddSingleton<ISecureStorage>(_ => SecureStorage.Default);
		construtorAplicativo.Services.AddSingleton<ISecureKeyStore, SecureKeyStore>();
		construtorAplicativo.Services.AddSingleton<IFileMetadataRepository, SqliteFileMetadataRepository>();
		construtorAplicativo.Services.AddSingleton<IPairedDeviceRepository, SqlitePairedDeviceRepository>();
		construtorAplicativo.Services.AddSingleton<ITransferQueueService, SqliteTransferQueueService>();
		construtorAplicativo.Services.AddSingleton<ISyncReconciler, SyncReconciler>();
		construtorAplicativo.Services.AddSingleton<BackgroundSyncCoordinator>();

		return construtorAplicativo.Build();
	}
}
