using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using SaveLink.App.Persistence;
using SaveLink.App.Security;
using SaveLink.Core.Interfaces;
using SaveLink.Core.Security;
using SaveLink.Core.Services;

namespace SaveLink.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var construtorAplicativo = MauiApp.CreateBuilder();
		construtorAplicativo
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.ConfigureFonts(configuradorFontes =>
			{
				configuradorFontes.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				configuradorFontes.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		construtorAplicativo.Services.AddSingleton<AppDbContext>();
		construtorAplicativo.Services.AddSingleton<ISecureStorage>(_ => SecureStorage.Default);
		construtorAplicativo.Services.AddSingleton<ISecureKeyStore, SecureKeyStore>();
		construtorAplicativo.Services.AddSingleton<IFileMetadataRepository, SqliteFileMetadataRepository>();
		construtorAplicativo.Services.AddSingleton<IPairedDeviceRepository, SqlitePairedDeviceRepository>();
		construtorAplicativo.Services.AddSingleton<ITransferQueueService, SqliteTransferQueueService>();

#if DEBUG
		construtorAplicativo.Logging.AddDebug();
#endif

		return construtorAplicativo.Build();
	}
}
