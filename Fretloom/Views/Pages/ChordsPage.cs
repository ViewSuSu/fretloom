using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 和弦词典：21 个常用和弦 + CAGED 五型。左侧（宽屏为三栏）内联详情卡代替弹窗，
/// 默认选中 C；筛选/搜索后若当前和弦不在结果里会自动选第一个结果。
/// </summary>
public sealed class ChordsPage : UserControl
{
    private const string DetailIdleStatus = "扫弦听整体，分解听细节；两种都试一遍。";
    private const string DetailDoneStatus = "听完了？再点一次，或换另一种弹法对比。";
    private const string CagedIdleStatus = "点击任意形状试听；每个形状都可以整体上下移动。";

    private static readonly string[] FingerNames = ["", "食指", "中指", "无名指", "小指"];
    private static readonly string[] FilterKeys = ["all", "open", "barre", "seventh", "color"];

    private static readonly Dictionary<string, int> OrderById = ChordLibrary.All
        .Select((chord, index) => (chord.Id, Order: index + 1))
        .ToDictionary(entry => entry.Id, entry => entry.Order, StringComparer.Ordinal);

    private readonly AppServices _services;
    private readonly Dictionary<string, Button> _cardButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FilterChip> _filterChips = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CagedCard> _cagedCards = new(StringComparer.Ordinal);
    private readonly List<ChordDef> _visible = new();

    private readonly Border _detailHost = new() { IsVisible = false };
    private readonly Border _gridHost = new();
    private readonly DispatcherTimer _detailTimer = new();
    private readonly DispatcherTimer _cagedTimer = new();

    private AdaptiveGrid? _grid;
    private AdaptiveGrid? _cagedGrid;
    private TextBox _searchBox = null!;
    private TextBlock _countNumber = null!;
    private TextBlock _countSuffix = null!;
    private TextBlock _countExtra = null!;
    private TextBlock _cagedStatus = null!;
    private TextBlock? _detailStatus;
    private Button? _prevButton;
    private Button? _nextButton;

    private string _category = "all";
    private string _query = string.Empty;
    private string? _selectedId;
    private string? _playingDetail;
    private string? _playingCaged;

    private sealed record FilterChip(Button Button, TextBlock Label, Border CountPill, TextBlock Count);

    private sealed record CagedCard(Button Button, Border PlayPill, IconControl PlayIcon, TextBlock PlayText);

    public ChordsPage(AppServices services)
    {
        _services = services;

        // Deep link: /chords?chord=cmaj7 selects that chord on open.
        var route = AppServices.ParseRoute(services.CurrentRoute);
        _selectedId = route.Query.TryGetValue("chord", out var requested) && ChordLibrary.ById.ContainsKey(requested)
            ? requested
            : ChordLibrary.All[0].Id;

        _detailTimer.Tick += (_, _) =>
        {
            _detailTimer.Stop();
            if (_playingDetail is null) return;
            _playingDetail = null;
            if (_detailStatus is not null) _detailStatus.Text = DetailDoneStatus;
        };
        _cagedTimer.Tick += (_, _) =>
        {
            _cagedTimer.Stop();
            if (_playingCaged is null) return;
            _playingCaged = null;
            RefreshCagedStyles();
            _cagedStatus.Text = CagedIdleStatus;
        };

        var root = new StackPanel { Orientation = Orientation.Vertical, Spacing = 22 };
        root.Children.Add(BuildHeader());
        root.Children.Add(BuildToolbar());
        root.Children.Add(_detailHost);
        root.Children.Add(BuildLibrary());
        root.Children.Add(BuildCagedBand());
        root.Children.Add(BuildTips());
        Content = root;

        SizeChanged += (_, e) => ApplyGridMetrics(e.NewSize.Width);
        ApplyFilter();
    }

    private ChordDef? SelectedChord =>
        _selectedId is not null && ChordLibrary.ById.TryGetValue(_selectedId, out var chord) ? chord : null;

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _detailTimer.Stop();
        _cagedTimer.Stop();
        _services.StopAudio();
        base.OnDetachedFromVisualTree(e);
    }

    // ---------------------------------------------------------------------
    //  Header
    // ---------------------------------------------------------------------

    private static Control BuildHeader()
    {
        var title = new TextBlock
        {
            FontFamily = AppTheme.Display,
            FontSize = 44,
            FontWeight = FontWeight.Medium,
            LineHeight = 44 * 1.08,
            TextWrapping = TextWrapping.Wrap,
        };
        title.Inlines = new InlineCollection
        {
            new Run("和弦不是手型，") { Foreground = Palette.Brush(Palette.Ink) },
            new Run("是声音的形状。") { Foreground = Palette.Brush(Palette.AmberDeep), FontStyle = FontStyle.Italic },
        };
        AutomationProperties.SetName(title, "和弦不是手型，是声音的形状。");

        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        copy.Children.Add(Ui.Eyebrow("和弦词典 · CHORD ATLAS"));
        copy.Children.Add(title);
        copy.Children.Add(Ui.T(
            "点开一张卡片，先听它扫弦与分解的声音，再看手指该落在哪里。二十一个常用和弦，加上 CAGED 的五种可移动形状，让同一份声音在指板上随处落脚。",
            12.5, Palette.Muted, lineHeight: 1.75, maxWidth: 720));

        var row = new AdaptiveRowPanel { Breakpoint = 900, Gap = 20, SideMaxWidth = 240 };
        row.Children.Add(copy);
        row.Children.Add(BuildTuningPlaque());
        return row;
    }

    private static Control BuildTuningPlaque()
    {
        var strings = new (string Note, double Height)[]
        {
            ("E", 30), ("A", 27), ("D", 24), ("G", 22), ("B", 20), ("e", 18),
        };

        var stringsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*"), Height = 44 };
        for (var index = 0; index < strings.Length; index += 1)
        {
            var column = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            column.Children.Add(new Border
            {
                Width = index == 0 ? 2 : 1,
                Height = strings[index].Height,
                CornerRadius = new CornerRadius(2),
                Background = Draw.Alpha(Palette.Cream, (byte)(index == strings.Length - 1 ? 120 : 165)),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            column.Children.Add(Ui.T(strings[index].Note, 10, "#C4D0C7", FontWeight.Bold, wrap: false));
            Grid.SetColumn(column, index);
            stringsGrid.Children.Add(column);
        }

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.T("STANDARD TUNING", 8.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false, letterSpacing: 1.2));
        var range = Ui.T("6 → 1", 8.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false);
        range.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(range, 1);
        head.Children.Add(range);

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 7 };
        content.Children.Add(head);
        content.Children.Add(stringsGrid);
        content.Children.Add(new Border { Height = 1, Background = Draw.Alpha(Palette.Cream, 28) });
        content.Children.Add(Ui.T("标准调弦 · 低音 E 到高音 e", 9.5, Palette.OnDarkFaint, wrap: false));

        return new Border
        {
            Width = 214,
            Background = Gradient("#1D4434", "#143125"),
            BorderBrush = Draw.Alpha(Palette.Cream, 28),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(15, 12, 15, 10),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = content,
        };
    }

    // ---------------------------------------------------------------------
    //  Filter toolbar
    // ---------------------------------------------------------------------

    private Control BuildToolbar()
    {
        var filters = new FlowPanel { HorizontalSpacing = 3, VerticalSpacing = 3 };
        foreach (var key in FilterKeys)
        {
            var label = key == "all" ? "全部" : ChordLibrary.CategoryLabels[CategoryFromKey(key)];
            var count = key == "all"
                ? ChordLibrary.All.Count
                : ChordLibrary.All.Count(chord => CategoryKey(chord.Category) == key);

            var labelBlock = Ui.T(label, 12.5, Palette.InkSoft, FontWeight.Bold, wrap: false);
            var countBlock = Ui.T(count.ToString(), 10, Palette.Muted, FontWeight.Bold, wrap: false);
            var countPill = new Border
            {
                Background = Palette.Brush(Palette.InkWash),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(6, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = countBlock,
            };
            var content = Ui.HStack(6, labelBlock, countPill);
            var button = new Button
            {
                Content = content,
                Background = Palette.Brush(Palette.Transparent),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(11, 7),
                MinHeight = 36,
                MinWidth = 0,
                Cursor = new Cursor(StandardCursorType.Hand),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetAutomationId(button, $"chord-filter-{key}");
            AutomationProperties.SetName(button, $"{label}，{count} 个和弦");

            var capturedKey = key;
            button.Click += (_, _) => SelectCategory(capturedKey);
            button.PointerEntered += (_, _) =>
            {
                if (_category != capturedKey) button.Background = Palette.Brush(Palette.InkWash);
            };
            button.PointerExited += (_, _) =>
            {
                if (_category != capturedKey) button.Background = Palette.Brush(Palette.Transparent);
            };

            _filterChips[key] = new FilterChip(button, labelBlock, countPill, countBlock);
            filters.Children.Add(button);
        }

        _searchBox = new TextBox
        {
            Text = _query,
            PlaceholderText = "搜索和弦，如 Cmaj7、挂四…",
            Width = 288,
            Height = 40,
            MinHeight = 40,
            Padding = new Thickness(36, 8, 12, 8),
            CornerRadius = new CornerRadius(99),
            FontSize = 12.5,
            Background = Palette.Brush(Palette.SurfaceStrong),
            Foreground = Palette.Brush(Palette.Ink),
            BorderBrush = Palette.Brush(Palette.LineStrong),
            BorderThickness = new Thickness(1),
            CaretBrush = Palette.Brush(Palette.AmberDeep),
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _searchBox.Resources["TextControlBackground"] = Palette.Brush(Palette.SurfaceStrong);
        _searchBox.Resources["TextControlBackgroundPointerOver"] = Palette.Brush(Palette.SurfaceStrong);
        _searchBox.Resources["TextControlBackgroundFocused"] = Palette.Brush(Palette.SurfaceStrong);
        _searchBox.Resources["TextControlBorderBrush"] = Palette.Brush(Palette.LineStrong);
        _searchBox.Resources["TextControlBorderBrushPointerOver"] = Palette.Brush(Palette.Muted);
        _searchBox.Resources["TextControlBorderBrushFocused"] = Palette.Brush(Palette.AmberDeep);
        _searchBox.Resources["TextControlForeground"] = Palette.Brush(Palette.Ink);
        _searchBox.Resources["TextControlForegroundPointerOver"] = Palette.Brush(Palette.Ink);
        _searchBox.Resources["TextControlForegroundFocused"] = Palette.Brush(Palette.Ink);
        _searchBox.Resources["TextControlPlaceholderForeground"] = Palette.Brush(Palette.MutedLight);
        AutomationProperties.SetAutomationId(_searchBox, "chord-search");
        AutomationProperties.SetName(_searchBox, "按和弦名、全名或标签搜索");
        _searchBox.TextChanged += (_, _) =>
        {
            var next = _searchBox.Text ?? string.Empty;
            if (next == _query) return;
            _query = next;
            ApplyFilter();
        };

        var searchWrap = new Grid { Width = 288, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        searchWrap.Children.Add(_searchBox);
        var searchIcon = new IconControl("search", 15, Palette.Muted)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 0, 0),
        };
        searchWrap.Children.Add(searchIcon);

        var top = new AdaptiveRowPanel { Breakpoint = 800, Gap = 12, SideMaxWidth = 300 };
        top.Children.Add(filters);
        top.Children.Add(searchWrap);

        _countNumber = Ui.T("0", 19, Palette.Ink, FontWeight.Medium, display: true, wrap: false, lineHeight: 1.2);
        _countSuffix = Ui.T($"/ {ChordLibrary.All.Count} 个和弦", 12, Palette.Muted, wrap: false);
        _countExtra = Ui.T(string.Empty, 11, Palette.AmberDeep, FontWeight.Bold, wrap: false);
        var countRow = Ui.HStack(4, _countNumber, _countSuffix, _countExtra);
        AutomationProperties.SetAutomationId(countRow, "chord-count");

        var hint = Ui.HStack(5,
            new IconControl("volume", 13, Palette.AmberDeep),
            Ui.T("点开卡片，扫弦、分解都能听", 10.5, Palette.MutedLight, wrap: false));
        hint.HorizontalAlignment = HorizontalAlignment.Right;

        var meta = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        meta.Children.Add(countRow);
        Grid.SetColumn(hint, 1);
        meta.Children.Add(hint);

        var body = new StackPanel { Orientation = Orientation.Vertical, Spacing = 10 };
        body.Children.Add(top);
        body.Children.Add(Ui.Divider());
        body.Children.Add(meta);
        return Ui.Card(body, padding: 13, radius: 22);
    }

    private void RefreshFilterStyles()
    {
        foreach (var (key, chip) in _filterChips)
        {
            var active = key == _category;
            chip.Button.Background = Palette.Brush(active ? Palette.Forest : Palette.Transparent);
            chip.Label.Foreground = Palette.Brush(active ? Palette.Cream : Palette.InkSoft);
            chip.CountPill.Background = Palette.Brush(active ? Palette.CreamWash : Palette.InkWash);
            chip.Count.Foreground = Palette.Brush(active ? Palette.Amber : Palette.Muted);
        }
    }

    // ---------------------------------------------------------------------
    //  Filtering, selection and the chord grid
    // ---------------------------------------------------------------------

    private void SelectCategory(string key)
    {
        if (_category == key) return;
        _category = key;
        RefreshFilterStyles();
        ApplyFilter();
    }

    private void ResetFilters()
    {
        _category = "all";
        _query = string.Empty;
        _searchBox.Text = string.Empty;
        RefreshFilterStyles();
        ApplyFilter();
        _searchBox.Focus();
    }

    /// <summary>
    /// Recomputes the visible chord list from <see cref="_category"/> and <see cref="_query"/>
    /// without touching the search box, so typing never loses focus or caret position.
    /// </summary>
    private void ApplyFilter()
    {
        var query = _query.Trim();
        _visible.Clear();
        foreach (var chord in ChordLibrary.All)
        {
            if (_category != "all" && CategoryKey(chord.Category) != _category) continue;
            if (query.Length > 0 && !Matches(chord, query)) continue;
            _visible.Add(chord);
        }

        var selectionChanged = false;
        if (_visible.Count == 0)
        {
            if (_selectedId is not null)
            {
                _selectedId = null;
                selectionChanged = true;
            }
        }
        else if (_selectedId is null || !_visible.Any(chord => chord.Id == _selectedId))
        {
            _selectedId = _visible[0].Id;
            selectionChanged = true;
        }

        if (selectionChanged) StopAllPlayback();

        UpdateCount();
        RebuildGrid();
        RebuildDetail();
    }

    private static bool Matches(ChordDef chord, string query)
    {
        return chord.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || chord.FullName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || chord.Tags.Any(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void UpdateCount()
    {
        _countNumber.Text = _visible.Count.ToString();
        _countSuffix.Text = $"/ {ChordLibrary.All.Count} 个和弦";
        var extras = new List<string>();
        if (_category != "all") extras.Add(ChordLibrary.CategoryLabels[CategoryFromKey(_category)]);
        if (_query.Trim().Length > 0) extras.Add($"关键词「{_query.Trim()}」");
        _countExtra.Text = extras.Count == 0 ? string.Empty : $"· {string.Join(" · ", extras)}";
    }

    private void ApplyGridMetrics(double width)
    {
        if (width <= 0) return;

        if (_grid is not null)
        {
            var narrow = width < 520;
            var minItemWidth = narrow ? 158 : 200;
            var maxColumns = narrow ? 2 : width < 1000 ? 3 : 4;
            if (Math.Abs(_grid.MinItemWidth - minItemWidth) > 0.01 || _grid.MaxColumns != maxColumns)
            {
                _grid.MinItemWidth = minItemWidth;
                _grid.MaxColumns = maxColumns;
                _grid.InvalidateMeasure();
            }
        }

        if (_cagedGrid is not null)
        {
            var (minItemWidth, maxColumns) = width < 520 ? (140.0, 2) : width < 1000 ? (170.0, 3) : (150.0, 5);
            if (Math.Abs(_cagedGrid.MinItemWidth - minItemWidth) > 0.01 || _cagedGrid.MaxColumns != maxColumns)
            {
                _cagedGrid.MinItemWidth = minItemWidth;
                _cagedGrid.MaxColumns = maxColumns;
                _cagedGrid.InvalidateMeasure();
            }
        }
    }

    private Control BuildLibrary()
    {
        var head = new AdaptiveRowPanel { Breakpoint = 760, Gap = 12, SideMaxWidth = 220 };
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        copy.Children.Add(Ui.Eyebrow("CHORD COLLECTION"));
        copy.Children.Add(Ui.Display("从开放把位，到色彩和弦", 24, lineHeight: 1.22));
        copy.Children.Add(Ui.T("每一张卡片都能点开：听两种弹法，看逐弦指法。", 11.5, Palette.Muted, lineHeight: 1.6));
        head.Children.Add(copy);
        head.Children.Add(new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(10, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = Ui.HStack(6,
                new IconControl("guitar", 14, Palette.AmberDeep),
                Ui.T("标准调弦 · 6 弦在左", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false)),
        });

        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 12 };
        stack.Children.Add(head);
        stack.Children.Add(_gridHost);
        return stack;
    }

    private void RebuildGrid()
    {
        _cardButtons.Clear();
        _grid = null;

        if (_visible.Count == 0)
        {
            _gridHost.Child = BuildEmptyState();
            return;
        }

        var grid = new AdaptiveGrid
        {
            MinItemWidth = 200,
            MaxColumns = 4,
            ColumnSpacing = 14,
            RowSpacing = 14,
        };
        foreach (var chord in _visible) grid.Children.Add(BuildChordCard(chord));
        _grid = grid;
        ApplyGridMetrics(Bounds.Width > 0 ? Bounds.Width : 1100);
        _gridHost.Child = grid;
        RefreshCardStyles();
    }

    private Button BuildChordCard(ChordDef chord)
    {
        var categoryLabel = ChordLibrary.CategoryLabels[chord.Category];
        var levelLabel = LevelLabel(chord.Level);
        var sounding = chord.Frets.Count(fret => fret >= 0);

        // Top row: index + badges.
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        top.Children.Add(Ui.T($"{OrderById[chord.Id]:00}", 12, Palette.MutedLight, FontWeight.SemiBold, display: true, wrap: false));
        var badges = Ui.HStack(4, Ui.Badge(categoryLabel, "sage"), Ui.Badge(levelLabel, "outline"));
        badges.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(badges, 1);
        top.Children.Add(badges);

        // Diagram plate.
        var diagram = new ChordDiagramControl
        {
            Frets = chord.Frets,
            Fingers = chord.Fingers,
            Barre = chord.Barre,
            RootPc = chord.RootPc,
            Tuning = TuningId.Standard,
            ShowFingers = false,
            DiagramWidth = 122,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var plateGrid = new Grid();
        plateGrid.Children.Add(diagram);
        var plateLabel = Ui.T($"{sounding} 弦发声", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.6);
        plateLabel.HorizontalAlignment = HorizontalAlignment.Left;
        plateLabel.VerticalAlignment = VerticalAlignment.Top;
        plateLabel.Margin = new Thickness(10, 8, 0, 0);
        plateGrid.Children.Add(plateLabel);
        var playBadge = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(13),
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 7, 7, 0),
            Child = new IconControl("play", 10, Palette.InkSoft, true),
        };
        plateGrid.Children.Add(playBadge);

        var plate = new Border
        {
            Background = Gradient("#FAF6EC", "#EFE8D8"),
            BorderBrush = Draw.Alpha(Palette.Ink, 16),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(8, 22, 8, 8),
            MaxWidth = 320,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = plateGrid,
        };

        // Copy: name, full name, tags.
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2, Margin = new Thickness(3, 0, 3, 0) };
        copy.Children.Add(Ui.Display(chord.Name, 32, lineHeight: 1.06));
        copy.Children.Add(Ui.T(chord.FullName, 11.5, Palette.Muted, FontWeight.SemiBold, lineHeight: 1.5));
        var tags = new FlowPanel { HorizontalSpacing = 9, VerticalSpacing = 3, Margin = new Thickness(0, 5, 0, 0) };
        foreach (var tag in chord.Tags)
        {
            var tagRow = Ui.HStack(4,
                new Border { Width = 3, Height = 3, CornerRadius = new CornerRadius(2), Background = Palette.Brush(Palette.Amber), VerticalAlignment = VerticalAlignment.Center },
                Ui.T(tag, 10, Palette.Muted, FontWeight.Bold, wrap: false));
            tags.Children.Add(tagRow);
        }
        copy.Children.Add(tags);

        // Footer.
        var ctaText = Ui.T("查看指法", 11, Palette.Ink, FontWeight.Bold, wrap: false);
        var ctaIcon = new IconControl("chevron-right", 13, Palette.Ink);
        var foot = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Margin = new Thickness(3, 8, 3, 0),
        };
        foot.Children.Add(Ui.T($"{sounding} 根弦 · {levelLabel}", 10, Palette.MutedLight, FontWeight.Bold, wrap: false));
        var cta = Ui.HStack(3, ctaText, ctaIcon);
        cta.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(cta, 1);
        foot.Children.Add(cta);

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 9 };
        content.Children.Add(top);
        content.Children.Add(plate);
        content.Children.Add(copy);
        content.Children.Add(foot);

        var button = new Button
        {
            Content = content,
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(12, 12, 12, 11),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinHeight = 0,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"chord-card-{chord.Id}");
        AutomationProperties.SetName(button, $"查看 {chord.Name} 和弦详情：{chord.FullName}，{categoryLabel}，{levelLabel}难度");

        var chordId = chord.Id;
        button.Click += (_, _) => OpenChord(chordId);
        button.PointerEntered += (_, _) =>
        {
            if (_selectedId != chordId)
            {
                button.Background = Palette.Brush(Palette.SurfaceStrong);
                button.BorderBrush = Palette.Brush(Palette.LineStrong);
            }
            ctaText.Foreground = Palette.Brush(Palette.AmberDeep);
            ctaIcon.Color = Palette.AmberDeep;
            ctaIcon.InvalidateVisual();
        };
        button.PointerExited += (_, _) =>
        {
            ApplyCardStyle(chordId);
            ctaText.Foreground = Palette.Brush(Palette.Ink);
            ctaIcon.Color = Palette.Ink;
            ctaIcon.InvalidateVisual();
        };

        _cardButtons[chordId] = button;
        return button;
    }

    private void ApplyCardStyle(string id)
    {
        if (!_cardButtons.TryGetValue(id, out var button)) return;
        var selected = _selectedId == id;
        button.Background = Palette.Brush(selected ? Palette.SurfaceStrong : Palette.Surface);
        button.BorderBrush = Palette.Brush(selected ? Palette.Amber : Palette.Line);
        button.BorderThickness = new Thickness(selected ? 2 : 1);
    }

    private void RefreshCardStyles()
    {
        foreach (var id in _cardButtons.Keys) ApplyCardStyle(id);
    }

    private void OpenChord(string id)
    {
        if (_selectedId != id)
        {
            _selectedId = id;
            StopAllPlayback();
            RefreshCardStyles();
            RebuildDetail();
        }
        _detailHost.BringIntoView();
    }

    private void CycleSelection(int delta)
    {
        if (_visible.Count == 0) return;
        var index = _visible.FindIndex(chord => chord.Id == _selectedId);
        if (index < 0) index = 0;
        var next = _visible[(index + delta + _visible.Count) % _visible.Count];
        if (next.Id == _selectedId) return;

        _selectedId = next.Id;
        StopAllPlayback();
        RefreshCardStyles();
        RebuildDetail(focusNav: delta < 0 ? "prev" : "next");
    }

    private Control BuildEmptyState()
    {
        var stack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        stack.Children.Add(new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(26),
            Background = Palette.Brush(Palette.AmberSoft),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new IconControl("search", 22, Palette.AmberDeep),
        });
        var title = Ui.Display("这个和弦，指板上暂时没有。", 23, lineHeight: 1.25);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.TextAlignment = TextAlignment.Center;
        stack.Children.Add(title);

        var message = _query.Trim().Length > 0
            ? $"没有找到和「{_query.Trim()}」匹配的和弦。换个名字或分类试试，也可以回到全部 {ChordLibrary.All.Count} 个常用手型。"
            : $"这个分类下暂时没有和弦。也可以回到全部 {ChordLibrary.All.Count} 个常用手型。";
        var note = Ui.T(message, 12.5, Palette.Muted, lineHeight: 1.8, alignment: TextAlignment.Center);
        note.MaxWidth = 440;
        note.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(note);

        var reset = Ui.Btn("重置筛选，查看全部", "primary", icon: "rotate", onClick: ResetFilters, automationId: "chord-empty-reset");
        reset.HorizontalAlignment = HorizontalAlignment.Center;
        reset.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(reset);

        var empty = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.LineStrong),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(24, 38, 24, 34),
            Child = stack,
        };
        AutomationProperties.SetAutomationId(empty, "chord-empty");
        return empty;
    }

    // ---------------------------------------------------------------------
    //  Inline detail card
    // ---------------------------------------------------------------------

    private void RebuildDetail(string? focusNav = null)
    {
        _detailStatus = null;
        _prevButton = null;
        _nextButton = null;

        var chord = SelectedChord;
        if (chord is null)
        {
            _detailHost.Child = null;
            _detailHost.IsVisible = false;
            return;
        }

        var order = OrderById[chord.Id];
        var layout = new ChordDetailLayout();
        layout.Children.Add(BuildDetailVisual(chord));
        layout.Children.Add(BuildDetailInfo(chord, order));
        layout.Children.Add(BuildDetailSide(chord));

        var card = Ui.Card(layout, padding: 22, radius: 22, shadow: true);
        AutomationProperties.SetAutomationId(card, "chord-detail");
        _detailHost.Child = card;
        _detailHost.IsVisible = true;

        if (focusNav is not null)
        {
            var target = focusNav == "prev" ? _prevButton : _nextButton;
            if (target is not null) Dispatcher.UIThread.Post(() => target.Focus(), DispatcherPriority.Input);
        }
    }

    private static Control BuildDetailVisual(ChordDef chord)
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.T("标准调弦", 9, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 1));
        var range = Ui.T("6 弦 → 1 弦", 9, Palette.MutedLight, FontWeight.Bold, wrap: false);
        range.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(range, 1);
        head.Children.Add(range);

        var diagram = new ChordDiagramControl
        {
            Frets = chord.Frets,
            Fingers = chord.Fingers,
            Barre = chord.Barre,
            RootPc = chord.RootPc,
            Tuning = TuningId.Standard,
            ShowFingers = true,
            DiagramWidth = 196,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0),
        };

        var legend = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 4 };
        legend.Children.Add(LegendItem(0, LegendDot(Palette.Amber, null), "根音"));
        var openItem = LegendItem(1, LegendDot(Palette.Transparent, Palette.Forest2), "空弦");
        legend.Children.Add(openItem);
        var mute = Ui.T("×", 13, Palette.Forest2, FontWeight.Bold, wrap: false);
        mute.Margin = new Thickness(0, -1, 0, 0);
        legend.Children.Add(LegendItem(2, mute, "不弹"));

        var plateStack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        plateStack.Children.Add(head);
        plateStack.Children.Add(diagram);
        plateStack.Children.Add(legend);

        var plate = new Border
        {
            Background = Gradient("#F8F3E7", "#EFE8D8"),
            BorderBrush = Draw.Alpha(Palette.Ink, 20),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(11, 11, 11, 10),
            Child = plateStack,
        };

        var meta = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        meta.Children.Add(MetaChip("把位", PositionLabel(chord.Frets)));
        meta.Children.Add(MetaChip("根音", MusicTheory.RootName(chord.RootPc)));
        meta.Children.Add(MetaChip("发声", $"{chord.Frets.Count(fret => fret >= 0)} 根弦"));

        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 9 };
        stack.Children.Add(plate);
        stack.Children.Add(meta);
        return stack;
    }

    private static Control LegendItem(int column, Control mark, string text)
    {
        var item = Ui.HStack(5, mark, Ui.T(text, 10, Palette.Muted, FontWeight.Bold, wrap: false));
        item.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(item, column);
        return item;
    }

    private static Control LegendDot(string fill, string? border)
    {
        return new Border
        {
            Width = 9,
            Height = 9,
            CornerRadius = new CornerRadius(5),
            Background = fill == Palette.Transparent ? null : Palette.Brush(fill),
            BorderBrush = border is null ? null : Palette.Brush(border),
            BorderThickness = border is null ? new Thickness(0) : new Thickness(1.5),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private static Control MetaChip(string label, string value)
    {
        var stack = Ui.HStack(5,
            Ui.T(label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false),
            Ui.T(value, 10.5, Palette.InkSoft, FontWeight.Bold, wrap: false));
        return new Border
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(8, 4),
            Child = stack,
        };
    }

    private static Control BuildDetailInfo(ChordDef chord, int order)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        stack.Children.Add(Ui.Eyebrow($"CHORD FILE · NO. {order:00} / {ChordLibrary.All.Count}"));

        var badges = Ui.HStack(5,
            Ui.Badge(ChordLibrary.CategoryLabels[chord.Category], "sage"),
            Ui.Badge($"{LevelLabel(chord.Level)}难度", "amber"));
        badges.Margin = new Thickness(0, 24, 0, 0);
        var titleRow = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 4 };
        titleRow.Children.Add(Ui.Display(chord.Name, 52, lineHeight: 1.0));
        titleRow.Children.Add(badges);
        stack.Children.Add(titleRow);

        stack.Children.Add(Ui.T(chord.FullName, 14, Palette.InkSoft, FontWeight.SemiBold, lineHeight: 1.5));
        stack.Children.Add(Ui.T(chord.Description, 13, Palette.InkSoft, lineHeight: 1.85));

        // Tip box.
        var tipIcon = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(13),
            Background = Palette.Brush(Palette.Amber),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new IconControl("sparkles", 13, Palette.Forest),
        };
        var tipCopy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        tipCopy.Children.Add(Ui.T("上手提示", 9.5, Palette.AmberInk, FontWeight.Bold, wrap: false, letterSpacing: 1));
        tipCopy.Children.Add(Ui.T(chord.Tip, 12, Palette.InkSoft, lineHeight: 1.75));
        var tipGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 9 };
        tipGrid.Children.Add(tipIcon);
        Grid.SetColumn(tipCopy, 1);
        tipGrid.Children.Add(tipCopy);
        stack.Children.Add(new Border
        {
            Background = Palette.Brush(Palette.AmberSoft),
            BorderBrush = Draw.Alpha(Palette.Amber, 80),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(10, 9, 12, 9),
            Margin = new Thickness(0, 4, 0, 0),
            Child = tipGrid,
        });

        var tags = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5, Margin = new Thickness(0, 2, 0, 0) };
        foreach (var tag in chord.Tags)
        {
            tags.Children.Add(new Border
            {
                Background = Palette.Brush(Palette.PaperDeep),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(9, 4),
                Child = Ui.T($"#{tag}", 10, Palette.InkSoft, FontWeight.Bold, wrap: false),
            });
        }
        stack.Children.Add(tags);
        return stack;
    }

    private Control BuildDetailSide(ChordDef chord)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.T("逐弦指法", 12.5, Palette.Ink, FontWeight.Bold, wrap: false));
        var range = Ui.T("6 弦 → 1 弦", 10, Palette.MutedLight, FontWeight.SemiBold, wrap: false);
        range.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(range, 1);
        head.Children.Add(range);
        stack.Children.Add(head);

        stack.Children.Add(BuildFingeringTable(chord));
        stack.Children.Add(Ui.Divider(3, 2));

        var playRow = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 7 };
        var strum = Ui.Btn("扫弦试听", "amber", icon: "volume", onClick: () => PlayDetail("strum"), automationId: "chord-strum");
        AutomationProperties.SetName(strum, $"扫弦试听 {chord.Name} 和弦");
        var arpeggio = Ui.Btn("分解试听", "primary", icon: "music", onClick: () => PlayDetail("arpeggio"), automationId: "chord-arpeggio");
        AutomationProperties.SetName(arpeggio, $"分解试听 {chord.Name} 和弦");
        playRow.Children.Add(strum);
        playRow.Children.Add(arpeggio);
        stack.Children.Add(playRow);

        var initialStatus = _playingDetail switch
        {
            "strum" => $"正在扫弦：{chord.Name}，从低音弦扫向高音弦。",
            "arpeggio" => $"正在分解：{chord.Name}，一粒一粒听清每根弦。",
            _ => DetailIdleStatus,
        };
        _detailStatus = Ui.T(initialStatus, 10.5, Palette.Muted, lineHeight: 1.55);
        stack.Children.Add(_detailStatus);

        var index = _visible.FindIndex(item => item.Id == chord.Id);
        if (index < 0) index = 0;
        var previous = _visible.Count > 0 ? _visible[(index - 1 + _visible.Count) % _visible.Count] : chord;
        var next = _visible.Count > 0 ? _visible[(index + 1) % _visible.Count] : chord;

        var nav = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        _prevButton = Ui.Btn($"上一个 {previous.Name}", "secondary", icon: "chevron-left", onClick: () => CycleSelection(-1), small: true, automationId: "chord-prev");
        AutomationProperties.SetName(_prevButton, $"上一个和弦：{previous.Name}，{previous.FullName}");
        _nextButton = Ui.Btn($"下一个 {next.Name}", "secondary", icon: "chevron-right", onClick: () => CycleSelection(1), small: true, automationId: "chord-next");
        AutomationProperties.SetName(_nextButton, $"下一个和弦：{next.Name}，{next.FullName}");
        nav.Children.Add(_prevButton);
        nav.Children.Add(_nextButton);
        stack.Children.Add(nav);
        return stack;
    }

    private static Control BuildFingeringTable(ChordDef chord)
    {
        const string columns = "52,56,*,60";
        var rootPc = MusicTheory.NormalizePc(chord.RootPc);
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(columns),
            ColumnSpacing = 6,
            Margin = new Thickness(6, 0, 6, 3),
        };
        var headings = new[] { "弦", "音", "按法", "手指" };
        for (var column = 0; column < headings.Length; column += 1)
        {
            var block = Ui.T(headings[column], 9, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 0.8);
            if (column == headings.Length - 1) block.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(block, column);
            header.Children.Add(block);
        }
        stack.Children.Add(header);

        for (var index = 0; index < 6 && index < chord.Frets.Length; index += 1)
        {
            var stringNumber = 6 - index;
            var fret = chord.Frets[index];
            var finger = index < chord.Fingers.Length ? chord.Fingers[index] : 0;

            var note = "—";
            var isRoot = false;
            if (fret >= 0)
            {
                var midi = MusicTheory.FretMidi(stringNumber, fret, TuningId.Standard);
                note = MusicTheory.PitchClassName(MusicTheory.NormalizePc(midi));
                isRoot = MusicTheory.NormalizePc(midi) == rootPc;
            }
            var fretLabel = fret < 0 ? "不弹" : fret == 0 ? "空弦" : $"{fret} 品";
            var handLabel = fret > 0 && finger >= 1 && finger <= 4 ? FingerNames[finger] : "—";

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(columns),
                ColumnSpacing = 6,
            };

            var number = Ui.T(stringNumber.ToString(), 10, isRoot ? Palette.Forest : Palette.InkSoft, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center);
            number.HorizontalAlignment = HorizontalAlignment.Center;
            var stringCell = Ui.HStack(4,
                new Border
                {
                    Width = 19,
                    Height = 19,
                    CornerRadius = new CornerRadius(10),
                    Background = Palette.Brush(isRoot ? Palette.Amber : Palette.PaperDeep),
                    Child = number,
                },
                Ui.T("弦", 11, Palette.Muted, FontWeight.Bold, wrap: false));
            Grid.SetColumn(stringCell, 0);
            row.Children.Add(stringCell);

            var noteCell = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            noteCell.Children.Add(Ui.T(note, 13.5, Palette.Ink, FontWeight.SemiBold, display: true, wrap: false));
            if (isRoot)
            {
                noteCell.Children.Add(new Border
                {
                    Background = Palette.Brush(Palette.Amber),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(3, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = Ui.T("根", 8, Palette.Forest, FontWeight.Bold, wrap: false),
                });
            }
            Grid.SetColumn(noteCell, 1);
            row.Children.Add(noteCell);

            var position = Ui.T(fretLabel, 12, fret < 0 ? Palette.MutedLight : Palette.Ink, FontWeight.Bold, wrap: false);
            Grid.SetColumn(position, 2);
            row.Children.Add(position);

            var hand = Ui.T(handLabel, 11, Palette.Muted, FontWeight.SemiBold, wrap: false);
            hand.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(hand, 3);
            row.Children.Add(hand);

            stack.Children.Add(new Border
            {
                Background = isRoot ? Draw.Alpha(Palette.Amber, 28) : Palette.Brush(Palette.Transparent),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6, 5, 6, 5),
                Child = row,
            });
        }
        return stack;
    }

    // ---------------------------------------------------------------------
    //  Playback
    // ---------------------------------------------------------------------

    private static int[] ChordMidis(int[] frets)
    {
        var midis = new List<int>(6);
        for (var index = 0; index < frets.Length && index < 6; index += 1)
        {
            var fret = frets[index];
            if (fret < 0) continue;
            midis.Add(MusicTheory.FretMidi(6 - index, fret, TuningId.Standard));
        }
        return midis.ToArray();
    }

    private void PlayDetail(string mode)
    {
        var chord = SelectedChord;
        if (chord is null) return;

        var arpeggio = mode == "arpeggio";
        StopCagedState();
        StopDetailState();

        var clip = _services.Synth.RenderChord(ChordMidis(chord.Frets), arpeggio);
        _services.StopAudio();
        _services.PlayClip(clip);

        _playingDetail = mode;
        if (_detailStatus is not null)
        {
            _detailStatus.Text = arpeggio
                ? $"正在分解：{chord.Name}，一粒一粒听清每根弦。"
                : $"正在扫弦：{chord.Name}，从低音弦扫向高音弦。";
        }
        _detailTimer.Stop();
        _detailTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.6, clip.DurationSeconds + 0.15));
        _detailTimer.Start();
    }

    private void PlayCaged(CagedShape shape)
    {
        StopDetailState();
        StopCagedState();

        var clip = _services.Synth.RenderChord(ChordMidis(shape.Frets), false);
        _services.StopAudio();
        _services.PlayClip(clip);

        _playingCaged = shape.Id;
        RefreshCagedStyles();
        _cagedStatus.Text = $"正在试听：{shape.Shape} · {shape.Position}";
        _cagedTimer.Stop();
        _cagedTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.6, clip.DurationSeconds + 0.15));
        _cagedTimer.Start();
    }

    private void StopDetailState()
    {
        _detailTimer.Stop();
        if (_playingDetail is null) return;
        _playingDetail = null;
        if (_detailStatus is not null) _detailStatus.Text = DetailIdleStatus;
    }

    private void StopCagedState()
    {
        _cagedTimer.Stop();
        if (_playingCaged is null) return;
        _playingCaged = null;
        RefreshCagedStyles();
        _cagedStatus.Text = CagedIdleStatus;
    }

    private void StopAllPlayback()
    {
        _services.StopAudio();
        StopCagedState();
        StopDetailState();
    }

    // ---------------------------------------------------------------------
    //  CAGED band
    // ---------------------------------------------------------------------

    private Control BuildCagedBand()
    {
        var layer = new Grid();
        layer.Children.Add(new Ellipse
        {
            Width = 380,
            Height = 380,
            Fill = Draw.Alpha(Palette.Amber, 26),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -220, -120, 0),
            IsHitTestVisible = false,
        });
        layer.Children.Add(new WatermarkControl { Text = "CAGED", FontSize = 150, OffsetRight = -12, OffsetBottom = -34, OpacityValue = 0.04 });

        // Header: copy + the three chord tones C / E / G.
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        copy.Children.Add(Ui.Eyebrow("CAGED SYSTEM · 可移动的形状", Palette.OnDarkMuted));
        var title = new TextBlock
        {
            FontFamily = AppTheme.Display,
            FontSize = 34,
            FontWeight = FontWeight.Medium,
            LineHeight = 34 * 1.12,
            TextWrapping = TextWrapping.Wrap,
        };
        title.Inlines = new InlineCollection
        {
            new Run("同一和弦的") { Foreground = Palette.Brush(Palette.Cream) },
            new Run("五张面孔") { Foreground = Palette.Brush(Palette.Amber), FontStyle = FontStyle.Italic },
        };
        AutomationProperties.SetName(title, "同一和弦的五张面孔");
        copy.Children.Add(title);
        copy.Children.Add(Ui.T(
            "以 C 大三和弦为例，C–A–G–E–D 五种形状沿指板向上排列。它们不是五条要背的公式，而是同一组音在指板上的五次搬家。",
            12.5, Palette.OnDarkMuted, lineHeight: 1.85, maxWidth: 620));

        var tones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right };
        tones.Children.Add(ToneCircle("C", "根音", highlight: true));
        tones.Children.Add(ToneCircle("E", "三音", highlight: false));
        tones.Children.Add(ToneCircle("G", "五音", highlight: false));

        var header = new AdaptiveRowPanel { Breakpoint = 820, Gap = 16, SideMaxWidth = 190 };
        header.Children.Add(copy);
        header.Children.Add(tones);

        // The five shapes.
        var track = new AdaptiveGrid
        {
            MinItemWidth = 150,
            MaxColumns = 5,
            ColumnSpacing = 10,
            RowSpacing = 10,
            Margin = new Thickness(0, 4, 0, 0),
        };
        _cagedGrid = track;
        for (var index = 0; index < ChordLibrary.CagedCMajor.Count; index += 1)
            track.Children.Add(BuildCagedCard(ChordLibrary.CagedCMajor[index], index));

        // Footnote + status.
        var noteIcon = new IconControl("sparkles", 14, Palette.Amber) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 0, 0) };
        var noteText = new TextBlock
        {
            FontSize = 11.5,
            FontFamily = AppTheme.Sans,
            LineHeight = 1.75 * 11.5,
            TextWrapping = TextWrapping.Wrap,
        };
        noteText.Inlines = new InlineCollection
        {
            new Run("形状不变，根音换品，和弦就换调。") { Foreground = Palette.Brush(Palette.Cream), FontWeight = FontWeight.Bold },
            new Run(" C 型整体挪到 2 品，就是 D 大三和弦；E 型挪到 1 品，就是 F 大三和弦。") { Foreground = Palette.Brush(Palette.OnDarkMuted) },
        };
        AutomationProperties.SetName(noteText, "形状不变，根音换品，和弦就换调。C 型整体挪到 2 品，就是 D 大三和弦；E 型挪到 1 品，就是 F 大三和弦。");
        var note = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
        note.Children.Add(noteIcon);
        Grid.SetColumn(noteText, 1);
        note.Children.Add(noteText);

        _cagedStatus = Ui.T(CagedIdleStatus, 10.5, Palette.OnDarkFaint, lineHeight: 1.65);
        _cagedStatus.HorizontalAlignment = HorizontalAlignment.Right;
        _cagedStatus.VerticalAlignment = VerticalAlignment.Bottom;

        var foot = new AdaptiveRowPanel { Breakpoint = 820, Gap = 18, SideMaxWidth = 320, Margin = new Thickness(0, 2, 0, 0) };
        foot.Children.Add(note);
        foot.Children.Add(_cagedStatus);

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 14 };
        content.Children.Add(header);
        content.Children.Add(track);
        content.Children.Add(Ui.Divider());
        content.Children.Add(foot);
        layer.Children.Add(content);

        return new Border
        {
            Background = Gradient("#1D4434", "#0F291E"),
            BorderBrush = Draw.Alpha(Palette.Cream, 20),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(24, 26, 24, 22),
            ClipToBounds = true,
            Child = layer,
        };
    }

    private static Control ToneCircle(string note, string label, bool highlight)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new Border
        {
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(20),
            Background = highlight ? Palette.Brush(Palette.Amber) : Palette.Brush(Palette.CreamWash),
            BorderBrush = highlight ? null : Palette.Brush(Palette.CreamWashStrong),
            BorderThickness = highlight ? new Thickness(0) : new Thickness(1),
            Child = Ui.T(note, 18, highlight ? Palette.Forest : Palette.Cream, FontWeight.Medium, display: true, wrap: false, alignment: TextAlignment.Center),
        });
        stack.Children.Add(Ui.T(label, 9, Palette.OnDarkFaint, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center));
        return stack;
    }

    private Button BuildCagedCard(CagedShape shape, int order)
    {
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(Ui.T($"0{order + 1}", 11, Palette.MutedLight, FontWeight.SemiBold, display: true, wrap: false));
        var position = new Border
        {
            Background = Palette.Brush(Palette.InkWash),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(7, 3),
            Child = Ui.T(shape.Position, 9.5, Palette.InkSoft, FontWeight.Bold, wrap: false),
        };
        Grid.SetColumn(position, 1);
        top.Children.Add(position);

        var diagram = new ChordDiagramControl
        {
            Frets = shape.Frets,
            Fingers = shape.Fingers,
            Barre = shape.Barre,
            RootPc = 0,
            Tuning = TuningId.Standard,
            ShowFingers = true,
            DiagramWidth = 106,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 2),
        };

        var nameStack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        nameStack.Children.Add(Ui.Display(shape.Shape, 21, lineHeight: 1.1));
        nameStack.Children.Add(Ui.T("C 大三和弦", 9, Palette.Muted, FontWeight.SemiBold, wrap: false));

        var playIcon = new IconControl("play", 11, Palette.Cream, true);
        var playText = Ui.T("试听", 10, Palette.Cream, FontWeight.Bold, wrap: false);
        var playPill = new Border
        {
            Background = Palette.Brush(Palette.Forest),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(8, 5, 9, 5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(4, playIcon, playText),
        };
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 5 };
        foot.Children.Add(nameStack);
        Grid.SetColumn(playPill, 1);
        foot.Children.Add(playPill);

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 5 };
        content.Children.Add(top);
        content.Children.Add(diagram);
        content.Children.Add(foot);

        var button = new Button
        {
            Content = content,
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(10, 9, 10, 10),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinHeight = 0,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"caged-shape-{shape.Id}");
        AutomationProperties.SetName(button, $"试听 {shape.Shape} C 大三和弦，{shape.Position}");

        button.Click += (_, _) => PlayCaged(shape);
        button.PointerEntered += (_, _) =>
        {
            if (_playingCaged == shape.Id) return;
            button.Background = Palette.Brush("#FFFBF4");
            button.BorderBrush = Palette.Brush(Palette.LineStrong);
            playPill.Background = Palette.Brush(Palette.Amber);
            playIcon.IconName = "play";
            playIcon.Filled = false;
            playIcon.Color = Palette.Forest;
            playIcon.InvalidateVisual();
            playText.Foreground = Palette.Brush(Palette.Forest);
        };
        button.PointerExited += (_, _) => ApplyCagedStyle(shape.Id);

        _cagedCards[shape.Id] = new CagedCard(button, playPill, playIcon, playText);
        return button;
    }

    private void ApplyCagedStyle(string id)
    {
        if (!_cagedCards.TryGetValue(id, out var card)) return;
        var playing = _playingCaged == id;
        card.Button.Background = Palette.Brush(playing ? "#FFF7EA" : Palette.Surface);
        card.Button.BorderBrush = Palette.Brush(playing ? Palette.Amber : Palette.Line);
        card.Button.BorderThickness = new Thickness(playing ? 2 : 1);
        card.PlayPill.Background = Palette.Brush(playing ? Palette.Amber : Palette.Forest);
        card.PlayIcon.IconName = playing ? "volume" : "play";
        card.PlayIcon.Filled = !playing;
        card.PlayIcon.Color = playing ? Palette.Forest : Palette.Cream;
        card.PlayIcon.InvalidateVisual();
        card.PlayText.Text = playing ? "播放中" : "试听";
        card.PlayText.Foreground = Palette.Brush(playing ? Palette.Forest : Palette.Cream);
    }

    private void RefreshCagedStyles()
    {
        foreach (var id in _cagedCards.Keys) ApplyCagedStyle(id);
    }

    // ---------------------------------------------------------------------
    //  Tips
    // ---------------------------------------------------------------------

    private static Control BuildTips()
    {
        var head = new AdaptiveRowPanel { Breakpoint = 700, Gap = 12 };
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        copy.Children.Add(Ui.Eyebrow("HOW TO READ"));
        copy.Children.Add(Ui.Display("指法小贴士", 24, lineHeight: 1.22));
        head.Children.Add(copy);
        var intro = Ui.T("看懂一张和弦图，只需要认住四件事。", 11.5, Palette.Muted, lineHeight: 1.6);
        intro.VerticalAlignment = VerticalAlignment.Bottom;
        intro.HorizontalAlignment = HorizontalAlignment.Right;
        head.Children.Add(intro);

        var tips = new (string Title, string Description, string Art)[]
        {
            ("琥珀色圆点 = 根音", "和弦以哪个音命名，那个音就涂成琥珀色。它常常不止一个，但都是同一个音名的不同八度。", "root"),
            ("○ 空弦，× 不弹", "图顶端的圆圈表示这根弦不用按、直接弹响；叉号表示右手要避开它，或者轻轻闷住。", "marks"),
            ("长条 = 横按", "一根手指同时压住几根弦时，图上会用一条深绿长条表示，条上的数字就是那根手指。", "barre"),
            ("扫弦 vs 分解", "扫弦是“一起响”，听整体的颜色；分解是“一粒一粒响”，听每根弦在说什么。两种都试试，耳朵会记得更牢。", "play"),
        };

        var list = new AdaptiveGrid { MinItemWidth = 320, MaxColumns = 2, ColumnSpacing = 28, RowSpacing = 0 };
        foreach (var tip in tips) list.Children.Add(BuildTip(tip.Title, tip.Description, tip.Art));

        var foot = new FlowPanel { HorizontalSpacing = 20, VerticalSpacing = 6 };
        foot.Children.Add(FootItem("guitar", "标准调弦 E A D G B E"));
        foot.Children.Add(Ui.T("图从左到右：6 弦（低音 E）→ 1 弦（高音 e）", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false));
        foot.Children.Add(FootItem("headphones", "戴上耳机，低频和高频会听得更清楚"));

        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        stack.Children.Add(head);
        stack.Children.Add(list);
        stack.Children.Add(Ui.Divider(8, 6));
        stack.Children.Add(foot);
        return Ui.Card(stack, padding: 22, radius: 22);
    }

    private static Control FootItem(string icon, string text)
    {
        return Ui.HStack(5,
            new IconControl(icon, 14, Palette.AmberDeep),
            Ui.T(text, 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false));
    }

    private static Control BuildTip(string title, string description, string art)
    {
        var text = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3 };
        text.Children.Add(Ui.T(title, 13, Palette.Ink, FontWeight.Bold, lineHeight: 1.5));
        text.Children.Add(Ui.T(description, 12, Palette.Muted, lineHeight: 1.8));

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        grid.Children.Add(BuildTipArt(art));
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        return new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 13, 0, 10),
            Child = grid,
        };
    }

    private static Control BuildTipArt(string kind)
    {
        Control art;
        switch (kind)
        {
            case "root":
                var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                dots.Children.Add(SmallDot(8, Palette.Forest2));
                dots.Children.Add(SmallDot(13, Palette.Amber));
                dots.Children.Add(SmallDot(6, Palette.Forest2));
                art = dots;
                break;
            case "marks":
                var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                marks.Children.Add(Ui.T("○", 18, Palette.Forest2, FontWeight.Bold, wrap: false));
                marks.Children.Add(Ui.T("×", 16, Palette.Forest2, FontWeight.Bold, wrap: false));
                art = marks;
                break;
            case "barre":
                var bar = new Grid { Width = 34, Height = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                bar.Children.Add(new Border { Background = Palette.Brush(Palette.Forest2), CornerRadius = new CornerRadius(99) });
                bar.Children.Add(new Border
                {
                    Width = 6,
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = Palette.Brush(Palette.Amber),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 5, 0),
                });
                art = bar;
                break;
            default:
                var bars = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                foreach (var (height, color) in new[] { (8.0, Palette.Forest2), (18.0, Palette.Amber), (12.0, Palette.Forest2), (22.0, Palette.Forest2) })
                {
                    bars.Children.Add(new Border
                    {
                        Width = 4,
                        Height = height,
                        CornerRadius = new CornerRadius(2),
                        Background = Palette.Brush(color),
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                }
                art = bars;
                break;
        }

        return new Border
        {
            Width = 46,
            Height = 46,
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            VerticalAlignment = VerticalAlignment.Top,
            Child = art,
        };
    }

    private static Control SmallDot(double size, string color)
    {
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = Palette.Brush(color),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    // ---------------------------------------------------------------------
    //  Helpers
    // ---------------------------------------------------------------------

    private static string CategoryKey(ChordCategory category) => category switch
    {
        ChordCategory.Open => "open",
        ChordCategory.Barre => "barre",
        ChordCategory.Seventh => "seventh",
        ChordCategory.Color => "color",
        _ => "open",
    };

    private static ChordCategory CategoryFromKey(string key) => key switch
    {
        "open" => ChordCategory.Open,
        "barre" => ChordCategory.Barre,
        "seventh" => ChordCategory.Seventh,
        "color" => ChordCategory.Color,
        _ => ChordCategory.Open,
    };

    private static string LevelLabel(int level) => level switch
    {
        1 => "入门",
        2 => "进阶",
        _ => "挑战",
    };

    private static string PositionLabel(int[] frets)
    {
        var baseFret = ChordLibrary.ChordBaseFret(frets);
        if (baseFret > 1) return $"第 {baseFret} 品起";
        return frets.Contains(0) ? "开放把位" : "低把位 · 1 品起";
    }

    private static IBrush Gradient(string from, string to)
    {
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new GradientStop(Color.Parse(from), 0),
                new GradientStop(Color.Parse(to), 1),
            },
        };
    }

    // ---------------------------------------------------------------------
    //  Small layout panels
    // ---------------------------------------------------------------------

    /// <summary>
    /// Two-child row: the main child takes the remaining width, the side child keeps its
    /// natural width (capped by <see cref="SideMaxWidth"/>) and is aligned to the right.
    /// Below <see cref="Breakpoint"/> the children stack vertically instead.
    /// </summary>
    private sealed class AdaptiveRowPanel : Panel
    {
        public double Breakpoint { get; set; } = 760;
        public double Gap { get; set; } = 16;
        public double SideMaxWidth { get; set; } = 320;

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count == 0) return new Size(0, 0);
            var width = double.IsInfinity(availableSize.Width) ? 1100 : availableSize.Width;
            if (Children.Count == 1)
            {
                Children[0].Measure(availableSize);
                return Children[0].DesiredSize;
            }

            var main = Children[0];
            var side = Children[1];
            if (width >= Breakpoint)
            {
                side.Measure(new Size(Math.Min(width, SideMaxWidth), double.PositiveInfinity));
                var sideWidth = Math.Min(side.DesiredSize.Width, SideMaxWidth);
                main.Measure(new Size(Math.Max(0, width - sideWidth - Gap), double.PositiveInfinity));
                return new Size(width, Math.Max(main.DesiredSize.Height, side.DesiredSize.Height));
            }

            var height = 0.0;
            var maxWidth = 0.0;
            foreach (var child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
                maxWidth = Math.Max(maxWidth, child.DesiredSize.Width);
            }
            return new Size(Math.Min(width, maxWidth), height + Gap * (Children.Count - 1));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count == 0) return finalSize;
            if (Children.Count == 1)
            {
                Children[0].Arrange(new Rect(finalSize));
                return finalSize;
            }

            var main = Children[0];
            var side = Children[1];
            if (finalSize.Width >= Breakpoint)
            {
                var sideWidth = Math.Min(side.DesiredSize.Width, SideMaxWidth);
                var mainWidth = Math.Max(0, finalSize.Width - sideWidth - Gap);
                main.Arrange(new Rect(0, 0, mainWidth, finalSize.Height));
                side.Arrange(new Rect(mainWidth + Gap, 0, sideWidth, finalSize.Height));
                return finalSize;
            }

            var y = 0.0;
            foreach (var child in Children)
            {
                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + Gap;
            }
            return finalSize;
        }
    }

    /// <summary>
    /// Detail card layout: three columns on wide screens (visual | info | side), two columns
    /// with the side block under the info on medium screens, and a single stack on phones.
    /// </summary>
    private sealed class ChordDetailLayout : Panel
    {
        public double WideBreakpoint { get; set; } = 1040;
        public double MediumBreakpoint { get; set; } = 620;
        public double VisualWidth { get; set; } = 224;
        public double SideWidth { get; set; } = 252;
        public double Gap { get; set; } = 22;

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count < 3) return MeasureFallback(availableSize);
            var width = double.IsInfinity(availableSize.Width) ? 1100 : availableSize.Width;
            var visual = Children[0];
            var info = Children[1];
            var side = Children[2];

            if (width >= WideBreakpoint)
            {
                var infoWidth = Math.Max(0, width - VisualWidth - SideWidth - Gap * 2);
                visual.Measure(new Size(VisualWidth, double.PositiveInfinity));
                info.Measure(new Size(infoWidth, double.PositiveInfinity));
                side.Measure(new Size(SideWidth, double.PositiveInfinity));
                return new Size(width, Math.Max(visual.DesiredSize.Height, Math.Max(info.DesiredSize.Height, side.DesiredSize.Height)));
            }

            if (width >= MediumBreakpoint)
            {
                var infoWidth = Math.Max(0, width - VisualWidth - Gap);
                visual.Measure(new Size(VisualWidth, double.PositiveInfinity));
                info.Measure(new Size(infoWidth, double.PositiveInfinity));
                side.Measure(new Size(infoWidth, double.PositiveInfinity));
                return new Size(width, Math.Max(visual.DesiredSize.Height, info.DesiredSize.Height + Gap + side.DesiredSize.Height));
            }

            var height = 0.0;
            foreach (var child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
            }
            return new Size(width, height + Gap * (Children.Count - 1));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count < 3) return ArrangeFallback(finalSize);
            var visual = Children[0];
            var info = Children[1];
            var side = Children[2];

            if (finalSize.Width >= WideBreakpoint)
            {
                var infoWidth = Math.Max(0, finalSize.Width - VisualWidth - SideWidth - Gap * 2);
                visual.Arrange(new Rect(0, 0, VisualWidth, finalSize.Height));
                info.Arrange(new Rect(VisualWidth + Gap, 0, infoWidth, finalSize.Height));
                side.Arrange(new Rect(VisualWidth + Gap + infoWidth + Gap, 0, SideWidth, finalSize.Height));
                return finalSize;
            }

            if (finalSize.Width >= MediumBreakpoint)
            {
                var infoWidth = Math.Max(0, finalSize.Width - VisualWidth - Gap);
                visual.Arrange(new Rect(0, 0, VisualWidth, finalSize.Height));
                var infoHeight = info.DesiredSize.Height;
                info.Arrange(new Rect(VisualWidth + Gap, 0, infoWidth, infoHeight));
                side.Arrange(new Rect(VisualWidth + Gap, infoHeight + Gap, infoWidth, side.DesiredSize.Height));
                return finalSize;
            }

            var y = 0.0;
            foreach (var child in Children)
            {
                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + Gap;
            }
            return finalSize;
        }

        private Size MeasureFallback(Size availableSize)
        {
            var width = double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width;
            var height = 0.0;
            foreach (var child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
            }
            return new Size(width, height + Gap * Math.Max(0, Children.Count - 1));
        }

        private Size ArrangeFallback(Size finalSize)
        {
            var y = 0.0;
            foreach (var child in Children)
            {
                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + Gap;
            }
            return finalSize;
        }
    }

    /// <summary>Decorative oversized word painted in the corner without affecting layout.</summary>
    private sealed class WatermarkControl : Control
    {
        public string Text { get; set; } = string.Empty;
        public double FontSize { get; set; } = 150;
        public double OffsetRight { get; set; }
        public double OffsetBottom { get; set; }
        public double OpacityValue { get; set; } = 0.04;

        public WatermarkControl()
        {
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            if (string.IsNullOrEmpty(Text)) return;
            var text = Draw.Text(Text, FontSize, Palette.Brush(Palette.Cream), AppTheme.Display, FontWeight.SemiBold);
            using (context.PushOpacity(OpacityValue))
            {
                context.DrawText(text, new Point(Bounds.Width - text.Width - OffsetRight, Bounds.Height - text.Height - OffsetBottom));
            }
        }
    }
}
