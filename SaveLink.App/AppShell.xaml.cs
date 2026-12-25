using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Storage;
using SaveLink.App.Views;

namespace SaveLink.App;

public partial class AppShell : Shell
{
	public AppShell(IServiceProvider serviceProvider)
	{
		InitializeComponent();
		InicioContent.Content = Preferences.Default.Get("onboardingCompleted", false)
			? serviceProvider.GetRequiredService<DashboardPage>()
			: serviceProvider.GetRequiredService<OnboardingPage>();
		ExplorerContent.Content = serviceProvider.GetRequiredService<FileExplorerPage>();
		TrashContent.Content = serviceProvider.GetRequiredService<TrashPage>();
		SettingsContent.Content = serviceProvider.GetRequiredService<SettingsPage>();
		Routing.RegisterRoute(nameof(MainPage), typeof(MainPage));
		Routing.RegisterRoute(nameof(DashboardPage), typeof(DashboardPage));
		Routing.RegisterRoute(nameof(PairingPage), typeof(PairingPage));
		Routing.RegisterRoute(nameof(FileExplorerPage), typeof(FileExplorerPage));
		Routing.RegisterRoute(nameof(TrashPage), typeof(TrashPage));
		Routing.RegisterRoute(nameof(SettingsPage), typeof(SettingsPage));
	}
}
