namespace SaveLink.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Unspecified;
	}

	protected override Window CreateWindow(IActivationState? estadoAtivacao)
	{
		return new Window(new AppShell());
	}
}