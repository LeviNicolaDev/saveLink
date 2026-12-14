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

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
