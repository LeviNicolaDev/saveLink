using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

[assembly: UsesPermission(Manifest.Permission.Camera)]

namespace SaveLink.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
	private const int NotificationPermissionRequestCode = 501;

	protected override void OnCreate(Bundle? savedInstanceState)
	{
		base.OnCreate(savedInstanceState);

		if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu &&
			CheckSelfPermission(Manifest.Permission.PostNotifications) != Permission.Granted)
		{
			RequestPermissions([Manifest.Permission.PostNotifications], NotificationPermissionRequestCode);
			return;
		}

		StartSynchronizationService();
	}

	public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
	{
		base.OnRequestPermissionsResult(requestCode, permissions, grantResults);

		if (requestCode == NotificationPermissionRequestCode)
		{
			StartSynchronizationService();
		}
	}

	private void StartSynchronizationService()
	{
		var intent = new Intent(this, typeof(SyncForegroundService));
		if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
		{
			StartForegroundService(intent);
		}
		else
		{
			StartService(intent);
		}
	}
}
