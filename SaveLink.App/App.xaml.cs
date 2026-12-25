namespace SaveLink.App;

public partial class App : Application
{
	private readonly AppShell _appShell;

	public App(AppShell appShell)
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Unspecified;
		_appShell = appShell;
	}

	protected override Window CreateWindow(IActivationState? estadoAtivacao)
	{
		return new Window(_appShell);
	}
}