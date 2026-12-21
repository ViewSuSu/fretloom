using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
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
/// Three-tier adaptive studio shell:
/// - Expanded (&gt;= 1080dp): full recessed stone sidebar (desktop &amp; large landscape tablets)
/// - Medium (720–1079dp): compact 78dp navigation rail (Android tablets in portrait &amp; 8–10" landscape)
/// - Compact (&lt; 720dp): compact top bar and bottom tabs (phones &amp; narrow split-screen)
/// Integrates Avalonia InsetsManager for Android edge-to-edge safe areas.
/// </summary>
public sealed class MainView : UserControl
{
    private enum ShellMode
    {
        Compact,
        Rail,
        Sidebar,
    }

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
    private Border _rail = null!;
    private Border _topbar = null!;
    private Border _bottomNav = null!;
    private readonly Border _toast = new();
    private readonly TextBlock _toastText = new();
    private readonly IconControl _toastIcon = new("check", 14, Palette.Amber, false, 2.2);
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.2) };
    private readonly List<NavRef> _sideNavRefs = new();
    private readonly List<NavRef> _railNavRefs = new();
    private readonly List<NavRef> _bottomNavRefs = new();
    private TextBlock _sideGoalText = null!;
    private LineProgress _sideGoalBar = null!;
    private TextBlock _sideUserName = null!;
    private TextBlock _sideUserRole = null!;
    private TextBlock _sideAvatarText = null!;
    private TextBlock _railGoalText = null!;
    private LineProgress _railGoalBar = null!;
    private TextBlock _railAvatarText = null!;
    private Border _railAvatarBorder = null!;
    private TextBlock _topStreakText = null!;
    private TextBlock _topAvatarText = null!;
    private IInsetsManager? _insets;
    private Thickness _safeArea;
    private ShellMode _mode = ShellMode.Sidebar;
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
        _rail = BuildRail();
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

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var topLevel = TopLevel.GetTopLevel(this);
        _insets = topLevel?.InsetsManager;
        if (_insets is not null)
        {
            _insets.DisplayEdgeToEdgePreference = true;
            _insets.SystemBarColor = Color.Parse(Palette.SidebarBg);
            _insets.SafeAreaChanged += OnSafeAreaChanged;
            _safeArea = _insets.SafeAreaPadding;
            UpdateShellLayout();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_insets is not null)
        {
            _insets.SafeAreaChanged -= OnSafeAreaChanged;
            _insets = null;
        }
    }

    private void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e)
    {
        _safeArea = e.SafeAreaPadding;
        UpdateShellLayout();
    }

    private ShellMode ResolveMode(double width)
    {
        if (width <= 0) return ShellMode.Sidebar;
        if (width >= 1080) return ShellMode.Sidebar;
        if (width >= 720) return ShellMode.Rail;
        return ShellMode.Compact;
    }

    private void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        var width = Bounds.Width;
        var mode = ResolveMode(width);
        var wideDesktop = width >= 1280;
        var focus = _route.StartsWith("/practice/", StringComparison.Ordinal);
        var key = $"{mode}:{wideDesktop}:{focus}:{_safeArea}";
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
        var width = Bounds.Width;
        var mode = ResolveMode(width);
        var wideDesktop = width <= 0 || width >= 1280;
        var focus = _route.StartsWith("/practice/", StringComparison.Ordinal);
        _mode = mode;
        _layoutKey = $"{mode}:{wideDesktop}:{focus}:{_safeArea}";

        _root.Children.Clear();
        _root.ColumnDefinitions.Clear();
        _root.RowDefinitions.Clear();

        var showSidebar = mode == ShellMode.Sidebar;
        var showRail = mode == ShellMode.Rail && !focus;
        var showCompactBars = mode == ShellMode.Compact && !focus;

        _sidebar.IsVisible = showSidebar;
        _rail.IsVisible = showRail;
        _topbar.IsVisible = showCompactBars;
        _bottomNav.IsVisible = showCompactBars;

        var sa = _safeArea;

        if (showSidebar)
        {
            var sideW = 226 + sa.Left;
            _sidebar.Width = sideW;
            _sidebar.Padding = new Thickness(12 + sa.Left, 16 + sa.Top, 12, 12 + sa.Bottom);

            _root.ColumnDefinitions.Add(new ColumnDefinition(sideW, GridUnitType.Pixel));
            _root.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            _root.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            Grid.SetColumn(_sidebar, 0);
            Grid.SetRow(_sidebar, 0);
            Grid.SetColumn(_scroll, 1);
            Grid.SetRow(_scroll, 0);

            _pageHost.Padding = wideDesktop
                ? new Thickness(32, 24 + sa.Top, 36 + sa.Right, 48 + sa.Bottom)
                : new Thickness(22, 18 + sa.Top, 24 + sa.Right, 36 + sa.Bottom);

            _root.Children.Add(_sidebar);
            _root.Children.Add(_scroll);
        }
        else if (showRail)
        {
            var railW = 78 + sa.Left;
            _rail.Width = railW;
            _rail.Padding = new Thickness(8 + sa.Left, 12 + sa.Top, 8, 12 + sa.Bottom);

            _root.ColumnDefinitions.Add(new ColumnDefinition(railW, GridUnitType.Pixel));
            _root.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            _root.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            Grid.SetColumn(_rail, 0);
            Grid.SetRow(_rail, 0);
            Grid.SetColumn(_scroll, 1);
            Grid.SetRow(_scroll, 0);

            _pageHost.Padding = new Thickness(20, 18 + sa.Top, 22 + sa.Right, 36 + sa.Bottom);

            _root.Children.Add(_rail);
            _root.Children.Add(_scroll);
        }
        else if (mode == ShellMode.Rail && focus)
        {
            // Full-width immersive practice canvas on tablet
            _root.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            _root.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            Grid.SetColumn(_scroll, 0);
            Grid.SetRow(_scroll, 0);
            _pageHost.Padding = new Thickness(20 + sa.Left, 14 + sa.Top, 20 + sa.Right, 40 + sa.Bottom);
            _root.Children.Add(_scroll);
        }
        else
        {
            _topbar.Padding = new Thickness(14 + sa.Left, 9 + sa.Top, 14 + sa.Right, 9);
            _bottomNav.Padding = new Thickness(8 + sa.Left, 6, 8 + sa.Right, 8 + sa.Bottom);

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

            _pageHost.Padding = focus
                ? new Thickness(14 + sa.Left, 12 + sa.Top, 14 + sa.Right, 36 + sa.Bottom)
                : new Thickness(16 + sa.Left, 16, 16 + sa.Right, 32);

            _root.Children.Add(_topbar);
            _root.Children.Add(_scroll);
            _root.Children.Add(_bottomNav);
        }

        Grid.SetRow(_toast, 0);
        Grid.SetRowSpan(_toast, Math.Max(1, _root.RowDefinitions.Count));
        Grid.SetColumn(_toast, 0);
        Grid.SetColumnSpan(_toast, Math.Max(1, _root.ColumnDefinitions.Count));
        var toastBottom = showCompactBars ? 82 + sa.Bottom : 24 + sa.Bottom;
        _toast.Margin = new Thickness(16 + sa.Left, 0, 16 + sa.Right, toastBottom);
        _toast.ZIndex = 200;
        _root.Children.Add(_toast);
    }

    private Button CreateSideLink(string label, string icon, string route, Func<string, bool> match)
    {
        var iconControl = new IconControl(icon, 15.5, Palette.Muted, false, 1.8);
        var text = Ui.T(label, 12.5, Palette.InkSoft, FontWeight.Medium, wrap: false);
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(iconControl);
        stack.Children.Add(text);
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderBrush = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 5.5),
            MinHeight = 31,
            CornerRadius = new CornerRadius(7),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = stack,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        button.Click += (_, _) => _services.Navigate(route);
        var navRef = new NavRef { Button = button, Icon = iconControl, Text = text, Match = match };
        _sideNavRefs.Add(navRef);
        button.PointerEntered += (_, _) =>
        {
            if (!navRef.Active) button.Background = Palette.Brush("#0D1A1917");
        };
        button.PointerExited += (_, _) =>
        {
            button.Background = Palette.Brush(navRef.Active ? Palette.Surface : Palette.Transparent);
            button.BorderBrush = Palette.Brush(navRef.Active ? Palette.Line : Palette.Transparent);
        };
        return button;
    }

    private Border BuildSidebar()
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"), RowSpacing = 0 };

        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new LogoMarkControl(30, "forest"));
        brand.Children.Add(Ui.VStack(0,
            Ui.T("Fretloom", 15.5, Palette.Ink, FontWeight.Bold, wrap: false),
            Ui.T("弦迹", 10, Palette.Muted, FontWeight.Medium, wrap: false)));
        var brandWrap = new Border
        {
            Padding = new Thickness(8, 2, 8, 12),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Margin = new Thickness(0, 0, 0, 4),
            Child = brand,
        };
        Grid.SetRow(brandWrap, 0);
        grid.Children.Add(brandWrap);

        var nav = new StackPanel { Spacing = 2 };
        void AddGroup(string title, bool first, params Control[] links)
        {
            var label = new Border
            {
                Padding = new Thickness(10, first ? 4 : 10, 10, 3),
                Child = Ui.T(title, 10.5, Palette.MutedLight, FontWeight.SemiBold, wrap: false),
            };
            nav.Children.Add(label);
            foreach (var link in links) nav.Children.Add(link);
        }
        AddGroup("练习", true,
            CreateSideLink("今日练习", "home", "/", path => path == "/"),
            CreateSideLink("指板地图", "guitar", "/atlas", path => path.StartsWith("/atlas", StringComparison.Ordinal)),
            CreateSideLink("CAGED 系统", "map", "/caged", path => path.StartsWith("/caged", StringComparison.Ordinal)),
            CreateSideLink("乐句库", "music", "/licks", path => path.StartsWith("/licks", StringComparison.Ordinal)),
            CreateSideLink("练习曲库", "library", "/library", path => path.StartsWith("/library", StringComparison.Ordinal) || path.StartsWith("/practice", StringComparison.Ordinal)),
            CreateSideLink("进阶路径", "list", "/plan", path => path.StartsWith("/plan", StringComparison.Ordinal)));
        AddGroup("工具", false,
            CreateSideLink("节拍器", "metronome", "/rhythm", path => path.StartsWith("/rhythm", StringComparison.Ordinal)),
            CreateSideLink("耳力训练", "headphones", "/ear", path => path.StartsWith("/ear", StringComparison.Ordinal)),
            CreateSideLink("转调练习", "compass", "/transpose", path => path.StartsWith("/transpose", StringComparison.Ordinal)),
            CreateSideLink("和弦词典", "chords", "/chords", path => path.StartsWith("/chords", StringComparison.Ordinal)));
        AddGroup("档案", false,
            CreateSideLink("学习档案", "user", "/profile", path => path.StartsWith("/profile", StringComparison.Ordinal)));

        var navWrap = new Border { Padding = new Thickness(0, 0, 0, 8), Child = nav };
        var navScroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = navWrap,
        };
        Grid.SetRow(navScroll, 1);
        grid.Children.Add(navScroll);

        // Compact daily goal meter (no motivational filler)
        _sideGoalText = Ui.Mono("0 / 20m", 11, Palette.Ink, FontWeight.SemiBold);
        _sideGoalBar = new LineProgress(0, Palette.Amber, Palette.Line, 4);
        var goalTop = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        goalTop.Children.Add(Ui.T("今日进度", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false));
        Grid.SetColumn(_sideGoalText, 1);
        goalTop.Children.Add(_sideGoalText);
        var goalCard = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 9),
            Child = Ui.VStack(7, goalTop, _sideGoalBar),
            Margin = new Thickness(0, 0, 0, 8),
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

        // Clean user row
        _sideAvatarText = Ui.T("琴", 12.5, Palette.Cream, FontWeight.SemiBold, wrap: false, alignment: TextAlignment.Center);
        _sideAvatarText.HorizontalAlignment = HorizontalAlignment.Center;
        _sideAvatarText.VerticalAlignment = VerticalAlignment.Center;
        var avatar = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(6),
            Background = Palette.Brush(Palette.Forest),
            Child = _sideAvatarText,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _sideUserName = Ui.T("琴友", 12, Palette.Ink, FontWeight.SemiBold, wrap: false);
        _sideUserRole = Ui.T("本地记录", 10, Palette.Muted, wrap: false);
        var userRow = Ui.HStack(9, avatar, Ui.VStack(0, _sideUserName, _sideUserRole));
        var userButton = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 7),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = userRow,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        userButton.Click += (_, _) => _services.Navigate("/profile");
        userButton.PointerEntered += (_, _) => userButton.Background = Palette.Brush("#0D1A1917");
        userButton.PointerExited += (_, _) => userButton.Background = Palette.Brush(Palette.Transparent);
        var userBorder = new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 6, 0, 0),
            Child = userButton,
        };
        Grid.SetRow(userBorder, 3);
        grid.Children.Add(userBorder);

        return new Border
        {
            Width = 226,
            Background = Palette.Brush(Palette.SidebarBg),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(12, 16, 12, 12),
            Child = grid,
        };
    }

    private Button CreateRailLink(string label, string icon, string route, Func<string, bool> match)
    {
        var iconControl = new IconControl(icon, 17, Palette.Muted, false, 1.8);
        var text = Ui.T(label, 10, Palette.InkSoft, FontWeight.Medium, wrap: false, alignment: TextAlignment.Center);
        var stack = Ui.VStack(3, iconControl, text);
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderBrush = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2, 7),
            MinHeight = 46,
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = stack,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        button.Click += (_, _) => _services.Navigate(route);
        var navRef = new NavRef { Button = button, Icon = iconControl, Text = text, Match = match };
        _railNavRefs.Add(navRef);
        button.PointerEntered += (_, _) =>
        {
            if (!navRef.Active) button.Background = Palette.Brush("#0D1A1917");
        };
        button.PointerExited += (_, _) =>
        {
            button.Background = Palette.Brush(navRef.Active ? Palette.Surface : Palette.Transparent);
            button.BorderBrush = Palette.Brush(navRef.Active ? Palette.Line : Palette.Transparent);
        };
        return button;
    }

    private Border BuildRail()
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing = 0 };

        var logoBtn = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            Content = new LogoMarkControl(30, "forest"),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        logoBtn.Click += (_, _) => _services.Navigate("/");
        var brandWrap = new Border
        {
            Padding = new Thickness(0, 2, 0, 12),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Margin = new Thickness(0, 0, 0, 8),
            Child = logoBtn,
        };
        Grid.SetRow(brandWrap, 0);
        grid.Children.Add(brandWrap);

        var nav = new StackPanel { Spacing = 4 };
        nav.Children.Add(CreateRailLink("今日", "home", "/", path => path == "/"));
        nav.Children.Add(CreateRailLink("指板", "guitar", "/atlas", path => path.StartsWith("/atlas", StringComparison.Ordinal)));
        nav.Children.Add(CreateRailLink("CAGED", "map", "/caged", path => path.StartsWith("/caged", StringComparison.Ordinal)));
        nav.Children.Add(CreateRailLink("乐句", "music", "/licks", path => path.StartsWith("/licks", StringComparison.Ordinal)));
        nav.Children.Add(CreateRailLink("曲库", "library", "/library", path => path.StartsWith("/library", StringComparison.Ordinal) || path.StartsWith("/practice", StringComparison.Ordinal)));
        nav.Children.Add(CreateRailLink("路径", "list", "/plan", path => path.StartsWith("/plan", StringComparison.Ordinal)));
        nav.Children.Add(CreateRailLink("工具", "chords", "/toolbox", path => path.StartsWith("/toolbox", StringComparison.Ordinal) || path.StartsWith("/rhythm", StringComparison.Ordinal) || path.StartsWith("/ear", StringComparison.Ordinal) || path.StartsWith("/chords", StringComparison.Ordinal) || path.StartsWith("/transpose", StringComparison.Ordinal)));

        var navScroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Padding = new Thickness(0, 0, 0, 6), Child = nav },
        };
        Grid.SetRow(navScroll, 1);
        grid.Children.Add(navScroll);

        // Compact daily goal meter + profile avatar at rail foot
        _railGoalText = Ui.Mono("0m", 10, Palette.InkSoft, FontWeight.SemiBold);
        _railGoalText.HorizontalAlignment = HorizontalAlignment.Center;
        _railGoalBar = new LineProgress(0, Palette.Amber, Palette.Line, 3.5);
        var goalCard = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 6),
            Child = Ui.VStack(5, _railGoalText, _railGoalBar),
        };
        var goalBtn = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = goalCard,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        goalBtn.Click += (_, _) => _services.Navigate("/plan");

        _railAvatarText = Ui.T("琴", 12.5, Palette.Cream, FontWeight.SemiBold, wrap: false, alignment: TextAlignment.Center);
        _railAvatarText.HorizontalAlignment = HorizontalAlignment.Center;
        _railAvatarText.VerticalAlignment = VerticalAlignment.Center;
        _railAvatarBorder = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(7),
            Background = Palette.Brush(Palette.Forest),
            BorderBrush = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = _railAvatarText,
        };
        var profileBtn = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0, 4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Content = _railAvatarBorder,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        profileBtn.Click += (_, _) => _services.Navigate("/profile");

        var foot = new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 8, 0, 0),
            Child = Ui.VStack(6, goalBtn, profileBtn),
        };
        Grid.SetRow(foot, 2);
        grid.Children.Add(foot);

        return new Border
        {
            Width = 78,
            Background = Palette.Brush(Palette.SidebarBg),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(8, 12, 8, 12),
            Child = grid,
        };
    }

    private Border BuildTopbar()
    {
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new LogoMarkControl(28, "forest"));
        brand.Children.Add(Ui.T("Fretloom", 15.5, Palette.Ink, FontWeight.Bold, wrap: false));
        var brandButton = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Content = brand,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        brandButton.Click += (_, _) => _services.Navigate("/");
        _topStreakText = Ui.Mono("0 天", 11, Palette.InkSoft, FontWeight.SemiBold);
        var streak = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 4),
            Child = Ui.HStack(4, new IconControl("flame", 12, Palette.Amber), _topStreakText),
        };
        _topAvatarText = Ui.T("琴", 12, Palette.Cream, FontWeight.SemiBold, wrap: false, alignment: TextAlignment.Center);
        _topAvatarText.HorizontalAlignment = HorizontalAlignment.Center;
        _topAvatarText.VerticalAlignment = VerticalAlignment.Center;
        var avatar = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(6),
            Background = Palette.Brush(Palette.Forest),
            Child = _topAvatarText,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        avatar.PointerPressed += (_, _) => _services.Navigate("/profile");
        var right = Ui.HStack(8, streak, avatar);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(brandButton, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(brandButton);
        grid.Children.Add(right);
        return new Border
        {
            Background = Palette.Brush(Palette.SidebarBg),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 9, 14, 9),
            Child = grid,
        };
    }

    private Button CreateBottomLink(string label, string icon, string route, Func<string, bool> match)
    {
        var iconControl = new IconControl(icon, 19, Palette.Muted, false, 1.8);
        var text = Ui.T(label, 10, Palette.Muted, FontWeight.SemiBold, wrap: false);
        var stack = Ui.VStack(2, iconControl, text);
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 5),
            CornerRadius = new CornerRadius(7),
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
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*"),
            MaxWidth = 520,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var items = new (string Label, string Icon, string Route, Func<string, bool> Match)[]
        {
            ("今日", "home", "/", path => path == "/"),
            ("指板", "guitar", "/atlas", path => path.StartsWith("/atlas", StringComparison.Ordinal) || path.StartsWith("/caged", StringComparison.Ordinal)),
            ("曲库", "library", "/library", path => path.StartsWith("/library", StringComparison.Ordinal) || path.StartsWith("/practice", StringComparison.Ordinal) || path.StartsWith("/licks", StringComparison.Ordinal)),
            ("工具", "chords", "/toolbox", path => path.StartsWith("/toolbox", StringComparison.Ordinal) || path.StartsWith("/rhythm", StringComparison.Ordinal) || path.StartsWith("/ear", StringComparison.Ordinal) || path.StartsWith("/chords", StringComparison.Ordinal) || path.StartsWith("/transpose", StringComparison.Ordinal)),
            ("档案", "user", "/profile", path => path.StartsWith("/profile", StringComparison.Ordinal)),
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
        _toast.BorderBrush = Palette.Brush("#33FFFFFF");
        _toast.BorderThickness = new Thickness(1);
        _toast.CornerRadius = new CornerRadius(8);
        _toast.Padding = new Thickness(14, 9, 16, 9);
        _toast.HorizontalAlignment = HorizontalAlignment.Center;
        _toast.VerticalAlignment = VerticalAlignment.Bottom;
        _toast.BoxShadow = BoxShadows.Parse("0 6 20 0 #261A1917");
        _toast.IsVisible = false;
        _toast.Child = Ui.HStack(8, _toastIcon, _toastText);
        _toastText.FontSize = 12;
        _toastText.FontWeight = FontWeight.Medium;
        _toastText.Foreground = Palette.Brush(Palette.Cream);
        _toastText.TextWrapping = TextWrapping.NoWrap;
    }

    private void ShowToast(string message, string tone)
    {
        _toastText.Text = message;
        _toast.Background = Palette.Brush(tone == "error" ? Palette.Danger : Palette.Forest);
        _toastIcon.IconName = tone == "error" ? "x" : tone == "info" ? "info" : "check";
        _toastIcon.Color = tone == "error" ? Palette.White : Palette.Amber;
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
        _sideGoalText.Text = $"{DateHelpers.MinutesLabel(today)} / {state.Profile.DailyGoalMin}m";
        _sideGoalBar.Value = goal > 0 ? Math.Clamp(today / goal, 0, 1) : 0;
        _sideGoalBar.FillColor = today >= goal ? Palette.Success : Palette.Amber;
        _sideGoalBar.InvalidateVisual();
        _sideAvatarText.Text = InitialFor(state.Profile.Name);
        _sideUserName.Text = state.Profile.Name;
        var streak = DateHelpers.CalculateStreak(state.Sessions);
        _sideUserRole.Text = streak > 0 ? $"连续 {streak} 天" : "本机存档";

        var railMin = (int)Math.Round(today / 60.0);
        _railGoalText.Text = $"{railMin}/{state.Profile.DailyGoalMin}m";
        _railGoalBar.Value = goal > 0 ? Math.Clamp(today / goal, 0, 1) : 0;
        _railGoalBar.FillColor = today >= goal ? Palette.Success : Palette.Amber;
        _railGoalBar.InvalidateVisual();
        _railAvatarText.Text = InitialFor(state.Profile.Name);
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
            nav.Button.Background = Palette.Brush(nav.Active ? Palette.Surface : Palette.Transparent);
            nav.Button.BorderBrush = Palette.Brush(nav.Active ? Palette.Line : Palette.Transparent);
            nav.Icon.Color = nav.Active ? Palette.Amber : Palette.Muted;
            nav.Icon.Opacity = 1;
            nav.Icon.InvalidateVisual();
            nav.Text.Foreground = Palette.Brush(nav.Active ? Palette.Ink : Palette.InkSoft);
            nav.Text.FontWeight = nav.Active ? FontWeight.SemiBold : FontWeight.Medium;
            nav.Text.Opacity = 1;
        }
        foreach (var nav in _railNavRefs)
        {
            nav.Active = nav.Match(path);
            nav.Button.Background = Palette.Brush(nav.Active ? Palette.Surface : Palette.Transparent);
            nav.Button.BorderBrush = Palette.Brush(nav.Active ? Palette.Line : Palette.Transparent);
            nav.Icon.Color = nav.Active ? Palette.Amber : Palette.Muted;
            nav.Icon.InvalidateVisual();
            nav.Text.Foreground = Palette.Brush(nav.Active ? Palette.Ink : Palette.InkSoft);
            nav.Text.FontWeight = nav.Active ? FontWeight.SemiBold : FontWeight.Medium;
        }
        var onProfile = path.StartsWith("/profile", StringComparison.Ordinal);
        _railAvatarBorder.BorderBrush = Palette.Brush(onProfile ? Palette.Amber : Palette.Transparent);
        foreach (var nav in _bottomNavRefs)
        {
            nav.Active = nav.Match(path);
            nav.Button.Background = Palette.Brush(nav.Active ? Palette.PaperDeep : Palette.Transparent);
            nav.Icon.Color = nav.Active ? Palette.Amber : Palette.Muted;
            nav.Icon.InvalidateVisual();
            nav.Text.Foreground = Palette.Brush(nav.Active ? Palette.Ink : Palette.Muted);
        }
    }
}
