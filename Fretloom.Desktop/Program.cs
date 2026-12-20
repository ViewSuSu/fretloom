using System;
using Avalonia;
using Avalonia.Media;
using Fretloom.Core.Audio;

namespace Fretloom.Desktop;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
#if WINDOWS_AUDIO
        AudioBackendRegistry.Register(new DesktopAudioBackend());
#else
        if (OperatingSystem.IsLinux())
            AudioBackendRegistry.Register(new Sdl2AudioBackend());
        else
            AudioBackendRegistry.Register(new ProcessAudioBackend());
#endif
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();

        if (OperatingSystem.IsLinux())
        {
            // On Linux the shared UI uses the embedded Noto SC fonts, so no system
            // CJK font is required. Avalonia's default X11 renderer order already is
            // Glx then Software, which lets the app draw without a GPU driver.
            builder = builder.With(new FontManagerOptions
            {
                DefaultFamilyName = "avares://Fretloom.Desktop/Assets/Fonts#Noto Sans SC",
                FontFallbacks =
                [
                    new FontFallback { FontFamily = new FontFamily("avares://Fretloom.Desktop/Assets/Fonts#Noto Sans SC") },
                    new FontFallback { FontFamily = new FontFamily("avares://Fretloom.Desktop/Assets/Fonts#Noto Serif SC") },
                ],
            });
        }

        return builder;
    }
}
