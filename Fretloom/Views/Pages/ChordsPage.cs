using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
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
/// 和弦词典：21 个常用和弦。宽屏三栏的内联详情卡代替弹窗，默认选中 C；
/// 筛选/搜索后若当前和弦不在结果里会自动选第一个结果。页尾只保留一个紧凑入口，指向 CAGED 记忆页。
/// </summary>
public sealed class ChordsPage : UserControl
{
    private const string DetailIdleStatus = "扫弦听整体，分解听细节；两种都试一遍。";
    private const string DetailDoneStatus = "听完了？再点一次，或换另一种弹法对比。";

    private static readonly string[] FingerNames = ["", "食指", "中指", "无名指", "小指"];
    private static readonly string[] FilterKeys = ["all", "open", "barre", "seventh", "color"];

    private static readonly Dictionary<string, int> OrderById = ChordLibrary.All
        .Select((chord, index) => (chord.Id, Order: index + 1))
        .ToDictionary(entry => entry.Id, entry => entry.Order, StringComparer.Ordinal);

    private readonly AppServices _services;
    private readonly Dictionary<string, Button> _cardButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FilterChip> _filterChips = new(StringComparer.Ordinal);
    private readonly List<ChordDef> _visible = new();

    private readonly Border _detailHost = new() { IsVisible = false };
    private readonly Border _gridHost = new();
    private readonly DispatcherTimer _detailTimer = new();

    private AdaptiveGrid? _grid;
    private TextBox _searchBox = null!;
    private TextBlock _countNumber = null!;
    private TextBlock _countSuffix = null!;
    private TextBlock _countExtra = null!;
    private TextBlock? _detailStatus;
    private Button? _prevButton;
    private Button? _nextButton;

    private string _category = "all";
    private string _query = string.Empty;
    private string? _selectedId;
    private string? _playingDetail;

    private sealed record FilterChip(Button Button, TextBlock Label, Border CountPill, TextBlock Count);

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

        var root = new StackPanel { Orientation = Orientation.Vertical, Spacing = 22 };
        root.Children.Add(BuildHeader());
        root.Children.Add(BuildToolbar());
        root.Children.Add(_detailHost);
        root.Children.Add(_gridHost);
        root.Children.Add(BuildCagedLink());
        Content = root;

        SizeChanged += (_, e) => ApplyGridMetrics(e.NewSize.Width);
        ApplyFilter();
    }

    private ChordDef? SelectedChord =>
        _selectedId is not null && ChordLibrary.ById.TryGetValue(_selectedId, out var chord) ? chord : null;

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _detailTimer.Stop();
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
            "点开一张卡片，听扫弦与分解，再看手指该落在哪里。",
            12.5, Palette.Muted, lineHeight: 1.75, maxWidth: 720));
        return copy;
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

        var top = new SplitLayout
        {
            SideWidth = 300,
            Gap = 12,
            Breakpoint = 800,
            Children = { filters, searchWrap },
        };

        _countNumber = Ui.T("0", 19, Palette.Ink, FontWeight.Medium, display: true, wrap: false, lineHeight: 1.2);
        _countSuffix = Ui.T($"/ {ChordLibrary.All.Count} 个和弦", 12, Palette.Muted, wrap: false);
        _countExtra = Ui.T(string.Empty, 11, Palette.AmberDeep, FontWeight.Bold, wrap: false);
        var countRow = Ui.HStack(4, _countNumber, _countSuffix, _countExtra);
        AutomationProperties.SetAutomationId(countRow, "chord-count");

        var body = new StackPanel { Orientation = Orientation.Vertical, Spacing = 10 };
        body.Children.Add(top);
        body.Children.Add(Ui.Divider());
        body.Children.Add(countRow);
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

    private void StopDetailState()
    {
        _detailTimer.Stop();
        if (_playingDetail is null) return;
        _playingDetail = null;
        if (_detailStatus is not null) _detailStatus.Text = DetailIdleStatus;
    }

    private void StopAllPlayback()
    {
        _services.StopAudio();
        StopDetailState();
    }

    // ---------------------------------------------------------------------
    //  CAGED entry strip (the five shapes now live on /caged)
    // ---------------------------------------------------------------------

    private Control BuildCagedLink()
    {
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        copy.Children.Add(Ui.Eyebrow("CAGED SYSTEM", Palette.OnDarkMuted));
        copy.Children.Add(Ui.Display("同一和弦的五张面孔", 24, Palette.Cream, lineHeight: 1.22));
        copy.Children.Add(Ui.T(
            "C → A → G → E → D：把五种可移动形状连成整条琴颈。",
            11.5, Palette.OnDarkMuted, lineHeight: 1.65, maxWidth: 640));

        var button = Ui.Btn(
            "进入 CAGED 记忆",
            "amber",
            "arrow-right",
            () => _services.Navigate("/caged"),
            automationId: "chords-caged-link");
        AutomationProperties.SetName(button, "进入 CAGED 记忆页");
        button.VerticalAlignment = VerticalAlignment.Center;

        var layout = new SplitLayout
        {
            SideWidth = 204,
            Gap = 20,
            Breakpoint = 720,
            Children = { copy, button },
        };

        return new Border
        {
            Background = Gradient("#1D4434", "#0F291E"),
            BorderBrush = Draw.Alpha(Palette.Cream, 20),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(22, 18, 22, 18),
            Child = layout,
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

}
