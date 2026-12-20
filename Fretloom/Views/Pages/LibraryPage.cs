using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 练习曲库 · Library。
/// 顶部是两行大标题与导览条，中间是分类 / 难度 / 关键词筛选和练习卡片网格，底部是进阶路径入口。
/// 页面骨架只在构造时构建一次：筛选、搜索与进度变化只重建结果计数和网格容器（_gridHost），
/// 搜索框不在重建范围内，因此输入时不会失焦。根内容不包含 ScrollViewer（MainView 已提供滚动与留白）。
/// </summary>
public sealed class LibraryPage : UserControl
{
    // ------------------------------------------------------------------
    //  Tone tokens (shared with the prototype's exercise covers)
    // ------------------------------------------------------------------

    private sealed record Tone(string Bg, string Ink, string Muted, string Line, string Accent);

    private sealed record CategoryPill(ExerciseCategory? Value, Button Button, TextBlock Label, TextBlock Count);

    private static readonly Tone AmberTone = new("#E9C694", "#21372B", "#A321372B", "#3321372B", "#A85521");
    private static readonly Tone SageTone = new("#C9D8C2", "#21372B", "#A321372B", "#2E21372B", "#59775E");
    private static readonly Tone ClayTone = new("#E3B6A2", "#3E261E", "#A33E261E", "#2E3E261E", "#93462F");
    private static readonly Tone InkTone = new("#1E3B30", "#F7F2E7", "#9EF7F2E7", "#33F7F2E7", "#E8914A");
    private static readonly Tone ForestTone = new("#2C5745", "#F7F2E7", "#A3F7F2E7", "#33F7F2E7", "#E8914A");
    private static readonly Tone GoldTone = new("#E8CC96", "#28392D", "#A328392D", "#2E28392D", "#A66A25");

    private static readonly string[] LevelFilters = ["全部难度", "入门", "进阶", "挑战"];

    private static readonly IReadOnlyDictionary<string, int> OrderIndex = Enumerable
        .Range(0, ExerciseLibrary.All.Count)
        .ToDictionary(index => ExerciseLibrary.All[index].Id, index => index, StringComparer.Ordinal);

    // Breakpoints are compared against the page width (the page already sits inside MainView's padding).
    private const double HeaderBreakpoint = 820;
    private const double GuideBreakpoint = 800;
    private const double ToolbarBreakpoint = 880;
    private const double CtaBreakpoint = 776;

    // ------------------------------------------------------------------
    //  Fields
    // ------------------------------------------------------------------

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 0 };

    // Build-once hosts: filtering only replaces their Content.
    private readonly ContentControl _gridHost = new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
    };
    private readonly ContentControl _countHost = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalContentAlignment = HorizontalAlignment.Left,
    };
    private readonly ContentControl _resetHost = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly List<CategoryPill> _pills = [];

    // Local filter state (null = 全部).
    private ExerciseCategory? _category;
    private int? _level;
    private string _search = string.Empty;

    // Controls that survive a refresh.
    private TextBox? _searchBox;
    private Button? _searchClearButton;
    private ComboBox? _levelBox;
    private FlowPanel? _toolbarRight;
    private TextBlock? _practicedText;
    private TextBlock? _tipText;

    // Responsive references.
    private TextBlock? _titleLine1;
    private TextBlock? _titleLine2;
    private StackPanel? _headerActions;
    private Border? _guideMeta;
    private Border? _ctaButtonHost;

    private bool _listening;

    // ------------------------------------------------------------------
    //  Construction
    // ------------------------------------------------------------------

    public LibraryPage(AppServices services)
    {
        _services = services;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        Content = _root;
        Build();
        RefreshResults();
    }

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(BuildHeader());
        _root.Children.Add(Gap(22));
        _root.Children.Add(BuildGuide());
        _root.Children.Add(Gap(16));
        _root.Children.Add(BuildToolbar());
        _root.Children.Add(Gap(8));
        _root.Children.Add(BuildResultLine());
        _root.Children.Add(Gap(12));
        _root.Children.Add(_gridHost);
        _root.Children.Add(Gap(26));
        _root.Children.Add(BuildCta());
    }

    private static Border Gap(double height) => new() { Height = height };

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_listening) return;
        _services.Store.Changed += OnStoreChanged;
        _listening = true;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_listening)
        {
            _services.Store.Changed -= OnStoreChanged;
            _listening = false;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void OnStoreChanged()
    {
        // Progress may be recorded from the practice page before we navigate back; refresh in place if
        // the store changes while this page is still alive.
        if (Dispatcher.UIThread.CheckAccess()) RefreshResults();
        else Dispatcher.UIThread.Post(RefreshResults);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ApplyResponsive(e.NewSize.Width);
    }

    private void ApplyResponsive(double width)
    {
        if (width <= 0) width = 1120;

        var titleSize = width < 380 ? 28 : width < 520 ? 32 : width < 860 ? 38 : 46;
        if (_titleLine1 is not null && Math.Abs(_titleLine1.FontSize - titleSize) > 0.01)
        {
            _titleLine1.FontSize = titleSize;
            _titleLine1.LineHeight = titleSize * 1.1;
            if (_titleLine2 is not null)
            {
                _titleLine2.FontSize = titleSize;
                _titleLine2.LineHeight = titleSize * 1.16;
            }
        }

        if (_headerActions is not null)
            _headerActions.HorizontalAlignment = width < HeaderBreakpoint ? HorizontalAlignment.Left : HorizontalAlignment.Right;

        if (_guideMeta is not null)
        {
            var stacked = width < GuideBreakpoint;
            _guideMeta.BorderThickness = stacked ? new Thickness(0, 1, 0, 0) : new Thickness(1, 0, 0, 0);
            _guideMeta.Padding = stacked ? new Thickness(0, 10, 0, 0) : new Thickness(18, 0, 0, 0);
        }

        if (_toolbarRight is not null)
        {
            // When it sits on the right of the pill row, pin its width to the SplitLayout's side column:
            // an auto-sized FlowPanel can wrap its last child because of floating point rounding when
            // arranged at exactly its measured width.
            var stacked = width < ToolbarBreakpoint;
            _toolbarRight.HorizontalAlignment = stacked ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            _toolbarRight.Width = stacked ? double.NaN : 350;
        }

        if (_ctaButtonHost is not null)
            _ctaButtonHost.HorizontalAlignment = width < CtaBreakpoint ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }

    // ------------------------------------------------------------------
    //  Header
    // ------------------------------------------------------------------

    private Control BuildHeader()
    {
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        copy.Children.Add(Ui.Eyebrow("练习曲库 · LIBRARY"));
        copy.Children.Add(Gap(10));

        _titleLine1 = Ui.Display("从一条音阶，", 46, Palette.Ink, lineHeight: 50);
        _titleLine2 = Ui.Display("到一首完整的指弹小品。", 46, Palette.AmberDeep, italic: true, lineHeight: 53);
        copy.Children.Add(_titleLine1);
        copy.Children.Add(_titleLine2);
        copy.Children.Add(Gap(12));

        copy.Children.Add(Ui.T(
            "9 首原创练习，覆盖音阶、指板定位、指弹表达与技法。每一首都带示范音色、六线谱、节拍器、变速与循环——先听懂，再弹会。",
            12.5,
            Palette.Muted,
            lineHeight: 1.78,
            maxWidth: 640));

        _practicedText = Ui.T("已练 0 / 9", 10, "#38533E", FontWeight.Bold, wrap: false);
        var practicedBadge = new Border
        {
            Background = Palette.Brush(Palette.Sage),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(10, 6),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(5, new IconControl("check", 11, "#38533E", false, 2.6), _practicedText),
        };
        AutomationProperties.SetAutomationId(practicedBadge, "library-practiced");
        AutomationProperties.SetName(practicedBadge, "已练练习数量");
        // Same 40px row height as the button so the badge centres on the button's line.
        var badgeSlot = new Border { Height = 40, Child = practicedBadge };

        var planButton = Ui.Btn(
            "按进阶路径练",
            "secondary",
            "arrow-right",
            () => _services.Navigate("/plan"),
            automationId: "library-header-plan");

        // A horizontal StackPanel (not FlowPanel) keeps the badge and button on one line: both are
        // short enough to fit even at the minimum window width, and FlowPanel would wrap its last
        // child when arranged at exactly its measured width (fractional text widths).
        _headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        _headerActions.Children.Add(badgeSlot);
        _headerActions.Children.Add(planButton);

        return new SplitLayout
        {
            SideWidth = 268,
            Gap = 24,
            Breakpoint = HeaderBreakpoint,
            Children = { copy, _headerActions },
        };
    }

    // ------------------------------------------------------------------
    //  Guide strip
    // ------------------------------------------------------------------

    private Control BuildGuide()
    {
        var iconBox = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(12),
            Background = Palette.Brush(Palette.AmberSoft),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new IconControl("sparkles", 18, Palette.AmberDeep),
        };

        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
        copy.Children.Add(Ui.T("怎么选", 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 1.2));
        copy.Children.Add(Ui.T(
            "想热身，从《晨光》开始；想练指板记忆，选《松风》或《双声》；想把手上的活变好听，直接进《指纹》与《微光》。",
            11.5,
            Palette.InkSoft,
            lineHeight: 1.65));

        var copyRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        Grid.SetColumn(iconBox, 0);
        Grid.SetColumn(copy, 1);
        copyRow.Children.Add(iconBox);
        copyRow.Children.Add(copy);

        var metaFlow = new FlowPanel { HorizontalSpacing = 18, VerticalSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
        metaFlow.Children.Add(GuideStat(ExerciseLibrary.All.Count, "首练习"));
        metaFlow.Children.Add(GuideStat(ExerciseLibrary.CategoryLabels.Count, "大方向"));
        metaFlow.Children.Add(GuideStat(MusicTheory.Tunings.Count, "种调弦"));

        _guideMeta = new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Padding = new Thickness(18, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = metaFlow,
        };

        var layout = new SplitLayout
        {
            SideWidth = 196,
            Gap = 16,
            Breakpoint = GuideBreakpoint,
            Children = { copyRow, _guideMeta },
        };

        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(15, 12, 17, 12),
            Child = layout,
        };
    }

    private static Control GuideStat(int value, string label) => Ui.HStack(
        4,
        Ui.Display(value.ToString(), 20, Palette.Ink, lineHeight: 22),
        Ui.T(label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false));

    // ------------------------------------------------------------------
    //  Toolbar: category pills, search box, level combo
    // ------------------------------------------------------------------

    private Control BuildToolbar()
    {
        var pills = BuildCategoryFlow();

        _toolbarRight = new FlowPanel
        {
            HorizontalSpacing = 8,
            VerticalSpacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _toolbarRight.Children.Add(BuildSearchBox());

        var levelWrap = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        levelWrap.Children.Add(new IconControl("sliders", 14, Palette.Muted));
        levelWrap.Children.Add(BuildLevelCombo());
        _toolbarRight.Children.Add(levelWrap);

        return new SplitLayout
        {
            SideWidth = 350,
            Gap = 12,
            Breakpoint = ToolbarBreakpoint,
            Children = { pills, _toolbarRight },
        };
    }

    private FlowPanel BuildCategoryFlow()
    {
        _pills.Clear();
        var flow = new FlowPanel { HorizontalSpacing = 3, VerticalSpacing = 6 };
        AddCategoryPill(flow, null, "全部", ExerciseLibrary.All.Count, "library-filter-all");
        foreach (var (category, label) in ExerciseLibrary.CategoryLabels)
        {
            var count = ExerciseLibrary.All.Count(exercise => exercise.Category == category);
            AddCategoryPill(flow, category, label, count, $"library-filter-{category.ToString().ToLowerInvariant()}");
        }
        return flow;
    }

    private void AddCategoryPill(FlowPanel flow, ExerciseCategory? value, string label, int count, string automationId)
    {
        var labelBlock = Ui.T(label, 11.5, Palette.Muted, FontWeight.Bold, wrap: false);
        var countBlock = Ui.T(count.ToString(), 9, Palette.MutedLight, FontWeight.Bold, wrap: false);
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(labelBlock);
        content.Children.Add(countBlock);

        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderBrush = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(12, 7, 12, 7),
            MinHeight = 36,
            Content = content,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(button, automationId);
        AutomationProperties.SetName(button, $"{label}，{count} 首");
        AutomationProperties.SetHelpText(button, "按方向筛选练习");

        var pill = new CategoryPill(value, button, labelBlock, countBlock);
        _pills.Add(pill);
        ApplyPillAppearance(pill);

        button.Click += (_, _) => SelectCategory(value);
        button.PointerEntered += (_, _) =>
        {
            if (_category != value) button.Background = Palette.Brush(Palette.InkWash);
        };
        button.PointerExited += (_, _) => ApplyPillAppearance(pill);
        flow.Children.Add(button);
    }

    private void ApplyPillAppearance(CategoryPill pill)
    {
        var active = _category == pill.Value;
        pill.Button.Background = Palette.Brush(active ? Palette.Forest : Palette.Transparent);
        pill.Label.Foreground = Palette.Brush(active ? Palette.Cream : Palette.Muted);
        pill.Count.Foreground = Palette.Brush(active ? "#B8F7F2E7" : Palette.MutedLight);
    }

    private void SelectCategory(ExerciseCategory? value)
    {
        if (_category == value) return;
        _category = value;
        foreach (var pill in _pills) ApplyPillAppearance(pill);
        RefreshResults();
    }

    private TextBox BuildSearchBox()
    {
        var clear = new Button
        {
            Width = 22,
            Height = 22,
            MinHeight = 22,
            Padding = new Thickness(0),
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(11),
            Cursor = new Cursor(StandardCursorType.Hand),
            Content = new IconControl("x", 12, Palette.Muted),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false,
            IsVisible = false,
        };
        AutomationProperties.SetAutomationId(clear, "library-search-clear");
        AutomationProperties.SetName(clear, "清空搜索");
        clear.PointerEntered += (_, _) => clear.Background = Palette.Brush(Palette.PaperDeep);
        clear.PointerExited += (_, _) => clear.Background = Palette.Brush(Palette.Transparent);
        clear.Click += (_, _) =>
        {
            if (_searchBox is not null) _searchBox.Text = string.Empty;
        };

        var box = new TextBox
        {
            Width = 200,
            MinHeight = 38,
            PlaceholderText = "搜索曲名、技巧或调性…",
            PlaceholderForeground = Palette.Brush(Palette.MutedLight),
            Text = _search,
            InnerLeftContent = new IconControl("search", 14, Palette.Muted) { Margin = new Thickness(0, 0, 6, 0) },
            InnerRightContent = clear,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 12,
        };
        AutomationProperties.SetAutomationId(box, "library-search");
        AutomationProperties.SetName(box, "搜索练习");

        // Only the result count + grid are rebuilt here; the search box itself is never recreated,
        // so typing keeps focus and the caret.
        box.TextChanged += (_, _) =>
        {
            var next = box.Text ?? string.Empty;
            clear.IsVisible = next.Length > 0;
            if (string.Equals(_search, next, StringComparison.Ordinal)) return;
            _search = next;
            RefreshResults();
        };

        _searchBox = box;
        _searchClearButton = clear;
        return box;
    }

    private ComboBox BuildLevelCombo()
    {
        var combo = new ComboBox
        {
            ItemsSource = LevelFilters,
            SelectedIndex = 0,
            Width = 122,
            MinHeight = 38,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Palette.Brush(Palette.SurfaceStrong),
            Foreground = Palette.Brush(Palette.Ink),
            BorderBrush = Palette.Brush(Palette.LineStrong),
        };
        AutomationProperties.SetAutomationId(combo, "library-level");
        AutomationProperties.SetName(combo, "按难度筛选");

        combo.SelectionChanged += (_, _) =>
        {
            int? next = combo.SelectedIndex switch
            {
                1 => 1,
                2 => 2,
                3 => 3,
                _ => null,
            };
            if (_level == next) return;
            _level = next;
            RefreshResults();
        };

        _levelBox = combo;
        return combo;
    }

    // ------------------------------------------------------------------
    //  Result line (count + reset)
    // ------------------------------------------------------------------

    private Control BuildResultLine()
    {
        _tipText = Ui.T("每首练习都可单独循环某几小节", 9.5, Palette.MutedLight, wrap: false);
        _tipText.VerticalAlignment = VerticalAlignment.Center;

        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(_countHost, 0);
        Grid.SetColumn(_tipText, 1);
        Grid.SetColumn(_resetHost, 1);
        line.Children.Add(_countHost);
        line.Children.Add(_tipText);
        line.Children.Add(_resetHost);
        return line;
    }

    private Control BuildCountLine(int count)
    {
        var line = new FlowPanel
        {
            HorizontalSpacing = 4,
            VerticalSpacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        line.Children.Add(Ui.T("找到", 10.5, Palette.Muted, wrap: false));
        line.Children.Add(Ui.T(count.ToString(), 12.5, Palette.Ink, FontWeight.Bold, display: true, wrap: false));
        line.Children.Add(Ui.T("首练习", 10.5, Palette.Muted, wrap: false));
        if (_category is { } category)
            line.Children.Add(Ui.T($"· {ExerciseLibrary.CategoryLabels[category]}", 10.5, Palette.Muted, wrap: false));
        if (_level is { } level)
            line.Children.Add(Ui.T($"· {ExerciseLibrary.LevelLabels[level]}", 10.5, Palette.Muted, wrap: false));
        var keyword = _search.Trim();
        if (keyword.Length > 0)
        {
            var shown = keyword.Length > 16 ? keyword[..16] + "…" : keyword;
            line.Children.Add(Ui.T($"· “{shown}”", 10.5, Palette.Muted, wrap: false));
        }
        return line;
    }

    private Control BuildResetLink()
    {
        var content = Ui.HStack(4, new IconControl("x", 12, Palette.AmberDeep), Ui.T("清除筛选", 10.5, Palette.AmberDeep, FontWeight.Bold, wrap: false));
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(8, 5),
            MinHeight = 28,
            Content = content,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(button, "library-reset-filters");
        AutomationProperties.SetName(button, "清除筛选");
        button.Click += (_, _) => ResetFilters();
        button.PointerEntered += (_, _) => button.Background = Palette.Brush(Palette.AmberSoft);
        button.PointerExited += (_, _) => button.Background = Palette.Brush(Palette.Transparent);
        return button;
    }

    private void ResetFilters()
    {
        _category = null;
        _level = null;
        _search = string.Empty;
        foreach (var pill in _pills) ApplyPillAppearance(pill);

        // These handlers see the state already reset above and skip their own refresh.
        if (_levelBox is not null && _levelBox.SelectedIndex != 0) _levelBox.SelectedIndex = 0;
        if (_searchBox is not null && !string.IsNullOrEmpty(_searchBox.Text)) _searchBox.Text = string.Empty;
        if (_searchClearButton is not null) _searchClearButton.IsVisible = false;

        RefreshResults();
    }

    // ------------------------------------------------------------------
    //  Filtering + refresh
    // ------------------------------------------------------------------

    private void RefreshResults()
    {
        var state = _services.State;
        var filtered = FilterExercises();

        var total = ExerciseLibrary.All.Count;
        var practiced = ExerciseLibrary.All.Count(exercise =>
            state.ExerciseProgress.TryGetValue(exercise.Id, out var progress) && progress.Completions > 0);
        if (_practicedText is not null) _practicedText.Text = $"已练 {practiced} / {total}";

        var hasFilters = _category is not null || _level is not null || !string.IsNullOrWhiteSpace(_search);
        _countHost.Content = BuildCountLine(filtered.Count);
        _resetHost.Content = hasFilters ? BuildResetLink() : null;
        if (_tipText is not null) _tipText.IsVisible = !hasFilters;

        _gridHost.Content = filtered.Count == 0 ? BuildEmptyState() : BuildGrid(filtered, state);
    }

    private List<Exercise> FilterExercises()
    {
        var keyword = _search.Trim();
        return ExerciseLibrary.All
            .Where(exercise => (_category is null || exercise.Category == _category)
                && (_level is null || exercise.Level == _level)
                && (keyword.Length == 0 || MatchesKeyword(exercise, keyword)))
            .ToList();
    }

    private static bool MatchesKeyword(Exercise exercise, string keyword)
    {
        static bool Has(string? value, string key) =>
            !string.IsNullOrEmpty(value) && value.Contains(key, StringComparison.OrdinalIgnoreCase);

        return Has(exercise.Title, keyword)
            || Has(exercise.Subtitle, keyword)
            || Has(exercise.Description, keyword)
            || Has(exercise.Focus, keyword)
            || exercise.Tags.Any(tag => Has(tag, keyword));
    }

    // ------------------------------------------------------------------
    //  Grid + cards
    // ------------------------------------------------------------------

    private static Tone ToneFor(ExerciseTone tone) => tone switch
    {
        ExerciseTone.Amber => AmberTone,
        ExerciseTone.Sage => SageTone,
        ExerciseTone.Clay => ClayTone,
        ExerciseTone.Ink => InkTone,
        ExerciseTone.Forest => ForestTone,
        ExerciseTone.Gold => GoldTone,
        _ => AmberTone,
    };

    private static Control Fact(string icon, string text) => Ui.HStack(
        5,
        new IconControl(icon, 13, Palette.MutedLight),
        Ui.T(text, 10, Palette.InkSoft, FontWeight.Bold, wrap: false));

    private Control BuildGrid(IReadOnlyList<Exercise> exercises, AppState state)
    {
        var grid = new AdaptiveGrid
        {
            MinItemWidth = 380,
            MaxColumns = 2,
            ColumnSpacing = 18,
            RowSpacing = 18,
        };
        AutomationProperties.SetAutomationId(grid, "exercise-grid");
        foreach (var exercise in exercises)
        {
            grid.Children.Add(BuildExerciseCard(exercise, state.ExerciseProgress.GetValueOrDefault(exercise.Id)));
        }
        return grid;
    }

    private Control BuildExerciseCard(Exercise exercise, ExerciseProgress? progress)
    {
        var tone = ToneFor(exercise.Tone);
        var number = (OrderIndex.GetValueOrDefault(exercise.Id) + 1).ToString("00");
        var started = progress is { Completions: > 0 };

        // ---- cover --------------------------------------------------------
        var topLeft = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 5, VerticalAlignment = VerticalAlignment.Center };
        topLeft.Children.Add(new Border
        {
            BorderBrush = Palette.Brush(tone.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(8, 3, 8, 3),
            Child = Ui.T(ExerciseLibrary.CategoryLabels[exercise.Category], 9, tone.Ink, FontWeight.Bold, wrap: false, letterSpacing: 0.4),
        });
        topLeft.Children.Add(Ui.T(
            $"Lv.{exercise.Level} · {ExerciseLibrary.LevelLabels[exercise.Level]}",
            9,
            tone.Muted,
            FontWeight.Bold,
            wrap: false,
            letterSpacing: 0.5));

        var topRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(topLeft, 0);
        topRow.Children.Add(topLeft);
        if (exercise.Featured)
        {
            var pick = new Border
            {
                Background = Palette.Brush(tone.Ink),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Ui.HStack(
                    4,
                    new IconControl("sparkles", 10, tone.Bg),
                    Ui.T("精选", 8.5, tone.Bg, FontWeight.Bold, wrap: false, letterSpacing: 0.4)),
            };
            Grid.SetColumn(pick, 1);
            topRow.Children.Add(pick);
        }

        var indexBlock = Ui.Display(number, 14, tone.Ink, lineHeight: 16);
        indexBlock.Opacity = 0.58;
        indexBlock.VerticalAlignment = VerticalAlignment.Bottom;
        indexBlock.Margin = new Thickness(0, 0, 0, 7);

        var titleBlock = Ui.Display(exercise.Title, 36, tone.Ink, lineHeight: 40);
        titleBlock.VerticalAlignment = VerticalAlignment.Bottom;

        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 11, 0, 0),
        };
        titleRow.Children.Add(indexBlock);
        titleRow.Children.Add(titleBlock);

        var subtitle = Ui.T(exercise.Subtitle, 10.5, tone.Muted, FontWeight.Bold, wrap: false);
        subtitle.TextTrimming = TextTrimming.CharacterEllipsis;

        // Top chips, then the big title, then a flexible gap, then the subtitle pinned to the bottom
        // (mirrors the prototype cover's space-between rhythm).
        var coverGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"),
            Margin = new Thickness(18, 14, 18, 13),
        };
        Grid.SetRow(topRow, 0);
        Grid.SetRow(titleRow, 1);
        Grid.SetRow(subtitle, 3);
        coverGrid.Children.Add(topRow);
        coverGrid.Children.Add(titleRow);
        coverGrid.Children.Add(subtitle);

        var art = new CoverArtControl
        {
            Ink = tone.Ink,
            LineColor = tone.Line,
            Accent = tone.Accent,
            ArtOpacity = 0.82,
            RotationDegrees = -4,
            // CoverArtControl's constructor pins a default 18x18 size; clear it so the art fills the cover.
            Width = double.NaN,
            Height = double.NaN,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        var ringOuter = new Border
        {
            Width = 178,
            Height = 178,
            CornerRadius = new CornerRadius(89),
            BorderBrush = Palette.Brush(tone.Line),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -46, -84),
            IsHitTestVisible = false,
        };
        var ringInner = new Border
        {
            Width = 138,
            Height = 138,
            CornerRadius = new CornerRadius(69),
            BorderBrush = Palette.Brush(tone.Line),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -26, -64),
            Opacity = 0.6,
            IsHitTestVisible = false,
        };

        var cover = new Border
        {
            Height = 152,
            Background = Palette.Brush(tone.Bg),
            CornerRadius = new CornerRadius(23, 23, 0, 0),
            ClipToBounds = true,
            Child = new Grid { Children = { art, ringOuter, ringInner, coverGrid } },
        };
        DockPanel.SetDock(cover, Dock.Top);

        // ---- body ---------------------------------------------------------
        var badges = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        badges.Children.Add(Ui.Badge(MusicTheory.ScaleLabel(exercise.RootPc, exercise.ScaleId), "outline"));
        if (exercise.Tuning != TuningId.Standard)
            badges.Children.Add(Ui.Badge(MusicTheory.Tunings[exercise.Tuning].Name, "amber"));
        if (started)
            badges.Children.Add(Ui.BadgeWithIcon($"已练 {progress!.Completions} 次", "check", "sage"));

        var description = Ui.Muted(exercise.Description, 11, lineHeight: 1.72);
        description.Margin = new Thickness(0, 10, 0, 0);

        var facts = new FlowPanel { HorizontalSpacing = 13, VerticalSpacing = 4, Margin = new Thickness(0, 11, 0, 0) };
        facts.Children.Add(Fact("metronome", $"{exercise.Bpm} BPM"));
        facts.Children.Add(Fact("music", $"{exercise.Bars} 小节 · {exercise.BeatsPerBar}/4"));
        facts.Children.Add(Fact("clock", $"约 {exercise.DurationMin} 分钟"));

        var tags = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 3, Margin = new Thickness(0, 9, 0, 0) };
        foreach (var tag in exercise.Tags)
            tags.Children.Add(Ui.T($"#{tag}", 9.5, Palette.MutedLight, FontWeight.Bold, wrap: false));

        var bestBpm = progress?.BestBpm ?? 0;
        var noteText = bestBpm > 0 ? $"最佳 {bestBpm} BPM" : $"建议 {exercise.Bpm} BPM 起步";
        var note = Ui.HStack(
            5,
            new IconControl(bestBpm > 0 ? "trophy" : "metronome", 12, bestBpm > 0 ? Palette.AmberDeep : Palette.MutedLight),
            Ui.T(noteText, 9.5, bestBpm > 0 ? Palette.InkSoft : Palette.Muted, FontWeight.Bold, wrap: false));
        note.VerticalAlignment = VerticalAlignment.Center;
        note.HorizontalAlignment = HorizontalAlignment.Left;

        var ctaLabel = started ? "再练一次" : "开始跟练";
        var start = Ui.Btn(
            ctaLabel,
            "primary",
            "play",
            () => _services.Navigate($"/practice/{exercise.Id}"),
            small: true,
            automationId: $"exercise-start-{exercise.Id}");
        AutomationProperties.SetName(start, $"{ctaLabel}：{exercise.Title} · {exercise.Subtitle}");

        var footer = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10,
            Margin = new Thickness(0, 12, 0, 0),
        };
        Grid.SetColumn(note, 0);
        Grid.SetColumn(start, 1);
        footer.Children.Add(note);
        footer.Children.Add(start);

        var contentStack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        contentStack.Children.Add(badges);
        contentStack.Children.Add(description);
        contentStack.Children.Add(facts);
        contentStack.Children.Add(tags);

        // The footer is docked to the bottom of the body so footers line up across a row even when
        // descriptions differ in length (the AdaptiveGrid stretches every card in a row to one height).
        var footerBlock = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        footerBlock.Children.Add(Ui.Divider(0, 0));
        footerBlock.Children.Add(footer);

        var body = new DockPanel { LastChildFill = true, Margin = new Thickness(20, 15, 20, 17) };
        DockPanel.SetDock(footerBlock, Dock.Bottom);
        body.Children.Add(footerBlock);
        body.Children.Add(contentStack);

        var card = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24),
            ClipToBounds = true,
            BoxShadow = BoxShadows.Parse("0 3 12 0 #0A183B2D"),
            Child = new DockPanel { LastChildFill = true, Children = { cover, body } },
        };
        AutomationProperties.SetAutomationId(card, $"exercise-card-{exercise.Id}");
        AutomationProperties.SetName(card, $"{exercise.Title} · {exercise.Subtitle}");

        card.PointerEntered += (_, _) =>
        {
            card.BorderBrush = Palette.Brush(Palette.LineStrong);
            card.BoxShadow = BoxShadows.Parse("0 12 30 0 #17183B2D");
        };
        card.PointerExited += (_, _) =>
        {
            card.BorderBrush = Palette.Brush(Palette.Line);
            card.BoxShadow = BoxShadows.Parse("0 3 12 0 #0A183B2D");
        };

        return card;
    }

    // ------------------------------------------------------------------
    //  Empty state
    // ------------------------------------------------------------------

    private Control BuildEmptyState()
    {
        var icon = new Border
        {
            Width = 54,
            Height = 54,
            CornerRadius = new CornerRadius(27),
            Background = Palette.Brush(Palette.AmberSoft),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new IconControl("music", 24, Palette.AmberDeep),
        };

        var title = Ui.Display("没有找到匹配的练习", 23, Palette.Ink, lineHeight: 29);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.TextAlignment = TextAlignment.Center;

        var desc = Ui.T(
            "换个关键词，或者清除筛选看看全部 9 首练习。",
            12,
            Palette.Muted,
            lineHeight: 1.7,
            maxWidth: 420,
            alignment: TextAlignment.Center);
        desc.HorizontalAlignment = HorizontalAlignment.Center;

        var reset = Ui.Btn("查看全部练习", "primary", "rotate", ResetFilters, automationId: "library-empty-reset");
        reset.HorizontalAlignment = HorizontalAlignment.Center;

        var stack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 9,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        stack.Children.Add(icon);
        stack.Children.Add(title);
        stack.Children.Add(desc);
        stack.Children.Add(reset);

        var card = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(24, 46, 24, 44),
            Child = stack,
        };
        AutomationProperties.SetAutomationId(card, "library-empty");
        return card;
    }

    // ------------------------------------------------------------------
    //  Bottom CTA: advanced path
    // ------------------------------------------------------------------

    private Control BuildCta()
    {
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        copy.Children.Add(Ui.Eyebrow("A Little Structure", Palette.OnDarkMuted));
        copy.Children.Add(Gap(8));
        copy.Children.Add(Ui.Display("不知道今天练什么？", 27, Palette.Cream, lineHeight: 33));
        copy.Children.Add(Ui.Display("让路径替你决定。", 27, Palette.Amber, italic: true, lineHeight: 36));
        copy.Children.Add(Gap(8));
        copy.Children.Add(Ui.T(
            "四个阶段、十二个小任务，从「找到音」到「弹出自己的句子」，每一步都有明确的下一步。",
            11.5,
            Palette.OnDarkMuted,
            lineHeight: 1.72,
            maxWidth: 580));

        var stageFlow = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, Margin = new Thickness(0, 13, 0, 0) };
        foreach (var stage in PlanLibrary.Stages)
        {
            stageFlow.Children.Add(new Border
            {
                Background = Palette.Brush(Palette.CreamWash),
                BorderBrush = Palette.Brush(Palette.CreamWashStrong),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(9, 4),
                Child = Ui.HStack(
                    5,
                    Ui.T(stage.Index, 8.5, Palette.Amber, FontWeight.Bold, display: true, wrap: false),
                    Ui.T(stage.Title, 9.5, Palette.Cream, FontWeight.Bold, wrap: false)),
            });
        }
        copy.Children.Add(stageFlow);

        var button = Ui.Btn(
            "打开进阶路径",
            "amber",
            "arrow-right",
            () => _services.Navigate("/plan"),
            automationId: "library-plan-cta");
        _ctaButtonHost = new Border
        {
            Child = button,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var layout = new SplitLayout
        {
            SideWidth = 232,
            Gap = 24,
            Breakpoint = 720,
            Children = { copy, _ctaButtonHost },
        };

        var content = new Grid();
        // The decorative strings live in an overlay so their 320px height never inflates the CTA card.
        content.Children.Add(new OverlayPanel
        {
            Child = new CoverArtControl
            {
                Ink = Palette.Cream,
                LineColor = "#33F7F2E7",
                Accent = Palette.Amber,
                ArtOpacity = 0.26,
                RotationDegrees = -8,
                Width = 480,
                Height = 320,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, -80, 0),
            },
        });
        content.Children.Add(layout);

        return new Border
        {
            Background = Palette.Brush(Palette.Forest),
            CornerRadius = new CornerRadius(24),
            ClipToBounds = true,
            Padding = new Thickness(28, 26, 28, 26),
            Child = content,
        };
    }

    /// <summary>
    /// Hosts a decorative child (the CTA string art) inside a Grid cell without letting the child's
    /// desired size inflate the cell; the child is then arranged across the full cell and clipped.
    /// </summary>
    private sealed class OverlayPanel : Decorator
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            Child?.Measure(availableSize);
            return default;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Child?.Arrange(new Rect(finalSize));
            return finalSize;
        }
    }
}
