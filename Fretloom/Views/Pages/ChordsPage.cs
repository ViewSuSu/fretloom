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
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 和弦词典：21 个常用吉他和弦，内联详图 + 逐弦指法表 + 扫弦/分解试听。
/// </summary>
public sealed class ChordsPage : UserControl
{
    private const string DetailIdleStatus = "支持扫弦与分解两种试听模式";
    private const string DetailDoneStatus = "试听完成";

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
    private TextBlock _countLine = null!;
    private TextBlock? _detailStatus;
    private Button? _prevButton;
    private Button? _nextButton;

    private string _category = "all";
    private string _query = string.Empty;
    private string? _selectedId;
    private string? _playingDetail;

    private sealed record FilterChip(Button Button, TextBlock Label, TextBlock Count);

    public ChordsPage(AppServices services)
    {
        _services = services;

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

        var root = new StackPanel { Orientation = Orientation.Vertical, Spacing = 16 };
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

    private Control BuildHeader()
    {
        return Ui.PageTitle(
            string.Empty,
            "和弦词典",
            $"{ChordLibrary.All.Count} 个常用和弦，点击卡片查看逐弦指法并试听。",
            Ui.Btn("CAGED 系统", "secondary", "map", () => _services.Navigate("/caged"), small: true));
    }

    private Control BuildToolbar()
    {
        var filters = new FlowPanel { HorizontalSpacing = 4, VerticalSpacing = 4 };
        foreach (var key in FilterKeys)
        {
            var label = key == "all" ? "全部" : ChordLibrary.CategoryLabels[CategoryFromKey(key)];
            var count = key == "all"
                ? ChordLibrary.All.Count
                : ChordLibrary.All.Count(chord => CategoryKey(chord.Category) == key);

            var labelBlock = Ui.T(label, 12, Palette.InkSoft, FontWeight.Medium, wrap: false);
            var countBlock = Ui.Mono(count.ToString(), 10, Palette.MutedLight, FontWeight.Medium);
            var button = new Button
            {
                Content = Ui.HStack(5, labelBlock, countBlock),
                Background = Palette.Brush(Palette.Transparent),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6),
                MinHeight = 32,
                Cursor = new Cursor(StandardCursorType.Hand),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetAutomationId(button, $"chord-filter-{key}");

            var capturedKey = key;
            button.Click += (_, _) => SelectCategory(capturedKey);
            button.PointerEntered += (_, _) => { if (_category != capturedKey) button.Background = Palette.Brush(Palette.InkWash); };
            button.PointerExited += (_, _) => { if (_category != capturedKey) button.Background = Palette.Brush(Palette.Transparent); };

            _filterChips[key] = new FilterChip(button, labelBlock, countBlock);
            filters.Children.Add(button);
        }

        _searchBox = new TextBox
        {
            Text = _query,
            PlaceholderText = "搜索和弦，如 Cmaj7、挂四…",
            PlaceholderForeground = Palette.Brush(Palette.MutedLight),
            Width = 240,
            MinHeight = 34,
            FontSize = 12,
            InnerLeftContent = new IconControl("search", 13.5, Palette.Muted) { Margin = new Thickness(0, 0, 6, 0) },
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(_searchBox, "chord-search");
        _searchBox.TextChanged += (_, _) =>
        {
            var next = _searchBox.Text ?? string.Empty;
            if (next == _query) return;
            _query = next;
            ApplyFilter();
        };

        var top = new SplitLayout
        {
            SideWidth = 250,
            Gap = 12,
            Breakpoint = 760,
            Children = { filters, _searchBox },
        };

        _countLine = Ui.T("21 / 21 个和弦", 11.5, Palette.Muted, FontWeight.Medium, wrap: false);
        AutomationProperties.SetAutomationId(_countLine, "chord-count");

        RefreshFilterStyles();
        return Ui.VStack(8, top, _countLine);
    }

    private void RefreshFilterStyles()
    {
        foreach (var (key, chip) in _filterChips)
        {
            var active = key == _category;
            chip.Button.Background = Palette.Brush(active ? Palette.Forest : Palette.Transparent);
            chip.Label.Foreground = Palette.Brush(active ? Palette.Cream : Palette.InkSoft);
            chip.Label.FontWeight = active ? FontWeight.SemiBold : FontWeight.Medium;
            chip.Count.Foreground = Palette.Brush(active ? Palette.OnDarkMuted : Palette.MutedLight);
        }
    }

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
            if (_selectedId is not null) { _selectedId = null; selectionChanged = true; }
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

    private static bool Matches(ChordDef chord, string query) =>
        chord.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
        || chord.FullName.Contains(query, StringComparison.OrdinalIgnoreCase)
        || chord.Tags.Any(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase));

    private void UpdateCount()
    {
        var parts = new List<string> { $"显示 {_visible.Count} / {ChordLibrary.All.Count} 个和弦" };
        if (_category != "all") parts.Add(ChordLibrary.CategoryLabels[CategoryFromKey(_category)]);
        if (_query.Trim().Length > 0) parts.Add($"“{_query.Trim()}”");
        _countLine.Text = string.Join(" · ", parts);
    }

    private void ApplyGridMetrics(double width)
    {
        if (width <= 0 || _grid is null) return;
        var narrow = width < 520;
        var minItemWidth = narrow ? 156 : 196;
        var maxColumns = narrow ? 2 : width < 960 ? 3 : 4;
        if (Math.Abs(_grid.MinItemWidth - minItemWidth) > 0.01 || _grid.MaxColumns != maxColumns)
        {
            _grid.MinItemWidth = minItemWidth;
            _grid.MaxColumns = maxColumns;
            _grid.InvalidateMeasure();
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

        var grid = new AdaptiveGrid { MinItemWidth = 196, MaxColumns = 4, ColumnSpacing = 12, RowSpacing = 12 };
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

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        top.Children.Add(Ui.Mono($"{OrderById[chord.Id]:00}", 10.5, Palette.MutedLight, FontWeight.Medium));
        var metaTag = Ui.T($"{categoryLabel} · {levelLabel}", 10, Palette.Muted, FontWeight.Medium, wrap: false);
        Grid.SetColumn(metaTag, 1);
        top.Children.Add(metaTag);

        var diagram = new ChordDiagramControl
        {
            Frets = chord.Frets,
            Fingers = chord.Fingers,
            Barre = chord.Barre,
            RootPc = chord.RootPc,
            Tuning = TuningId.Standard,
            ShowFingers = false,
            DiagramWidth = 114,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var plate = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 10, 6, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = diagram,
        };

        var copy = Ui.VStack(1,
            Ui.HStack(6,
                Ui.Mono(chord.Name, 19, Palette.Ink, FontWeight.Bold),
                Ui.T($"{sounding} 弦", 10, Palette.MutedLight, FontWeight.Medium, wrap: false)),
            Ui.T(chord.FullName, 11.5, Palette.Muted, wrap: false));

        var content = Ui.VStack(8, top, plate, copy);

        var button = new Button
        {
            Content = content,
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 11),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinHeight = 0,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"chord-card-{chord.Id}");
        AutomationProperties.SetName(button, $"查看 {chord.Name}：{chord.FullName}");

        var chordId = chord.Id;
        button.Click += (_, _) => OpenChord(chordId);
        button.PointerEntered += (_, _) => { if (_selectedId != chordId) button.BorderBrush = Palette.Brush(Palette.LineStrong); };
        button.PointerExited += (_, _) => ApplyCardStyle(chordId);

        _cardButtons[chordId] = button;
        return button;
    }

    private void ApplyCardStyle(string id)
    {
        if (!_cardButtons.TryGetValue(id, out var button)) return;
        var selected = _selectedId == id;
        button.BorderBrush = Palette.Brush(selected ? Palette.Amber : Palette.Line);
        button.BorderThickness = new Thickness(selected ? 1.5 : 1);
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
        var stack = Ui.VStack(10,
            Ui.T("未找到匹配和弦", 15, Palette.Ink, FontWeight.SemiBold, alignment: TextAlignment.Center),
            Ui.T("尝试其他关键词，或重置筛选查看全部和弦。", 12, Palette.Muted, alignment: TextAlignment.Center),
            Ui.Btn("查看全部", "primary", "rotate", ResetFilters, small: true, automationId: "chord-empty-reset"));
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var empty = Ui.Card(stack, padding: 28, radius: 10);
        AutomationProperties.SetAutomationId(empty, "chord-empty");
        return empty;
    }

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

        var card = Ui.Card(layout, padding: 18, radius: 10);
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
        head.Children.Add(Ui.T("标准调弦", 10, Palette.MutedLight, FontWeight.Medium, wrap: false));
        var range = Ui.Mono("6 → 1 弦", 10, Palette.MutedLight, FontWeight.Medium);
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
            DiagramWidth = 186,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        var legend = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 4 };
        legend.Children.Add(LegendItem(0, LegendDot(Palette.Amber, null), "根音"));
        legend.Children.Add(LegendItem(1, LegendDot(Palette.Transparent, Palette.InkSoft), "空弦"));
        legend.Children.Add(LegendItem(2, Ui.T("×", 12, Palette.Muted, FontWeight.Bold, wrap: false), "不弹"));

        var plate = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 10, 10, 9),
            Child = Ui.VStack(4, head, diagram, legend),
        };

        var meta = Ui.Mono(
            $"{PositionLabel(chord.Frets)} · 根音 {MusicTheory.RootName(chord.RootPc)} · {chord.Frets.Count(f => f >= 0)} 弦",
            10.5, Palette.Muted, FontWeight.Medium, wrap: true);
        return Ui.VStack(8, plate, meta);
    }

    private static Control LegendItem(int column, Control mark, string text)
    {
        var item = Ui.HStack(4, mark, Ui.T(text, 10, Palette.Muted, FontWeight.Medium, wrap: false));
        item.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(item, column);
        return item;
    }

    private static Control LegendDot(string fill, string? border) => new Border
    {
        Width = 8, Height = 8, CornerRadius = new CornerRadius(4),
        Background = fill == Palette.Transparent ? null : Palette.Brush(fill),
        BorderBrush = border is null ? null : Palette.Brush(border),
        BorderThickness = border is null ? new Thickness(0) : new Thickness(1.4),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Control BuildDetailInfo(ChordDef chord, int order)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };

        var titleRow = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 4 };
        titleRow.Children.Add(Ui.Mono(chord.Name, 30, Palette.Ink, FontWeight.Bold, lineHeight: 1.0));
        titleRow.Children.Add(Ui.Badge(ChordLibrary.CategoryLabels[chord.Category], "outline"));
        titleRow.Children.Add(Ui.Badge(LevelLabel(chord.Level), "amber"));
        titleRow.Children.Add(Ui.Mono($"#{order:00}/{ChordLibrary.All.Count}", 11, Palette.MutedLight, FontWeight.Medium));
        stack.Children.Add(titleRow);

        stack.Children.Add(Ui.T(chord.FullName, 13.5, Palette.InkSoft, FontWeight.SemiBold));
        stack.Children.Add(Ui.T(chord.Description, 12.5, Palette.InkSoft, lineHeight: 1.65));

        var tipBox = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Amber),
            BorderThickness = new Thickness(3, 0, 0, 0),
            CornerRadius = new CornerRadius(0, 6, 6, 0),
            Padding = new Thickness(11, 8),
            Margin = new Thickness(0, 2, 0, 0),
            Child = Ui.VStack(2,
                Ui.T("按弦要点", 10.5, Palette.AmberDeep, FontWeight.SemiBold, wrap: false),
                Ui.T(chord.Tip, 12, Palette.InkSoft, lineHeight: 1.55)),
        };
        stack.Children.Add(tipBox);

        if (chord.Tags.Length > 0)
        {
            var tags = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 4, Margin = new Thickness(0, 2, 0, 0) };
            foreach (var tag in chord.Tags)
                tags.Children.Add(Ui.T($"#{tag}", 11, Palette.Muted, FontWeight.Medium, wrap: false));
            stack.Children.Add(tags);
        }
        return stack;
    }

    private Control BuildDetailSide(ChordDef chord)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.T("逐弦指法", 12.5, Palette.Ink, FontWeight.SemiBold, wrap: false));
        var range = Ui.Mono("6 → 1 弦", 10, Palette.MutedLight, FontWeight.Medium);
        Grid.SetColumn(range, 1);
        head.Children.Add(range);
        stack.Children.Add(head);

        stack.Children.Add(BuildFingeringTable(chord));
        stack.Children.Add(Ui.Divider(2, 2));

        var playRow = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 7 };
        playRow.Children.Add(Ui.Btn("扫弦试听", "amber", icon: "volume", onClick: () => PlayDetail("strum"), small: true, automationId: "chord-strum"));
        playRow.Children.Add(Ui.Btn("分解试听", "primary", icon: "music", onClick: () => PlayDetail("arpeggio"), small: true, automationId: "chord-arpeggio"));
        stack.Children.Add(playRow);

        var initialStatus = _playingDetail switch
        {
            "strum" => $"正在扫弦：{chord.Name}",
            "arpeggio" => $"正在分解：{chord.Name}",
            _ => DetailIdleStatus,
        };
        _detailStatus = Ui.T(initialStatus, 11, Palette.Muted);
        stack.Children.Add(_detailStatus);

        var index = _visible.FindIndex(item => item.Id == chord.Id);
        if (index < 0) index = 0;
        var previous = _visible.Count > 0 ? _visible[(index - 1 + _visible.Count) % _visible.Count] : chord;
        var next = _visible.Count > 0 ? _visible[(index + 1) % _visible.Count] : chord;

        var nav = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        _prevButton = Ui.Btn($"上一个 {previous.Name}", "secondary", icon: "chevron-left", onClick: () => CycleSelection(-1), small: true, automationId: "chord-prev");
        _nextButton = Ui.Btn($"下一个 {next.Name}", "secondary", icon: "chevron-right", onClick: () => CycleSelection(1), small: true, automationId: "chord-next");
        nav.Children.Add(_prevButton);
        nav.Children.Add(_nextButton);
        stack.Children.Add(nav);
        return stack;
    }

    private static Control BuildFingeringTable(ChordDef chord)
    {
        const string columns = "46,56,*,56";
        var rootPc = MusicTheory.NormalizePc(chord.RootPc);
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 6, Margin = new Thickness(6, 0, 6, 3) };
        var headings = new[] { "弦", "音", "品位", "手指" };
        for (var column = 0; column < headings.Length; column += 1)
        {
            var block = Ui.T(headings[column], 10, Palette.MutedLight, FontWeight.Medium, wrap: false);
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

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 6 };
            var stringCell = Ui.Mono($"{stringNumber}弦", 11, isRoot ? Palette.AmberDeep : Palette.Muted, FontWeight.SemiBold);
            Grid.SetColumn(stringCell, 0);
            row.Children.Add(stringCell);

            var noteCell = Ui.HStack(4, Ui.Mono(note, 12.5, Palette.Ink, FontWeight.Bold));
            if (isRoot)
            {
                noteCell.Children.Add(new Border
                {
                    Background = Palette.Brush(Palette.Amber),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 1),
                    Child = Ui.T("根", 8.5, Palette.White, FontWeight.Bold, wrap: false),
                });
            }
            Grid.SetColumn(noteCell, 1);
            row.Children.Add(noteCell);

            var position = Ui.T(fretLabel, 11.5, fret < 0 ? Palette.MutedLight : Palette.Ink, FontWeight.Medium, wrap: false);
            Grid.SetColumn(position, 2);
            row.Children.Add(position);

            var hand = Ui.T(handLabel, 11, Palette.Muted, wrap: false);
            hand.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(hand, 3);
            row.Children.Add(hand);

            stack.Children.Add(new Border
            {
                Background = isRoot ? Palette.Brush(Palette.AmberSoft) : Palette.Brush(Palette.Transparent),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 4),
                Child = row,
            });
        }
        return stack;
    }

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
            _detailStatus.Text = arpeggio ? $"正在分解：{chord.Name}" : $"正在扫弦：{chord.Name}";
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

    private Control BuildCagedLink()
    {
        var copy = Ui.VStack(2,
            Ui.T("CAGED 系统与可移动指型", 14, Palette.Ink, FontWeight.SemiBold),
            Ui.T("查看 C → A → G → E → D 五种形状在整条琴颈上的连接关系。", 12, Palette.Muted));

        var button = Ui.Btn("前往 CAGED 系统", "secondary", "arrow-right", () => _services.Navigate("/caged"), small: true, automationId: "chords-caged-link");
        button.VerticalAlignment = VerticalAlignment.Center;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 14 };
        Grid.SetColumn(copy, 0);
        Grid.SetColumn(button, 1);
        row.Children.Add(copy);
        row.Children.Add(button);

        return Ui.Card(row, padding: 16, radius: 10);
    }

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

    private static string LevelLabel(int level) => level switch { 1 => "入门", 2 => "进阶", _ => "挑战" };

    private static string PositionLabel(int[] frets)
    {
        var baseFret = ChordLibrary.ChordBaseFret(frets);
        if (baseFret > 1) return $"第 {baseFret} 品起";
        return frets.Contains(0) ? "开放把位" : "1 品起";
    }

    private sealed class ChordDetailLayout : Panel
    {
        public double WideBreakpoint { get; set; } = 1020;
        public double MediumBreakpoint { get; set; } = 620;
        public double VisualWidth { get; set; } = 216;
        public double SideWidth { get; set; } = 250;
        public double Gap { get; set; } = 20;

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
            foreach (var child in Children) { child.Measure(new Size(width, double.PositiveInfinity)); height += child.DesiredSize.Height; }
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
            foreach (var child in Children) { child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height)); y += child.DesiredSize.Height + Gap; }
            return finalSize;
        }

        private Size MeasureFallback(Size availableSize)
        {
            var width = double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width;
            var height = 0.0;
            foreach (var child in Children) { child.Measure(new Size(width, double.PositiveInfinity)); height += child.DesiredSize.Height; }
            return new Size(width, height + Gap * Math.Max(0, Children.Count - 1));
        }

        private Size ArrangeFallback(Size finalSize)
        {
            var y = 0.0;
            foreach (var child in Children) { child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height)); y += child.DesiredSize.Height + Gap; }
            return finalSize;
        }
    }
}
