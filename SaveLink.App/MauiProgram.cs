using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;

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

#if DEBUG
		construtorAplicativo.Logging.AddDebug();
#endif

		return construtorAplicativo.Build();
	}
}
