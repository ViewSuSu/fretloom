using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
/// 乐句库：左侧当前乐句六线谱预览与操作，右侧风格乐句列表。
/// </summary>
public sealed class LicksPage : UserControl
{
    private sealed class LickRow
    {
        public required Exercise Lick { get; init; }
        public required Button Button { get; init; }
        public required Border Indicator { get; init; }
        public required TextBlock Title { get; init; }
    }

    private const double SideWidth = 300;
    private const double ColumnGap = 16;
    private const double ColumnBreakpoint = 840;
    private const double PreviewPadding = 18;
    private const double TabScrollTolerance = 8;

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 0 };

    private readonly ContentControl _filterHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly ContentControl _mainHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly ContentControl _previewHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top };
    private readonly ContentControl _listHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly SplitLayout _split = new() { SideWidth = SideWidth, Gap = ColumnGap, Breakpoint = ColumnBreakpoint };
    private readonly List<LickRow> _rows = [];
    private readonly DispatcherTimer _playTimer = new();

    private int? _filterIndex;
    private string? _selectedId;
    private TextBlock? _tabHint;
    private bool _playing;

    public LicksPage(AppServices services)
    {
        _services = services;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        AutomationProperties.SetAutomationId(_root, "licks-page");
        AutomationProperties.SetName(_root, "乐句库");
        _playTimer.Tick += OnPlayTimerTick;
        _split.Children.Add(_previewHost);
        _split.Children.Add(_listHost);
        Content = _root;
        BuildShell();
        RefreshAll();
    }

    private void BuildShell()
    {
        _root.Children.Add(Ui.PageTitle(
            string.Empty,
            "乐句库",
            "12 句六大风格常用乐句，含六线谱、音频示范、跟练与转调入口。"));
        _root.Children.Add(Gap(14));
        _root.Children.Add(_filterHost);
        _root.Children.Add(Gap(14));
        _root.Children.Add(_mainHost);
    }

    private static Border Gap(double height) => new() { Height = height };

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_tabHint is not null && !_playing)
            _tabHint.IsVisible = NeedsTabScroll(e.NewSize.Width);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _playTimer.Stop();
        _playing = false;
        _services.StopAudio();
        base.OnDetachedFromVisualTree(e);
    }

    private List<Exercise> FilteredLicks()
    {
        if (_filterIndex is not { } index || index < 0 || index >= LickLibrary.Styles.Length)
            return LickLibrary.All.ToList();
        var style = LickLibrary.Styles[index];
        return LickLibrary.All.Where(lick => string.Equals(lick.Style, style, StringComparison.Ordinal)).ToList();
    }

    private Exercise? SelectedLick() => LickLibrary.Get(_selectedId);

    private void SelectFilter(int? index)
    {
        if (_filterIndex == index) return;
        _filterIndex = index;
        StopPlayback();
        RefreshAll();
    }

    private void SelectLick(string id)
    {
        if (_selectedId == id) return;
        StopPlayback();
        _selectedId = id;
        foreach (var row in _rows) ApplyRowAppearance(row);
        RefreshPreview();
    }

    private void RefreshAll()
    {
        var filtered = FilteredLicks();
        _rows.Clear();
        _filterHost.Content = BuildFilterRow();

        if (filtered.Count == 0)
        {
            _selectedId = null;
            _tabHint = null;
            _previewHost.Content = null;
            _listHost.Content = null;
            _mainHost.Content = BuildEmptyState();
            return;
        }

        if (_selectedId is null || !filtered.Any(lick => lick.Id == _selectedId))
            _selectedId = filtered[0].Id;

        _mainHost.Content = _split;
        _listHost.Content = BuildListColumn(filtered);
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var lick = SelectedLick();
        _previewHost.Content = lick is null ? null : BuildPreview(lick);
    }

    private void PlaySelected()
    {
        var lick = SelectedLick();
        if (lick is null) return;

        _services.StopAudio();
        var clip = _services.Synth.RenderExerciseSegment(lick, 0, ExerciseLibrary.LengthBeats(lick), lick.Bpm, 1.0, guide: true, metronome: true, backing: false);
        _services.PlayClip(clip);

        _playing = true;
        if (_tabHint is not null)
        {
            _tabHint.IsVisible = true;
            _tabHint.Text = "正在播放示范…";
            _tabHint.Foreground = Palette.Brush(Palette.AmberDeep);
            _tabHint.FontWeight = FontWeight.SemiBold;
        }
        _playTimer.Stop();
        _playTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.6, clip.DurationSeconds + 0.2));
        _playTimer.Start();
    }

    private void OnPlayTimerTick(object? sender, EventArgs e)
    {
        _playTimer.Stop();
        _playing = false;
        ResetTabHint();
    }

    private void ResetTabHint()
    {
        if (_tabHint is null) return;
        var lick = SelectedLick();
        _tabHint.Text = lick is null ? string.Empty : $"横向滑动查看完整 {lick.Bars} 小节";
        _tabHint.Foreground = Palette.Brush(Palette.Muted);
        _tabHint.FontWeight = FontWeight.Normal;
        _tabHint.IsVisible = NeedsTabScroll(Bounds.Width);
    }

    private void StopPlayback()
    {
        _playTimer.Stop();
        _playing = false;
        _services.StopAudio();
        ResetTabHint();
    }

    private void OpenPractice(Exercise lick)
    {
        StopPlayback();
        _services.Navigate($"/practice/{lick.Id}");
    }

    private void OpenTranspose(Exercise lick)
    {
        StopPlayback();
        _services.Navigate($"/transpose?lick={lick.Id}");
    }

    private bool NeedsTabScroll(double pageWidth)
    {
        if (pageWidth <= 0) return true;
        var bars = SelectedLick()?.Bars ?? 4;
        var column = pageWidth < ColumnBreakpoint ? pageWidth : pageWidth - SideWidth - ColumnGap;
        return column - PreviewPadding * 2 - TabScrollTolerance < bars * TabViewControl.BarWidth + 10;
    }

    private Control BuildFilterRow()
    {
        var flow = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 6 };
        AutomationProperties.SetAutomationId(flow, "lick-filters");
        flow.Children.Add(BuildFilterChip("全部", LickLibrary.All.Count, _filterIndex is null, null, "lick-filter-all"));
        for (var index = 0; index < LickLibrary.Styles.Length; index += 1)
        {
            var style = LickLibrary.Styles[index];
            var count = LickLibrary.All.Count(lick => string.Equals(lick.Style, style, StringComparison.Ordinal));
            flow.Children.Add(BuildFilterChip(style, count, _filterIndex == index, index, $"lick-filter-{index}"));
        }
        return flow;
    }

    private Button BuildFilterChip(string label, int count, bool active, int? index, string automationId)
    {
        var button = Ui.Btn(label, active ? "primary" : "secondary", null, () => SelectFilter(index), small: true, automationId: automationId);
        button.Content = Ui.HStack(5,
            Ui.T(label, 11.5, active ? Palette.Cream : Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.Mono(count.ToString(), 10, active ? Palette.OnDarkMuted : Palette.MutedLight, FontWeight.Medium));
        AutomationProperties.SetName(button, $"{label}，{count} 句");
        return button;
    }

    private Control BuildListColumn(IReadOnlyList<Exercise> filtered)
    {
        var styleName = _filterIndex is { } index && index >= 0 && index < LickLibrary.Styles.Length
            ? LickLibrary.Styles[index]
            : "全部乐句";

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Margin = new Thickness(2, 0, 2, 0) };
        head.Children.Add(Ui.T(styleName, 12, Palette.InkSoft, FontWeight.SemiBold, wrap: false));
        var count = Ui.Mono($"{filtered.Count} 句", 11, Palette.MutedLight, FontWeight.Medium);
        Grid.SetColumn(count, 1);
        head.Children.Add(count);

        var grid = new AdaptiveGrid { MinItemWidth = 280, MaxColumns = 2, ColumnSpacing = 8, RowSpacing = 6 };
        AutomationProperties.SetAutomationId(grid, "licks-list");
        foreach (var lick in filtered) grid.Children.Add(BuildRow(lick));

        return Ui.VStack(8, head, grid);
    }

    private Control BuildRow(Exercise lick)
    {
        var indicator = new Border
        {
            Width = 3,
            CornerRadius = new CornerRadius(2),
            Background = Palette.Brush(Palette.Amber),
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 2, 0, 2),
        };

        var title = Ui.T(lick.Title, 13, Palette.Ink, FontWeight.SemiBold, wrap: false);
        var titleRow = Ui.HStack(6, title, Ui.Badge(lick.Style ?? "乐句", "outline"));

        var subtitle = Ui.T(lick.Subtitle, 11, Palette.Muted, wrap: false);
        subtitle.TextTrimming = TextTrimming.CharacterEllipsis;

        var meta = Ui.Mono($"{lick.Bpm} BPM · {FretRangeLabel(lick)}", 10, Palette.MutedLight, FontWeight.Medium);

        var copy = Ui.VStack(2, titleRow, subtitle, meta);
        copy.VerticalAlignment = VerticalAlignment.Center;

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        layout.Children.Add(indicator);
        Grid.SetColumn(copy, 1);
        layout.Children.Add(copy);

        var button = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 9, 12, 9),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = layout,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(button, $"lick-card-{lick.Id}");
        AutomationProperties.SetName(button, $"{lick.Title} · {lick.Subtitle}");

        var row = new LickRow { Lick = lick, Button = button, Indicator = indicator, Title = title };
        button.Click += (_, _) => SelectLick(lick.Id);
        button.PointerEntered += (_, _) =>
        {
            if (row.Lick.Id == _selectedId) return;
            button.BorderBrush = Palette.Brush(Palette.LineStrong);
        };
        button.PointerExited += (_, _) => ApplyRowAppearance(row);
        _rows.Add(row);
        ApplyRowAppearance(row);
        return button;
    }

    private void ApplyRowAppearance(LickRow row)
    {
        var selected = row.Lick.Id == _selectedId;
        row.Button.Background = Palette.Brush(selected ? Palette.Surface : Palette.Surface);
        row.Button.BorderBrush = Palette.Brush(selected ? Palette.Ink : Palette.Line);
        row.Button.BorderThickness = new Thickness(1);
        row.Indicator.Opacity = selected ? 1 : 0;
        row.Title.Foreground = Palette.Brush(selected ? Palette.Ink : Palette.InkSoft);
    }

    private Control BuildPreview(Exercise lick)
    {
        var headRow = Ui.HStack(8,
            Ui.T(lick.Title, 20, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.Badge(lick.Style ?? "乐句", "amber"));

        var subtitle = Ui.T(lick.Subtitle, 12.5, Palette.Muted, FontWeight.Medium, wrap: true);

        var tuningSuffix = lick.Tuning != TuningId.Standard ? $" · {MusicTheory.Tunings[lick.Tuning].Name}" : string.Empty;
        var facts = Ui.Mono($"{lick.Bpm} BPM · {lick.Bars} 小节 · {FretRangeLabel(lick)}{tuningSuffix}", 11, Palette.InkSoft, FontWeight.Medium);
        facts.Margin = new Thickness(0, 6, 0, 0);

        var tab = new TabViewControl { Exercise = lick, CurrentBeat = -1, ShowPlayhead = false, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetAutomationId(tab, "lick-tab");

        var tabScroll = new ScrollViewer
        {
            Content = tab,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            Padding = new Thickness(0, 0, 0, 2),
        };
        AutomationProperties.SetAutomationId(tabScroll, "lick-tab-scroll");

        var tabHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Margin = new Thickness(12, 8, 12, 0) };
        tabHead.Children.Add(Ui.T("六线谱", 11, Palette.InkSoft, FontWeight.SemiBold, wrap: false));
        _tabHint = Ui.T($"横向滑动查看完整 {lick.Bars} 小节", 10, Palette.MutedLight, wrap: false);
        _tabHint.VerticalAlignment = VerticalAlignment.Center;
        _tabHint.IsVisible = NeedsTabScroll(Bounds.Width);
        Grid.SetColumn(_tabHint, 1);
        tabHead.Children.Add(_tabHint);

        var tabCard = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Margin = new Thickness(0, 12, 0, 0),
            Child = Ui.VStack(0, tabHead, tabScroll),
        };
        AutomationProperties.SetAutomationId(tabCard, "lick-tab-card");

        var description = Ui.T(lick.Description, 12, Palette.InkSoft, lineHeight: 1.65);
        description.Margin = new Thickness(0, 12, 0, 0);

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3 };
        content.Children.Add(headRow);
        content.Children.Add(subtitle);
        content.Children.Add(facts);
        content.Children.Add(tabCard);
        content.Children.Add(description);

        var tip = lick.Tips.Length > 0 ? lick.Tips[0] : null;
        if (!string.IsNullOrWhiteSpace(tip))
        {
            var tipBar = new Border
            {
                Background = Palette.Brush(Palette.PaperSoft),
                BorderBrush = Palette.Brush(Palette.Amber),
                BorderThickness = new Thickness(3, 0, 0, 0),
                CornerRadius = new CornerRadius(0, 6, 6, 0),
                Padding = new Thickness(10, 7),
                Margin = new Thickness(0, 8, 0, 0),
                Child = Ui.T(tip, 11.5, Palette.Muted, lineHeight: 1.55),
            };
            content.Children.Add(tipBar);
        }

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8, Margin = new Thickness(0, 14, 0, 0) };
        actions.Children.Add(Ui.Btn("听示范", "amber", "play", PlaySelected, automationId: "lick-play"));
        actions.Children.Add(Ui.Btn("进入跟练", "primary", "guitar", () => OpenPractice(lick), automationId: "lick-practice"));
        actions.Children.Add(Ui.Btn("转调练习", "secondary", "rotate", () => OpenTranspose(lick), automationId: "lick-transpose"));
        content.Children.Add(actions);

        var card = Ui.Card(content, padding: PreviewPadding, radius: 10);
        AutomationProperties.SetAutomationId(card, "licks-preview");
        AutomationProperties.SetName(card, $"当前乐句：{lick.Title}");
        return card;
    }

    private static (int Min, int Max) FretRange(Exercise lick)
    {
        var min = int.MaxValue;
        var max = int.MinValue;
        foreach (var note in lick.Notes)
        {
            min = Math.Min(min, note.Fret);
            max = Math.Max(max, note.Fret);
        }
        return min > max ? (0, 0) : (min, max);
    }

    private static string FretRangeLabel(Exercise lick)
    {
        var (min, max) = FretRange(lick);
        return min == max ? $"{min} 品" : $"{min}–{max} 品";
    }

    private Control BuildEmptyState()
    {
        var card = Ui.Card(
            Ui.VStack(8,
                Ui.T("该风格暂无乐句", 15, Palette.Ink, FontWeight.SemiBold),
                Ui.T("切换风格筛选或返回查看全部乐句。", 12, Palette.Muted),
                Ui.Btn("查看全部", "primary", "rotate", () => SelectFilter(null), small: true, automationId: "lick-empty-reset")),
            padding: 24,
            radius: 10);
        AutomationProperties.SetAutomationId(card, "licks-empty");
        return card;
    }
}
