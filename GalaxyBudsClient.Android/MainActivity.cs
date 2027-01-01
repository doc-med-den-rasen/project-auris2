using System;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Widget;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Avalonia;
using Avalonia.Android;
using GalaxyBudsClient.Android.Impl;
using GalaxyBudsClient.Platform;
using ReactiveUI.Avalonia;
using AlertDialog = AndroidX.AppCompat.App.AlertDialog;

namespace GalaxyBudsClient.Android;

// Avalonia 12 moved app initialization from AvaloniaMainActivity<TApp> to a dedicated
// AvaloniaAndroidApplication<TApp> subclass; the activity is now non-generic.
#if DEBUG && !NotDebuggable
[Application(Debuggable = true)]
#else
[Application(Debuggable = false)]
#endif
public class AndroidApp : AvaloniaAndroidApplication<App>
{
    protected AndroidApp(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
    {
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        Program.Startup(false, new LogcatSink("GbClient"));
        PlatformImpl.InjectExternalBackend(new AndroidPlatformImplCreator(this));
#if AurisFoundation
        GalaxyBudsClient.Model.Auris.Live.LiveAmplifier.Backend = new LiveAmplifierBackend(this);
#endif

        return base.CustomizeAppBuilder(builder)
            .WithInterFont()
            .LogToTrace()
            .UseReactiveUI(_ => { });
    }
}

[Activity(
#if AurisFoundation
    Label = "AURIS Foundation",
#else
    Label = "Galaxy Buds Manager",
#endif
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@mipmap/ic_launcher",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
    private const int RequestBluetoothPermission = 1;
    private const int RequestMicrophonePermission = 2;

    private static MainActivity? _current;
    private static TaskCompletionSource<bool>? _microphoneResult;

    /// <summary>Asks for the microphone, and for notifications so that the off switch is visible.</summary>
    public static Task<bool> RequestMicrophoneAsync()
    {
        if (_current is not { } activity)
            return Task.FromResult(false);

        _microphoneResult?.TrySetResult(false);
        _microphoneResult = new TaskCompletionSource<bool>();
        string[] permissions = OperatingSystem.IsAndroidVersionAtLeast(33)
            ? [Manifest.Permission.RecordAudio, Manifest.Permission.PostNotifications]
            : [Manifest.Permission.RecordAudio];
        ActivityCompat.RequestPermissions(activity, permissions, RequestMicrophonePermission);
        return _microphoneResult.Task;
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _current = this;
#if AurisFoundation
        if (!LiveAmplifierService.InForeground)
            LiveAmplifierBackend.RestoreMediaVolume(this);
#endif
        
        if (Build.VERSION.SdkInt >= BuildVersionCodes.S) {
#pragma warning disable CA1416
            ActivityCompat.RequestPermissions(this, [Manifest.Permission.BluetoothConnect], RequestBluetoothPermission);
#pragma warning restore CA1416
        }
        else if (Build.VERSION.SdkInt >= BuildVersionCodes.M && ContextCompat.CheckSelfPermission(this, Manifest.Permission.AccessFineLocation) != Permission.Granted)
        {
            Toast.MakeText(this, "Location permission required to scan for Bluetooth devices nearby.", ToastLength.Long);
            ActivityCompat.RequestPermissions(this, [Manifest.Permission.AccessFineLocation], RequestBluetoothPermission);
        }
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        if (requestCode == RequestBluetoothPermission) 
        {
            // Check if the only required permission has been granted
            if (grantResults is not [Permission.Granted]) {    
                new AlertDialog.Builder(this)?
                    .SetTitle("Required permissions not granted")?
                    .SetMessage("Cannot start without the required Bluetooth permissions. Please visit the system settings to grant the missing permissions manually.")?
                    .SetNegativeButton("Close app", (_, _) => Finish())
                    .Show();
            }
        } 
        else if (requestCode == RequestMicrophonePermission)
        {
            _microphoneResult?.TrySetResult(grantResults.Length > 0 && grantResults[0] == Permission.Granted);
        }
        else 
        {
            base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        }
    }
}
