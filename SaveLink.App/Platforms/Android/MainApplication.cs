using Android.App;
using Android.Runtime;

namespace SaveLink.App;

[Application]
public class MainApplication : MauiApplication
{
	public MainApplication(IntPtr identificadorNativo, JniHandleOwnership propriedadeIdentificador)
		: base(identificadorNativo, propriedadeIdentificador)
	{
	}

	public static IServiceProvider? ServiceProvider { get; private set; }

	protected override MauiApp CreateMauiApp()
	{
		var aplicativo = MauiProgram.CreateMauiApp();
		ServiceProvider = aplicativo.Services;
		BackgroundReconciliationScheduler.Schedule(this);
		return aplicativo;
	}
}
