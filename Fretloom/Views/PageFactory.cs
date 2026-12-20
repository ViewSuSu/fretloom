using Avalonia.Controls;
using Fretloom.Services;
using Fretloom.Views.Pages;

namespace Fretloom.Views;

public static class PageFactory
{
    public static Control Create(string route, AppServices services)
    {
        var parsed = AppServices.ParseRoute(route);
        if (parsed.Path == "/") return new DashboardPage(services);
        if (parsed.Path == "/atlas") return new AtlasPage(services);
        if (parsed.Path == "/caged") return new CagedPage(services);
        if (parsed.Path == "/licks") return new LicksPage(services);
        if (parsed.Path == "/transpose") return new TransposePage(services);
        if (parsed.Path == "/ear") return new EarPage(services);
        if (parsed.Path == "/rhythm") return new RhythmPage(services);
        if (parsed.Path == "/chords") return new ChordsPage(services);
        if (parsed.Path == "/toolbox") return new ToolboxPage(services);
        if (parsed.Path == "/library") return new LibraryPage(services);
        if (parsed.Path == "/plan") return new PlanPage(services);
        if (parsed.Path == "/profile") return new ProfilePage(services);
        if (parsed.Path.StartsWith("/practice/", StringComparison.Ordinal))
            return new PracticePage(services, parsed.Path["/practice/".Length..]);
        // Pages are wired in as they are implemented.
        return new Border
        {
            Padding = new Avalonia.Thickness(24),
            Child = Ui.VStack(12,
                Ui.Eyebrow("FRETLOOM"),
                Ui.Display("把指板，练成你的地图。", 44),
                Ui.T($"当前页面：{route}", 14, Palette.Muted)),
        };
    }
}
