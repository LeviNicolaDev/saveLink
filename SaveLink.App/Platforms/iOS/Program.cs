using ObjCRuntime;
using UIKit;

namespace SaveLink.App;

internal static class Program
{
	private static void Main(string[] argumentos)
	{
		UIApplication.Main(argumentos, null, typeof(AppDelegate));
	}
}
