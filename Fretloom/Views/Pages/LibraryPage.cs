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
/// 练习曲库：紧凑头部、分类/难度/关键词筛选，以及高密度、无装饰噪音的乐谱目录卡片。
/// </summary>
public sealed class LibraryPage : UserControl
{
    private sealed record CategoryPill(ExerciseCategory? Value, Button Button, TextBlock Label, TextBlock Count);

    private static readonly string[] LevelFilters = ["全部难度", "入门", "进阶", "挑战"];

    private static readonly IReadOnlyDictionary<string, int> OrderIndex = Enumerable
        .Range(0, ExerciseLibrary.All.Count)
        .ToDictionary(index => ExerciseLibrary.All[index].Id, index => index, StringComparer.Ordinal);

    private const double ToolbarBreakpoint = 860;

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 0 };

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

    private ExerciseCategory? _category;
    private int? _level;
    private string _search = string.Empty;

    private TextBox? _searchBox;
    private Button? _searchClearButton;
    private ComboBox? _levelBox;
    private FlowPanel? _toolbarRight;
    private TextBlock? _practicedText;
    private bool _listening;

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
        _root.Children.Add(Gap(14));
        _root.Children.Add(BuildToolbar());
        _root.Children.Add(Gap(8));
        _root.Children.Add(BuildResultLine());
        _root.Children.Add(Gap(10));
        _root.Children.Add(_gridHost);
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
        if (Dispatcher.UIThread.CheckAccess()) RefreshResults();
        else Dispatcher.UIThread.Post(RefreshResults);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_toolbarRight is not null)
        {
            var stacked = e.NewSize.Width > 0 && e.NewSize.Width < ToolbarBreakpoint;
            _toolbarRight.HorizontalAlignment = stacked ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            _toolbarRight.Width = stacked ? double.NaN : 340;
        }
    }

    private Control BuildHeader()
    {
        _practicedText = Ui.Mono($"已练 0 / {ExerciseLibrary.All.Count}", 11, Palette.SageDeep, FontWeight.SemiBold);
        var practicedBadge = new Border
        {
            Background = Palette.Brush(Palette.Sage),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(9, 5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(5, new IconControl("check", 11, Palette.SageDeep, false, 2.4), _practicedText),
        };
        AutomationProperties.SetAutomationId(practicedBadge, "library-practiced");

        var planButton = Ui.Btn("进阶路径", "secondary", "arrow-right", () => _services.Navigate("/plan"), small: true, automationId: "library-header-plan");

        return Ui.PageTitle(
            string.Empty,
            "练习曲库",
            $"{ExerciseLibrary.All.Count} 首原创练习，涵盖音阶模进、指板定位、指弹表达与技法。",
            practicedBadge,
            planButton);
    }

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
        _toolbarRight.Children.Add(BuildLevelCombo());

        return new SplitLayout
        {
            SideWidth = 340,
            Gap = 12,
            Breakpoint = ToolbarBreakpoint,
            Children = { pills, _toolbarRight },
        };
    }

    private FlowPanel BuildCategoryFlow()
    {
        _pills.Clear();
        var flow = new FlowPanel { HorizontalSpacing = 4, VerticalSpacing = 6 };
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
        var labelBlock = Ui.T(label, 12, Palette.InkSoft, FontWeight.Medium, wrap: false);
        var countBlock = Ui.Mono(count.ToString(), 10, Palette.MutedLight, FontWeight.Medium);
        var content = Ui.HStack(5, labelBlock, countBlock);

        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderBrush = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6),
            MinHeight = 32,
            Content = content,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(button, automationId);
        AutomationProperties.SetName(button, $"{label}，{count} 首");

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
        pill.Label.Foreground = Palette.Brush(active ? Palette.Cream : Palette.InkSoft);
        pill.Label.FontWeight = active ? FontWeight.SemiBold : FontWeight.Medium;
        pill.Count.Foreground = Palette.Brush(active ? Palette.OnDarkMuted : Palette.MutedLight);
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
            Width = 20,
            Height = 20,
            MinHeight = 20,
            Padding = new Thickness(0),
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            Cursor = new Cursor(StandardCursorType.Hand),
            Content = new IconControl("x", 11, Palette.Muted),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false,
            IsVisible = false,
        };
        AutomationProperties.SetAutomationId(clear, "library-search-clear");
        clear.Click += (_, _) => { if (_searchBox is not null) _searchBox.Text = string.Empty; };

        var box = new TextBox
        {
            Width = 200,
            MinHeight = 34,
            PlaceholderText = "搜索曲名、技巧或调性…",
            PlaceholderForeground = Palette.Brush(Palette.MutedLight),
            Text = _search,
            InnerLeftContent = new IconControl("search", 13.5, Palette.Muted) { Margin = new Thickness(0, 0, 6, 0) },
            InnerRightContent = clear,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 12,
        };
        AutomationProperties.SetAutomationId(box, "library-search");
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
            Width = 114,
            MinHeight = 34,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(combo, "library-level");
        combo.SelectionChanged += (_, _) =>
        {
            int? next = combo.SelectedIndex switch { 1 => 1, 2 => 2, 3 => 3, _ => null };
            if (_level == next) return;
            _level = next;
            RefreshResults();
        };

        _levelBox = combo;
        return combo;
    }

    private Control BuildResultLine()
    {
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(_countHost, 0);
        Grid.SetColumn(_resetHost, 1);
        line.Children.Add(_countHost);
        line.Children.Add(_resetHost);
        return line;
    }

    private Control BuildCountLine(int count)
    {
        var parts = new List<string> { $"共 {count} 首" };
        if (_category is { } category) parts.Add(ExerciseLibrary.CategoryLabels[category]);
        if (_level is { } level) parts.Add(ExerciseLibrary.LevelLabels[level]);
        var keyword = _search.Trim();
        if (keyword.Length > 0) parts.Add($"“{(keyword.Length > 16 ? keyword[..16] + "…" : keyword)}”");
        return Ui.T(string.Join(" · ", parts), 11.5, Palette.Muted, FontWeight.Medium, wrap: false);
    }

    private Control BuildResetLink()
    {
        var button = Ui.Btn("清除筛选", "ghost", "x", ResetFilters, small: true, automationId: "library-reset-filters");
        return button;
    }

    private void ResetFilters()
    {
        _category = null;
        _level = null;
        _search = string.Empty;
        foreach (var pill in _pills) ApplyPillAppearance(pill);
        if (_levelBox is not null && _levelBox.SelectedIndex != 0) _levelBox.SelectedIndex = 0;
        if (_searchBox is not null && !string.IsNullOrEmpty(_searchBox.Text)) _searchBox.Text = string.Empty;
        if (_searchClearButton is not null) _searchClearButton.IsVisible = false;
        RefreshResults();
    }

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

    private static string AccentBarFor(ExerciseTone tone) => tone switch
    {
        ExerciseTone.Amber => Palette.Amber,
        ExerciseTone.Sage => Palette.SageDeep,
        ExerciseTone.Clay => Palette.Clay,
        ExerciseTone.Ink => Palette.Forest,
        ExerciseTone.Forest => "#3D5B53",
        ExerciseTone.Gold => "#B88435",
        _ => Palette.Amber,
    };

    private Control BuildGrid(IReadOnlyList<Exercise> exercises, AppState state)
    {
        var grid = new AdaptiveGrid
        {
            MinItemWidth = 296,
            MaxColumns = 3,
            ColumnSpacing = 14,
            RowSpacing = 14,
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
        var number = (OrderIndex.GetValueOrDefault(exercise.Id) + 1).ToString("00");
        var started = progress is { Completions: > 0 };
        var accentColor = AccentBarFor(exercise.Tone);

        var accentStrip = new Border
        {
            Height = 3,
            Background = Palette.Brush(accentColor),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        DockPanel.SetDock(accentStrip, Dock.Top);

        // Top metadata row: catalog index + category + level
        var topLeft = Ui.HStack(8,
            Ui.Mono(number, 11.5, Palette.MutedLight, FontWeight.Bold),
            Ui.T($"{ExerciseLibrary.CategoryLabels[exercise.Category]} · {ExerciseLibrary.LevelLabels[exercise.Level]}", 11, Palette.Muted, FontWeight.Medium, wrap: false));
        var topRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        topRow.Children.Add(topLeft);
        if (started)
        {
            var doneTag = Ui.Badge($"已练 {progress!.Completions} 次", "sage");
            Grid.SetColumn(doneTag, 1);
            topRow.Children.Add(doneTag);
        }
        else if (exercise.Featured)
        {
            var pick = Ui.Badge("推荐", "amber");
            Grid.SetColumn(pick, 1);
            topRow.Children.Add(pick);
        }

        var title = Ui.T(exercise.Title, 17, Palette.Ink, FontWeight.SemiBold, wrap: false);
        var subtitle = Ui.T(exercise.Subtitle, 12, Palette.Muted, FontWeight.Medium, wrap: false);
        subtitle.TextTrimming = TextTrimming.CharacterEllipsis;

        var description = Ui.T(exercise.Description, 11.5, Palette.InkSoft, lineHeight: 1.58);
        description.Margin = new Thickness(0, 8, 0, 0);

        var scalePart = MusicTheory.ScaleLabel(exercise.RootPc, exercise.ScaleId);
        var tuningPart = exercise.Tuning != TuningId.Standard ? $" · {MusicTheory.Tunings[exercise.Tuning].Name}" : string.Empty;
        var facts = Ui.Mono($"{scalePart}{tuningPart} · {exercise.Bpm} BPM · {exercise.Bars} 小节", 10.5, Palette.Muted, FontWeight.Medium, wrap: true);
        facts.Margin = new Thickness(0, 10, 0, 0);

        var bestBpm = progress?.BestBpm ?? 0;
        var noteText = bestBpm > 0 ? $"最佳 {bestBpm} BPM" : $"约 {exercise.DurationMin} 分钟";
        var note = Ui.Mono(noteText, 10.5, bestBpm > 0 ? Palette.InkSoft : Palette.MutedLight, FontWeight.Medium);
        note.VerticalAlignment = VerticalAlignment.Center;

        var ctaLabel = started ? "再练" : "开始跟练";
        var start = Ui.Btn(ctaLabel, "primary", "play", () => _services.Navigate($"/practice/{exercise.Id}"), small: true, automationId: $"exercise-start-{exercise.Id}");
        AutomationProperties.SetName(start, $"{ctaLabel}：{exercise.Title} · {exercise.Subtitle}");

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Margin = new Thickness(0, 10, 0, 0) };
        Grid.SetColumn(note, 0);
        Grid.SetColumn(start, 1);
        footer.Children.Add(note);
        footer.Children.Add(start);

        var footerBlock = Ui.VStack(0, Ui.Divider(0, 0), footer);
        footerBlock.Margin = new Thickness(0, 12, 0, 0);
        DockPanel.SetDock(footerBlock, Dock.Bottom);

        var contentStack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
        contentStack.Children.Add(topRow);
        contentStack.Children.Add(Gap(4));
        contentStack.Children.Add(title);
        contentStack.Children.Add(subtitle);
        contentStack.Children.Add(description);
        contentStack.Children.Add(facts);

        var body = new DockPanel { LastChildFill = true, Margin = new Thickness(16, 14, 16, 14) };
        body.Children.Add(footerBlock);
        body.Children.Add(contentStack);

        var card = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Child = new DockPanel { LastChildFill = true, Children = { accentStrip, body } },
        };
        AutomationProperties.SetAutomationId(card, $"exercise-card-{exercise.Id}");
        AutomationProperties.SetName(card, $"{exercise.Title} · {exercise.Subtitle}");

        card.PointerEntered += (_, _) => card.BorderBrush = Palette.Brush(Palette.LineStrong);
        card.PointerExited += (_, _) => card.BorderBrush = Palette.Brush(Palette.Line);

        return card;
    }

    private Control BuildEmptyState()
    {
        var stack = Ui.VStack(10,
            Ui.T("没有匹配的练习曲", 15, Palette.Ink, FontWeight.SemiBold, alignment: TextAlignment.Center),
            Ui.T($"尝试更换关键词，或重置筛选查看全部 {ExerciseLibrary.All.Count} 首练习。", 12, Palette.Muted, alignment: TextAlignment.Center),
            Ui.Btn("查看全部", "primary", "rotate", ResetFilters, small: true, automationId: "library-empty-reset"));
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var card = Ui.Card(stack, padding: 32, radius: 10);
        AutomationProperties.SetAutomationId(card, "library-empty");
        return card;
    }
}
