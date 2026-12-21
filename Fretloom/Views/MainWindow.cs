using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Fretloom.Services;

namespace Fretloom.Views;

public sealed class MainWindow : Window
{
    public MainWindow(AppServices services)
    {
        Title = "Fretloom 弦迹";
        Width = 1440;
        Height = 920;
        MinWidth = 380;
        MinHeight = 680;
        Background = Palette.Brush(Palette.Paper);
        try
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Fretloom/Assets/AppIcon.png")));
        }
        catch
        {
            // The window icon is a nicety; never block startup if the asset is missing.
        }
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new MainView(services);
    }
}
