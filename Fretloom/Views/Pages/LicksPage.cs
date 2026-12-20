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
/// 乐句工坊 · Lick Library。
/// 左侧是当前乐句的预览卡（风格、六线谱、说明与试听 / 跟练 / 转调入口），右侧是按风格筛出的乐句列表。
/// 页面骨架只构建一次：切换筛选时重建筛选条与列表，切换乐句时只重建预览并就地更新选中态；
/// 根内容不包含 ScrollViewer（MainView 已提供外层滚动与留白）。
/// </summary>
public sealed class LicksPage : UserControl
{
    private sealed class LickRow
    {
        public required Exercise Lick { get; init; }
        public required Button Button { get; init; }
        public required IconControl Chevron { get; init; }
        public required Border SelectedMark { get; init; }
    }

    // Layout tokens. Breakpoint / side width are compared against the page width
    // (the page already sits inside MainView's padding).
    private const double SideWidth = 320;
    private const double ColumnGap = 22;
    private const double ColumnBreakpoint = 900;
    private const double PreviewPadding = 20;
    private const double TabScrollTolerance = 8;

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 0 };

    // Build-once hosts: filter / selection changes only replace their Content.
    private readonly ContentControl _filterHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly ContentControl _mainHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    // Top-aligned so the preview card hugs its content instead of stretching to the list's height.
    private readonly ContentControl _previewHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top };
    private readonly ContentControl _listHost = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly SplitLayout _split = new() { SideWidth = SideWidth, Gap = ColumnGap, Breakpoint = ColumnBreakpoint };
    private readonly List<LickRow> _rows = [];
    private readonly DispatcherTimer _playTimer = new();

    // Local state: null filter = 全部.
    private int? _filterIndex;
    private string? _selectedId;
    private TextBlock? _tabHint;
    private bool _playing;

    // ------------------------------------------------------------------
    //  Construction
    // ------------------------------------------------------------------

    public LicksPage(AppServices services)
    {
        _services = services;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        AutomationProperties.SetAutomationId(_root, "licks-page");
        AutomationProperties.SetName(_root, "乐句工坊");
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
            "乐句工坊 · LICK LIBRARY",
            "把常用的乐句，练成自己的话。",
            "按风格挑一句：布鲁斯、摇滚、乡村、爵士、民谣指弹、放克。每句 4 小节，带六线谱、示范与跟练入口。"));
        _root.Children.Add(Gap(18));
        _root.Children.Add(_filterHost);
        _root.Children.Add(Gap(16));
        _root.Children.Add(_mainHost);
    }

    private static Border Gap(double height) => new() { Height = height };

    // ------------------------------------------------------------------
    //  Lifecycle
    // ------------------------------------------------------------------

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        // At very wide widths the whole TAB fits, so the "swipe" hint would be noise.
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

    // ------------------------------------------------------------------
    //  State + refresh
    // ------------------------------------------------------------------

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

        // Keep the current selection when it is still in the filtered set; otherwise
        // fall back to the first lick of the chosen style.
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

    // ------------------------------------------------------------------
    //  Audio: one-shot demo clip + a small "now playing" hint
    // ------------------------------------------------------------------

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
            _tabHint.FontWeight = FontWeight.Bold;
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
        _tabHint.Text = lick is null ? string.Empty : $"左右滑动看完整 {lick.Bars} 小节";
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

    /// <summary>True when the four-bar TAB (fixed 236px bars) is wider than the preview column.</summary>
    private bool NeedsTabScroll(double pageWidth)
    {
        if (pageWidth <= 0) return true;
        var bars = SelectedLick()?.Bars ?? 4;
        var column = pageWidth < ColumnBreakpoint ? pageWidth : pageWidth - SideWidth - ColumnGap;
        return column - PreviewPadding * 2 - TabScrollTolerance < bars * TabViewControl.BarWidth + 10;
    }

    // ------------------------------------------------------------------
    //  Style filter row
    // ------------------------------------------------------------------

    private Control BuildFilterRow()
    {
        var flow = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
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
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(Ui.T(label, 11, active ? Palette.Cream : Palette.Ink, FontWeight.Bold, wrap: false));
        content.Children.Add(Ui.T(count.ToString(), 9.5, active ? "#B8F7F2E7" : Palette.MutedLight, FontWeight.Bold, wrap: false));
        button.Content = content;
        button.MinHeight = 34;
        button.Padding = new Thickness(12, 6, 12, 6);
        AutomationProperties.SetName(button, $"{label}，{count} 句");
        AutomationProperties.SetHelpText(button, "按风格筛选乐句");
        return button;
    }

    // ------------------------------------------------------------------
    //  Right column: filtered lick list
    // ------------------------------------------------------------------

    private Control BuildListColumn(IReadOnlyList<Exercise> filtered)
    {
        var styleName = _filterIndex is { } index && index >= 0 && index < LickLibrary.Styles.Length
            ? LickLibrary.Styles[index]
            : "全部乐句";

        var dot = new Border
        {
            Width = 5,
            Height = 5,
            CornerRadius = new CornerRadius(3),
            Background = Palette.Brush(Palette.Amber),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = Ui.T(styleName, 10.5, Palette.InkSoft, FontWeight.Bold, wrap: false, letterSpacing: 0.9);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Margin = new Thickness(2, 0, 2, 0) };
        head.Children.Add(Ui.HStack(6, dot, title));
        var count = Ui.T($"{filtered.Count} 句", 9.5, Palette.MutedLight, FontWeight.Bold, wrap: false);
        count.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(count, 1);
        head.Children.Add(count);

        // Two compact columns at tablet width, one column in the desktop side rail and on phones.
        var grid = new AdaptiveGrid { MinItemWidth = 300, MaxColumns = 2, ColumnSpacing = 8, RowSpacing = 8 };
        AutomationProperties.SetAutomationId(grid, "licks-list");
        foreach (var lick in filtered) grid.Children.Add(BuildRow(lick));

        return Ui.VStack(9, head, grid);
    }

    private Control BuildRow(Exercise lick)
    {
        var badge = new Border
        {
            Background = Palette.Brush(Palette.AmberSoft),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(7, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.T(lick.Style ?? "乐句", 9, Palette.AmberInk, FontWeight.Bold, wrap: false, letterSpacing: 0.3),
        };
        var title = Ui.T(lick.Title, 13.5, Palette.Ink, FontWeight.Bold, wrap: false);
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(badge);
        titleRow.Children.Add(title);

        var subtitle = Ui.T(lick.Subtitle, 10.5, Palette.Muted, wrap: false, lineHeight: 1.5);
        subtitle.TextTrimming = TextTrimming.CharacterEllipsis;

        var meta = Ui.HStack(
            5,
            new IconControl("metronome", 11, Palette.MutedLight),
            Ui.T($"{lick.Bpm} BPM", 9.5, Palette.InkSoft, FontWeight.Bold, wrap: false),
            Ui.T("·", 9.5, Palette.MutedLight, wrap: false),
            Ui.T(FretRangeLabel(lick), 9.5, Palette.Muted, FontWeight.Bold, wrap: false));

        var copy = Ui.VStack(3, titleRow, subtitle, meta);
        copy.VerticalAlignment = VerticalAlignment.Center;

        var chevron = new IconControl("chevron-right", 14, Palette.MutedLight) { VerticalAlignment = VerticalAlignment.Center };
        var selectedMark = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = Palette.Brush(Palette.Amber),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new IconControl("check", 12, Palette.Forest, false, 2.6),
        };
        var indicator = new Grid { Width = 22, VerticalAlignment = VerticalAlignment.Center };
        indicator.Children.Add(chevron);
        indicator.Children.Add(selectedMark);

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        layout.Children.Add(copy);
        Grid.SetColumn(indicator, 1);
        layout.Children.Add(indicator);

        var button = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(12, 10, 12, 10),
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
        AutomationProperties.SetHelpText(button, "查看这句乐句的六线谱并试听");

        var row = new LickRow { Lick = lick, Button = button, Chevron = chevron, SelectedMark = selectedMark };
        button.Click += (_, _) => SelectLick(lick.Id);
        button.PointerEntered += (_, _) =>
        {
            if (row.Lick.Id == _selectedId) return;
            button.Background = Palette.Brush(Palette.SurfaceStrong);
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
        row.Button.Background = Palette.Brush(selected ? Palette.SurfaceStrong : Palette.Surface);
        row.Button.BorderBrush = Palette.Brush(selected ? Palette.Forest : Palette.Line);
        row.Button.BorderThickness = new Thickness(selected ? 1.5 : 1);
        row.SelectedMark.IsVisible = selected;
        row.Chevron.IsVisible = !selected;
    }

    // ------------------------------------------------------------------
    //  Left column: preview card
    // ------------------------------------------------------------------

    private Control BuildPreview(Exercise lick)
    {
        var badge = new Border
        {
            Background = Palette.Brush(Palette.AmberSoft),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(10, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = Ui.T(lick.Style ?? "乐句", 10, Palette.AmberInk, FontWeight.Bold, wrap: false, letterSpacing: 0.6),
        };

        var title = Ui.Display(lick.Title, 34, Palette.Ink, lineHeight: 40);
        var subtitle = Ui.T(lick.Subtitle, 12, Palette.Muted, FontWeight.SemiBold, wrap: true, lineHeight: 1.6);

        var facts = new FlowPanel { HorizontalSpacing = 14, VerticalSpacing = 5, Margin = new Thickness(0, 12, 0, 0) };
        facts.Children.Add(Fact("metronome", $"{lick.Bpm} BPM"));
        facts.Children.Add(Fact("music", $"{lick.Bars} 小节"));
        facts.Children.Add(Fact("guitar", FretRangeLabel(lick)));
        if (lick.Tuning != TuningId.Standard)
            facts.Children.Add(Fact("sliders", MusicTheory.Tunings[lick.Tuning].Name));

        // ---- TAB card (fixed 236px bars scroll inside a warm surface) -----
        // Left-aligned so an ultra-wide preview shows four equal 236px bars instead of stretching the last one.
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

        var tabHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Margin = new Thickness(14, 9, 14, 0) };
        tabHead.Children.Add(Ui.T("TAB · 六线谱", 9.5, Palette.InkSoft, FontWeight.Bold, wrap: false, letterSpacing: 1.1));
        _tabHint = Ui.T($"左右滑动看完整 {lick.Bars} 小节", 9, Palette.Muted, wrap: false);
        _tabHint.VerticalAlignment = VerticalAlignment.Center;
        _tabHint.IsVisible = NeedsTabScroll(Bounds.Width);
        Grid.SetColumn(_tabHint, 1);
        tabHead.Children.Add(_tabHint);

        var tabCard = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            ClipToBounds = true,
            Margin = new Thickness(0, 12, 0, 0),
            Child = Ui.VStack(0, tabHead, tabScroll),
        };
        AutomationProperties.SetAutomationId(tabCard, "lick-tab-card");

        // ---- copy ----------------------------------------------------------
        var description = Ui.T(lick.Description, 11.5, Palette.InkSoft, lineHeight: 1.78);
        description.Margin = new Thickness(0, 13, 0, 0);

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        content.Children.Add(badge);
        content.Children.Add(Gap(8));
        content.Children.Add(title);
        content.Children.Add(Gap(3));
        content.Children.Add(subtitle);
        content.Children.Add(facts);
        content.Children.Add(tabCard);
        content.Children.Add(description);

        var tip = lick.Tips.Length > 0 ? lick.Tips[0] : null;
        if (!string.IsNullOrWhiteSpace(tip))
        {
            var tipIcon = new IconControl("sparkles", 12, Palette.AmberDeep) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 0, 0) };
            var tipText = Ui.T(tip, 10.5, Palette.Muted, lineHeight: 1.65);
            var tipRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 7, Margin = new Thickness(0, 10, 0, 0) };
            tipRow.Children.Add(tipIcon);
            Grid.SetColumn(tipText, 1);
            tipRow.Children.Add(tipText);
            content.Children.Add(tipRow);
        }

        // ---- actions -------------------------------------------------------
        var play = Ui.Btn("听示范", "primary", "play", PlaySelected, automationId: "lick-play");
        AutomationProperties.SetName(play, "听示范");
        AutomationProperties.SetHelpText(play, $"播放《{lick.Title}》的示范（含节拍器）");
        var practice = Ui.Btn("跟练", "secondary", "guitar", () => OpenPractice(lick), automationId: "lick-practice");
        AutomationProperties.SetName(practice, "跟练");
        AutomationProperties.SetHelpText(practice, $"进入《{lick.Title}》的跟练页面");
        var transpose = Ui.Btn("转调练习", "ghost", "rotate", () => OpenTranspose(lick), automationId: "lick-transpose");
        AutomationProperties.SetName(transpose, "转调练习");
        AutomationProperties.SetHelpText(transpose, $"把《{lick.Title}》换一个调来练");

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8, Margin = new Thickness(0, 14, 0, 0) };
        actions.Children.Add(play);
        actions.Children.Add(practice);
        actions.Children.Add(transpose);
        content.Children.Add(actions);

        var card = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(PreviewPadding),
            BoxShadow = BoxShadows.Parse("0 8 26 0 #0D183B2D"),
            Child = content,
        };
        AutomationProperties.SetAutomationId(card, "licks-preview");
        AutomationProperties.SetName(card, $"当前乐句：{lick.Title}");
        return card;
    }

    private static Control Fact(string icon, string text) => Ui.HStack(
        5,
        new IconControl(icon, 13, Palette.MutedLight),
        Ui.T(text, 10.5, Palette.InkSoft, FontWeight.Bold, wrap: false));

    /// <summary>Fret span actually used by the phrase, computed from its notes.</summary>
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

    // ------------------------------------------------------------------
    //  Empty state (defensive: every style currently ships two licks)
    // ------------------------------------------------------------------

    private Control BuildEmptyState()
    {
        var reset = Ui.Btn("查看全部乐句", "primary", "rotate", () => SelectFilter(null), automationId: "lick-empty-reset");
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        var card = Ui.Card(
            Ui.VStack(8,
                Ui.Display("这个风格还没有乐句", 24, lineHeight: 29),
                Ui.T("换一个风格看看，或者回到全部乐句。", 11.5, Palette.Muted, lineHeight: 1.7),
                reset),
            padding: 24,
            radius: 24);
        AutomationProperties.SetAutomationId(card, "licks-empty");
        return card;
    }
}
