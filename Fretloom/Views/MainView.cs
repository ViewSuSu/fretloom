using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views;

/// <summary>
/// Adaptive app shell: a dark editorial sidebar on PC, a compact top bar + bottom tabs
/// on tablet and phone, plus an in-app toast layer.
/// </summary>
public sealed class MainView : UserControl
{
    private sealed class NavRef
    {
        public required Button Button { get; init; }
        public required IconControl Icon { get; init; }
        public required TextBlock Text { get; init; }
        public required Func<string, bool> Match { get; init; }
        public bool Active { get; set; }
    }

    private readonly AppServices _services;
    private readonly Grid _root = new();
    private readonly ScrollViewer _scroll = new();
    private readonly Border _pageHost = new();
    private readonly ContentControl _content = new();
    private Border _sidebar = null!;
    private Border _topbar = null!;
    private Border _bottomNav = null!;
    private readonly Border _toast = new();
    private readonly TextBlock _toastText = new();
    private readonly IconControl _toastIcon = new("check", 15, Palette.Amber, false, 2.2);
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.3) };
    private readonly List<NavRef> _sideNavRefs = new();
    private readonly List<NavRef> _bottomNavRefs = new();
    private TextBlock _sideGoalText = null!;
    private TextBlock _sideGoalCaption = null!;
    private LineProgress _sideGoalBar = null!;
    private TextBlock _sideUserName = null!;
    private TextBlock _sideUserRole = null!;
    private TextBlock _sideAvatarText = null!;
    private TextBlock _topStreakText = null!;
    private TextBlock _topAvatarText = null!;
    private bool _isDesktop;
    private string _layoutKey = string.Empty;
    private string _route = "/";

    public MainView(AppServices services)
    {
        _services = services;
        Background = Palette.Brush(Palette.Paper);
        _pageHost.Child = _content;
        _scroll.Content = _pageHost;
        _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _scroll.Background = Palette.Brush(Palette.Paper);
        _scroll.Padding = new Thickness(0);
        _root.Background = Palette.Brush(Palette.Paper);
        Content = _root;

        _sidebar = BuildSidebar();
        _topbar = BuildTopbar();
        _bottomNav = BuildBottomNav();
        BuildToast();

        _services.NavigationRequested += OnNavigationRequested;
        _services.ToastRequested += ShowToast;
        _services.Store.Changed += OnStoreChanged;
        SizeChanged += OnSizeChanged;
        _toastTimer.Tick += (_, _) =>
        {
            _toast.IsVisible = false;
            _toastTimer.Stop();
        };
        UpdateSidebarData();
        UpdateTopbarData();
        ShowRoute(string.IsNullOrWhiteSpace(_services.CurrentRoute) ? "/" : _services.CurrentRoute);
    }

    private void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        var desktop = Bounds.Width >= 1120;
        var focus = _route.StartsWith("/practice/", StringComparison.Ordinal);
        var key = $"{desktop}:{focus}";
        if (key != _layoutKey) UpdateShellLayout();
    }

    private void OnNavigationRequested(string route) => ShowRoute(route);

    private void OnStoreChanged()
    {
        UpdateSidebarData();
        UpdateTopbarData();
    }

    private void ShowRoute(string route)
    {
        _route = route;
        _services.CurrentRoute = route;
        _content.Content = PageFactory.Create(route, _services);
        _scroll.ScrollToHome();
        var path = AppServices.ParseRoute(route).Path;
        UpdateNavActive(path);
        UpdateShellLayout();
    }

    private void UpdateShellLayout()
    {
        var desktop = Bounds.Width >= 1120 || Bounds.Width <= 0;
        var focus = _route.StartsWith("/practice/", StringComparison.Ordinal);
        _isDesktop = desktop;
        _layoutKey = $"{desktop}:{focus}";
        _root.Children.Clear();
        _root.ColumnDefinitions.Clear();
        _root.RowDefinitions.Clear();
        _sidebar.IsVisible = desktop;
        _topbar.IsVisible = !desktop && !focus;
        _bottomNav.IsVisible = !desktop && !focus;
        if (desktop)
        {
            _root.ColumnDefinitions.Add(new ColumnDefinition(250, GridUnitType.Pixel));
            _root.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            _root.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            Grid.SetColumn(_sidebar, 0);
            Grid.SetRow(_sidebar, 0);
            Grid.SetColumn(_scroll, 1);
            Grid.SetRow(_scroll, 0);
            _pageHost.Padding = new Thickness(34, 32, 44, 64);
            _root.Children.Add(_sidebar);
            _root.Children.Add(_scroll);
        }
        else
        {
            _root.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            _root.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetColumn(_topbar, 0);
            Grid.SetRow(_topbar, 0);
            Grid.SetColumn(_scroll, 0);
            Grid.SetRow(_scroll, 1);
            Grid.SetColumn(_bottomNav, 0);
            Grid.SetRow(_bottomNav, 2);
            _pageHost.Padding = focus ? new Thickness(14, 12, 14, 120) : new Thickness(16, 20, 16, 104);
            _root.Children.Add(_topbar);
            _root.Children.Add(_scroll);
            _root.Children.Add(_bottomNav);
        }
        Grid.SetRow(_toast, 0);
        Grid.SetRowSpan(_toast, Math.Max(1, _root.RowDefinitions.Count));
        Grid.SetColumn(_toast, 0);
        Grid.SetColumnSpan(_toast, Math.Max(1, _root.ColumnDefinitions.Count));
        _toast.Margin = new Thickness(0, 0, 0, desktop ? 26 : focus ? 112 : 86);
        _toast.ZIndex = 200;
        _root.Children.Add(_toast);
    }

    private Button CreateSideLink(string label, string icon, string route, Func<string, bool> match)
    {
        var iconControl = new IconControl(icon, 17, Palette.Cream, false, 1.8);
        var text = Ui.T(label, 12.5, Palette.Cream, FontWeight.SemiBold, wrap: false);
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 11 };
        stack.Children.Add(iconControl);
        stack.Children.Add(text);
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 9),
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = stack,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        button.Click += (_, _) => _services.Navigate(route);
        var navRef = new NavRef { Button = button, Icon = iconControl, Text = text, Match = match };
        _sideNavRefs.Add(navRef);
        button.PointerEntered += (_, _) =>
        {
            if (!navRef.Active) button.Background = Palette.Brush(Palette.CreamWash);
        };
        button.PointerExited += (_, _) => button.Background = Palette.Brush(navRef.Active ? Palette.CreamWashStrong : Palette.Transparent);
        return button;
    }

    private Border BuildSidebar()
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"), RowSpacing = 0 };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 11 };
        brand.Children.Add(new LogoMarkControl(42, "cream"));
        brand.Children.Add(Ui.VStack(1,
            Ui.T("Fretloom", 24, Palette.Cream, FontWeight.SemiBold, display: true, wrap: false),
            Ui.T("弦迹 · 指板进阶练习室", 9, Palette.OnDarkFaint, FontWeight.Bold, wrap: false, letterSpacing: 1.7)));
        var brandWrap = new Border { Padding = new Thickness(8, 2, 8, 20), Child = brand };
        Grid.SetRow(brandWrap, 0);
        grid.Children.Add(brandWrap);

        var nav = new StackPanel { Spacing = 3 };
        void AddGroup(string title, params Control[] links)
        {
            var label = new Border { Padding = new Thickness(12, 14, 12, 6), Child = Ui.T(title, 9.5, Palette.OnDarkFaint, FontWeight.Bold, wrap: false, letterSpacing: 1.7) };
            nav.Children.Add(label);
            foreach (var link in links) nav.Children.Add(link);
        }
        AddGroup("练习室",
            CreateSideLink("今日练习", "home", "/", path => path == "/"),
            CreateSideLink("指板地图", "guitar", "/atlas", path => path.StartsWith("/atlas", StringComparison.Ordinal)),
            CreateSideLink("CAGED 记忆", "map", "/caged", path => path.StartsWith("/caged", StringComparison.Ordinal)),
            CreateSideLink("乐句工坊", "music", "/licks", path => path.StartsWith("/licks", StringComparison.Ordinal)),
            CreateSideLink("练习曲库", "library", "/library", path => path.StartsWith("/library", StringComparison.Ordinal) || path.StartsWith("/practice", StringComparison.Ordinal)),
            CreateSideLink("进阶路径", "map", "/plan", path => path.StartsWith("/plan", StringComparison.Ordinal)));
        AddGroup("工具箱",
            CreateSideLink("节奏工坊", "metronome", "/rhythm", path => path.StartsWith("/rhythm", StringComparison.Ordinal)),
            CreateSideLink("耳力训练", "headphones", "/ear", path => path.StartsWith("/ear", StringComparison.Ordinal)),
            CreateSideLink("转调练习", "compass", "/transpose", path => path.StartsWith("/transpose", StringComparison.Ordinal)),
            CreateSideLink("和弦词典", "chords", "/chords", path => path.StartsWith("/chords", StringComparison.Ordinal)));
        AddGroup("我的",
            CreateSideLink("学习档案", "user", "/profile", path => path.StartsWith("/profile", StringComparison.Ordinal)));
        var navWrap = new Border { Padding = new Thickness(0, 0, 0, 8), Child = nav };
        Grid.SetRow(navWrap, 1);
        grid.Children.Add(navWrap);

        // Goal card.
        _sideGoalText = Ui.T("0 / 20 min", 13, Palette.Amber, FontWeight.Medium, display: true, wrap: false);
        _sideGoalBar = new LineProgress(0, Palette.Amber, "#2AF7F2E7", 5);
        _sideGoalCaption = Ui.T("不求练久，只求每天都摸到琴。", 9.5, Palette.OnDarkFaint, wrap: true, lineHeight: 1.5);
        var goalContent = Ui.VStack(8,
            Ui.HStack(8, Ui.T("今日练习", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false), Ui.Spacer(), _sideGoalText),
            _sideGoalBar,
            _sideGoalCaption);
        var goalCard = new Border
        {
            Background = Palette.Brush(Palette.CreamWash),
            BorderBrush = Palette.Brush(Palette.CreamWashStrong),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(13),
            Child = goalContent,
            Margin = new Thickness(3, 0, 3, 10),
        };
        var goalButton = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = goalCard,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        goalButton.Click += (_, _) => _services.Navigate("/plan");
        Grid.SetRow(goalButton, 2);
        grid.Children.Add(goalButton);

        // User row.
        _sideAvatarText = Ui.T("琴", 15, Palette.Forest, FontWeight.SemiBold, display: true, wrap: false);
        var avatar = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Palette.Brush(Palette.Amber), Child = _sideAvatarText, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        _sideUserName = Ui.T("琴友", 11.5, Palette.Cream, FontWeight.Bold, wrap: false);
        _sideUserRole = Ui.T("从今天开始记录", 9.5, Palette.OnDarkFaint, wrap: false);
        var userRow = Ui.HStack(10, avatar, Ui.VStack(1, _sideUserName, _sideUserRole));
        var userButton = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 11, 8, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = userRow,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        userButton.Click += (_, _) => _services.Navigate("/profile");
        var userBorder = new Border { BorderBrush = Palette.Brush(Palette.CreamWash), BorderThickness = new Thickness(0, 1, 0, 0), Child = userButton };
        Grid.SetRow(userBorder, 3);
        grid.Children.Add(userBorder);

        return new Border
        {
            Width = 250,
            Background = Palette.Brush(Palette.Forest),
            Padding = new Thickness(17, 24, 17, 14),
            Child = grid,
        };
    }

    private Border BuildTopbar()
    {
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
        brand.Children.Add(new LogoMarkControl(34, "forest"));
        brand.Children.Add(Ui.VStack(0,
            Ui.T("Fretloom", 21, Palette.Ink, FontWeight.SemiBold, display: true, wrap: false),
            Ui.T("弦迹", 8.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 1.8)));
        var brandButton = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Content = brand,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        brandButton.Click += (_, _) => _services.Navigate("/");
        _topStreakText = Ui.T("0 天", 10.5, Palette.InkSoft, FontWeight.Bold, wrap: false);
        var streak = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 5),
            Child = Ui.HStack(4, new IconControl("flame", 13, Palette.AmberDeep), _topStreakText),
        };
        _topAvatarText = Ui.T("琴", 14, Palette.Cream, FontWeight.SemiBold, display: true, wrap: false);
        var avatar = new Border { Width = 33, Height = 33, CornerRadius = new CornerRadius(17), Background = Palette.Brush(Palette.Forest), Child = _topAvatarText, Cursor = new Cursor(StandardCursorType.Hand) };
        avatar.PointerPressed += (_, _) => _services.Navigate("/profile");
        var right = Ui.HStack(8, streak, avatar);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(brandButton, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(brandButton);
        grid.Children.Add(right);
        return new Border
        {
            Background = Palette.Brush(Palette.Paper),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 11, 16, 10),
            Child = grid,
        };
    }

    private Button CreateBottomLink(string label, string icon, string route, Func<string, bool> match)
    {
        var iconControl = new IconControl(icon, 20, Palette.Muted, false, 1.8);
        var text = Ui.T(label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false);
        var stack = Ui.VStack(2, iconControl, text);
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 5),
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Content = stack,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        button.Click += (_, _) => _services.Navigate(route);
        _bottomNavRefs.Add(new NavRef { Button = button, Icon = iconControl, Text = text, Match = match });
        return button;
    }

    private Border BuildBottomNav()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*") };
        var items = new (string Label, string Icon, string Route, Func<string, bool> Match)[]
        {
            ("今日", "home", "/", path => path == "/"),
            ("指板", "guitar", "/atlas", path => path.StartsWith("/atlas", StringComparison.Ordinal) || path.StartsWith("/caged", StringComparison.Ordinal)),
            ("曲库", "library", "/library", path => path.StartsWith("/library", StringComparison.Ordinal) || path.StartsWith("/practice", StringComparison.Ordinal) || path.StartsWith("/licks", StringComparison.Ordinal)),
            ("工具", "chords", "/toolbox", path => path.StartsWith("/toolbox", StringComparison.Ordinal) || path.StartsWith("/rhythm", StringComparison.Ordinal) || path.StartsWith("/ear", StringComparison.Ordinal) || path.StartsWith("/chords", StringComparison.Ordinal) || path.StartsWith("/transpose", StringComparison.Ordinal)),
            ("我的", "user", "/profile", path => path.StartsWith("/profile", StringComparison.Ordinal)),
        };
        for (var index = 0; index < items.Length; index += 1)
        {
            var button = CreateBottomLink(items[index].Label, items[index].Icon, items[index].Route, items[index].Match);
            Grid.SetColumn(button, index);
            grid.Children.Add(button);
        }
        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(8, 6, 8, 8),
            Child = grid,
        };
    }

    private void BuildToast()
    {
        _toast.Background = Palette.Brush(Palette.Forest);
        _toast.CornerRadius = new CornerRadius(99);
        _toast.Padding = new Thickness(16, 10, 18, 10);
        _toast.HorizontalAlignment = HorizontalAlignment.Center;
        _toast.VerticalAlignment = VerticalAlignment.Bottom;
        _toast.IsVisible = false;
        _toast.Child = Ui.HStack(8, _toastIcon, _toastText);
        _toastText.FontSize = 12;
        _toastText.FontWeight = FontWeight.SemiBold;
        _toastText.Foreground = Palette.Brush(Palette.Cream);
        _toastText.TextWrapping = TextWrapping.NoWrap;
    }

    private void ShowToast(string message, string tone)
    {
        _toastText.Text = message;
        _toast.Background = Palette.Brush(tone == "error" ? "#5B2A21" : Palette.Forest);
        _toastIcon.IconName = tone == "error" ? "x" : tone == "info" ? "info" : "check";
        _toastIcon.Color = Palette.Amber;
        _toastIcon.InvalidateVisual();
        _toast.IsVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void UpdateSidebarData()
    {
        var state = _services.State;
        var today = DateHelpers.TotalSecondsOn(state.Sessions, DateHelpers.ToDateKey());
        var goal = state.Profile.DailyGoalMin * 60.0;
        _sideGoalText.Text = $"{DateHelpers.MinutesLabel(today)} / {state.Profile.DailyGoalMin} min";
        _sideGoalBar.Value = goal > 0 ? Math.Clamp(today / goal, 0, 1) : 0;
        _sideGoalBar.InvalidateVisual();
        _sideGoalCaption.Text = today >= goal ? "今日目标已达成，保持这份手感。" : "不求练久，只求每天都摸到琴。";
        _sideAvatarText.Text = InitialFor(state.Profile.Name);
        _sideUserName.Text = state.Profile.Name;
        var streak = DateHelpers.CalculateStreak(state.Sessions);
        _sideUserRole.Text = streak > 0 ? $"连续练习 {streak} 天" : "从今天开始记录";
    }

    private void UpdateTopbarData()
    {
        var state = _services.State;
        _topStreakText.Text = $"{DateHelpers.CalculateStreak(state.Sessions)} 天";
        _topAvatarText.Text = InitialFor(state.Profile.Name);
    }

    private static string InitialFor(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length == 0 ? "琴" : trimmed[..1].ToUpperInvariant();
    }

    private void UpdateNavActive(string path)
    {
        foreach (var nav in _sideNavRefs)
        {
            nav.Active = nav.Match(path);
            nav.Button.Background = Palette.Brush(nav.Active ? Palette.CreamWashStrong : Palette.Transparent);
            nav.Icon.Color = nav.Active ? Palette.Amber : Palette.Cream;
            nav.Icon.Opacity = nav.Active ? 1 : 0.5;
            nav.Icon.InvalidateVisual();
            nav.Text.Opacity = nav.Active ? 1 : 0.68;
        }
        foreach (var nav in _bottomNavRefs)
        {
            nav.Active = nav.Match(path);
            nav.Button.Background = Palette.Brush(nav.Active ? Palette.InkWash : Palette.Transparent);
            nav.Icon.Color = nav.Active ? Palette.AmberDeep : Palette.Muted;
            nav.Icon.InvalidateVisual();
            nav.Text.Foreground = Palette.Brush(nav.Active ? Palette.Ink : Palette.Muted);
        }
    }
}
