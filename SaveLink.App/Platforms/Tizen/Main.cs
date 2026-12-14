using System;
using Microsoft.Maui;
using Microsoft.Maui.Hosting;

namespace SaveLink.App;

internal sealed class Main : MauiApplication
{
	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	private static void Main(string[] argumentos)
	{
		var aplicativo = new Main();
		aplicativo.Run(argumentos);
	}
}
