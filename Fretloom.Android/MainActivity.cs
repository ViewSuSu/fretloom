using Android.App;
using Android.Content.PM;
using Avalonia;
using Avalonia.Android;

namespace Fretloom.Android;

[Activity(
    Label = "Fretloom 弦迹",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@drawable/icon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
}
