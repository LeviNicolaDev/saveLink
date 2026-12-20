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
		Routing.RegisterRoute(nameof(MainPage), typeof(MainPage));
		Routing.RegisterRoute(nameof(DashboardPage), typeof(DashboardPage));
		Routing.RegisterRoute(nameof(PairingPage), typeof(PairingPage));
	}
}
