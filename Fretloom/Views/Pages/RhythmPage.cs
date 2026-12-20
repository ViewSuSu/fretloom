using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core.Audio;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// Rhythm studio: a stopwatch-driven metronome over the synth's one-bar loop.
/// Code-built Avalonia port of the prototype's <c>Rhythm.tsx</c> (no XAML, no React).
/// Space toggles the metronome when focus is not on an interactive control.
/// </summary>
public sealed class RhythmPage : UserControl
{
    private const int MinBpm = 40;
    private const int MaxBpm = 220;
    private const int DefaultBpm = 80;
    private const int RecordMinSeconds = 5;

    // ------------------------------------------------------------------
    //  Static tables
    // ------------------------------------------------------------------

    private sealed record SignatureInfo(string Id, int Beats, int[] Accents, string Cn);

    private sealed record SubdivisionInfo(int Value, string Label, string Hint);

    private static readonly SignatureInfo[] Signatures =
    [
        new("4/4", 4, [0], "四四拍"),
        new("3/4", 3, [0], "四三拍"),
        new("6/8", 6, [0, 3], "八六拍"),
        new("2/4", 2, [0], "四二拍"),
    ];

    private static readonly SubdivisionInfo[] Subdivisions =
    [
        new(1, "四分", "每拍 1 下"),
        new(2, "八分", "每拍 2 下"),
        new(3, "三连音", "每拍 3 下"),
        new(4, "十六分", "每拍 4 下"),
    ];

    private static readonly (int Bpm, string Label)[] Presets =
    [
        (60, "慢练"),
        (80, "稳态"),
        (100, "流畅"),
    ];

    private static readonly (int Max, string En, string Cn, string Note)[] TempoMarks =
    [
        (59, "Largo", "广板", "很慢，像呼吸一样舒展"),
        (79, "Andante", "行板", "散步的速度，适合打磨细节"),
        (107, "Moderato", "中板", "从容的中速，稳住每一拍"),
        (139, "Allegro", "快板", "轻快流动，但别丢了松弛"),
        (220, "Presto", "急板", "很快，先站稳再加速"),
    ];

    // ------------------------------------------------------------------
    //  Runtime state
    // ------------------------------------------------------------------

    private readonly AppServices _services;
    private int _bpm = DefaultBpm;
    private int _signatureIndex;
    private int _subdivision = 1;
    private bool _accentEnabled = true;
    private bool _isRunning;
    private int _currentBeat = -1;
    private int _currentSub = -1;
    private int _bar = 1;
    private int _elapsedSeconds;
    private bool _lastRecorded;
    private bool _syncingBpm;

    private readonly List<long> _tapTicks = [];
    private readonly Stopwatch _sessionClock = new();
    private readonly Stopwatch _beatClock = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly DispatcherTimer _tapTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    // ------------------------------------------------------------------
    //  Control references
    // ------------------------------------------------------------------

    private sealed class SegRefs
    {
        public required Button Button { get; init; }
        public required TextBlock Main { get; init; }
        public required TextBlock Sub { get; init; }
        public required int Value { get; init; }
    }

    private sealed class BeatDotRefs
    {
        public required int Index { get; init; }
        public required bool Accent { get; init; }
        public required Border Circle { get; init; }
        public required TextBlock Number { get; init; }
    }

    private sealed class PresetRefs
    {
        public required int Bpm { get; init; }
        public required Button Button { get; init; }
        public required TextBlock Label { get; init; }
    }

    private readonly List<SegRefs> _signatureRefs = [];
    private readonly List<SegRefs> _subdivisionRefs = [];
    private readonly List<BeatDotRefs> _beatDots = [];
    private readonly List<Border> _subDots = [];
    private readonly List<PresetRefs> _presetRefs = [];

    private TextBlock _statsText = null!;
    private Border _statusPill = null!;
    private Border _statusDot = null!;
    private TextBlock _statusText = null!;

    private TextBlock _bpmNumber = null!;
    private TextBlock _tempoEn = null!;
    private TextBlock _tempoCn = null!;
    private TextBlock _tempoNote = null!;
    private Slider _slider = null!;
    private Button _minusButton = null!;
    private Button _plusButton = null!;
    private TextBlock _unitNoteText = null!;
    private TextBlock _tapHint = null!;

    private TextBlock _barText = null!;
    private TextBlock _readout = null!;
    private StackPanel _beatsPanel = null!;
    private StackPanel _subPulsePanel = null!;
    private TextBlock _accentHint = null!;

    private Button _accentButton = null!;
    private Border _accentTrack = null!;
    private Border _accentThumb = null!;
    private TextBlock _accentStateText = null!;

    private Button _startButton = null!;
    private IconControl _startIcon = null!;
    private TextBlock _startLabel = null!;
    private TextBlock _timerValue = null!;
    private TextBlock _timerNote = null!;

    public RhythmPage(AppServices services)
    {
        _services = services;
        Focusable = true;
        AutomationProperties.SetAutomationId(this, "rhythm-page");

        _timer.Tick += (_, _) => OnTick();
        _tapTimer.Tick += (_, _) => ResetTap();

        Content = BuildRoot();
        RefreshAll();
    }

    private SignatureInfo CurrentSignature => Signatures[_signatureIndex];

    // ------------------------------------------------------------------
    //  Page scaffold
    // ------------------------------------------------------------------

    private Control BuildRoot()
    {
        var header = Ui.PageTitle(
            "节奏工坊 · RHYTHM STUDIO",
            "先让身体，稳稳地落在拍子上。",
            "打开节拍器，选一个舒服的速度。慢一点没关系，稳才是快。");

        // A single quiet stats line replaces the old archive cards.
        _statsText = Ui.T("最佳 — · 已练 0 次", 10.5, Palette.Muted, wrap: false);
        _statsText.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(_statsText, "rhythm-stats");
        var trophy = new IconControl("trophy", 11, Palette.AmberDeep) { VerticalAlignment = VerticalAlignment.Center };
        var statsRow = Ui.HStack(6, trophy, _statsText);
        statsRow.HorizontalAlignment = HorizontalAlignment.Left;

        // One centered column: header, the compact stats line and the metronome card.
        // MainView supplies the surrounding ScrollViewer.
        return new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 14,
            MaxWidth = 880,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Children =
            {
                header,
                statsRow,
                BuildMetronomeCard(),
            },
        };
    }

    private static IBrush DarkBrush() => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#1D4535"), 0),
            new GradientStop(Color.Parse("#143226"), 0.62),
            new GradientStop(Color.Parse("#0F291E"), 1),
        },
    };

    private static Border Keycap(string text) => new()
    {
        Background = Palette.Brush(Palette.PaperDeep),
        BorderBrush = Palette.Brush(Palette.Line),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(6, 1, 6, 2),
        Child = Ui.T(text, 8.5, Palette.InkSoft, FontWeight.Bold, wrap: false),
        VerticalAlignment = VerticalAlignment.Center,
    };

    // ------------------------------------------------------------------
    //  Metronome card
    // ------------------------------------------------------------------

    private Control BuildMetronomeCard()
    {
        // Card header: title + running status.
        var headCopy = Ui.Display("节拍器", 24, lineHeight: 1.15);
        headCopy.VerticalAlignment = VerticalAlignment.Center;
        _statusDot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = Palette.Brush(Palette.MutedLight),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _statusText = Ui.T("已停止", 10, Palette.Muted, FontWeight.Bold, wrap: false);
        _statusPill = new Border
        {
            Background = Palette.Brush(Palette.PaperDeep),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(6, _statusDot, _statusText),
        };
        AutomationProperties.SetAutomationId(_statusPill, "rhythm-status");
        var cardHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(headCopy, 0);
        Grid.SetColumn(_statusPill, 1);
        cardHead.Children.Add(headCopy);
        cardHead.Children.Add(_statusPill);

        // ---- Tempo panel (dark) -----------------------------------------
        var tempo = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        tempo.Children.Add(Ui.T("速度 · TEMPO", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false, letterSpacing: 1.2));

        _bpmNumber = Ui.Display(_bpm.ToString(), 74, Palette.Cream, lineHeight: 1);
        AutomationProperties.SetAutomationId(_bpmNumber, "rhythm-bpm");
        var bpmUnit = Ui.T("BPM", 10.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false, letterSpacing: 0.8);
        bpmUnit.VerticalAlignment = VerticalAlignment.Bottom;
        bpmUnit.Margin = new Thickness(0, 0, 0, 8);
        var bpmStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        bpmStack.Children.Add(_bpmNumber);
        bpmStack.Children.Add(bpmUnit);

        _minusButton = Ui.IconBtn("minus", () => SetBpm(_bpm - 1), "降低 1 BPM", "onDark", 38, automationId: "rhythm-bpm-down");
        _plusButton = Ui.IconBtn("plus", () => SetBpm(_bpm + 1), "提高 1 BPM", "onDark", 38, automationId: "rhythm-bpm-up");
        _minusButton.VerticalAlignment = VerticalAlignment.Center;
        _plusButton.VerticalAlignment = VerticalAlignment.Center;
        var bpmRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(_minusButton, 0);
        Grid.SetColumn(bpmStack, 1);
        Grid.SetColumn(_plusButton, 2);
        bpmRow.Children.Add(_minusButton);
        bpmRow.Children.Add(bpmStack);
        bpmRow.Children.Add(_plusButton);
        tempo.Children.Add(bpmRow);

        _tempoEn = Ui.Display("Moderato", 20, Palette.Amber, italic: true, lineHeight: 1.1);
        AutomationProperties.SetAutomationId(_tempoEn, "rhythm-tempo-en");
        _tempoCn = Ui.T("中板", 12, Palette.Cream, FontWeight.Bold, wrap: false);
        AutomationProperties.SetAutomationId(_tempoCn, "rhythm-tempo-cn");
        var markRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        markRow.Children.Add(_tempoEn);
        markRow.Children.Add(_tempoCn);
        tempo.Children.Add(markRow);
        _tempoNote = Ui.T("从容的中速，稳住每一拍", 10, Palette.OnDarkMuted, lineHeight: 1.5);
        tempo.Children.Add(_tempoNote);

        _slider = new Slider
        {
            Minimum = MinBpm,
            Maximum = MaxBpm,
            Value = _bpm,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Foreground = Palette.Brush(Palette.Amber),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 2, 0, 0),
        };
        AutomationProperties.SetName(_slider, "速度（BPM）");
        AutomationProperties.SetAutomationId(_slider, "rhythm-bpm-slider");
        _slider.ValueChanged += (_, e) =>
        {
            if (_syncingBpm) return;
            SetBpm((int)Math.Round(e.NewValue), fromSlider: true);
        };
        tempo.Children.Add(_slider);

        var scale = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*") };
        var scaleLabels = new[] { "40", "80", "120", "160", "220" };
        for (var i = 0; i < scaleLabels.Length; i += 1)
        {
            var alignment = i == 0 ? TextAlignment.Left : i == scaleLabels.Length - 1 ? TextAlignment.Right : TextAlignment.Center;
            var label = Ui.T(scaleLabels[i], 8.5, Palette.OnDarkFaint, FontWeight.Bold, wrap: false, alignment: alignment);
            Grid.SetColumn(label, i);
            scale.Children.Add(label);
        }
        tempo.Children.Add(scale);

        _unitNoteText = Ui.T("4/4 · 四分音符 = BPM", 10, Palette.Amber, FontWeight.Bold, wrap: false);
        AutomationProperties.SetAutomationId(_unitNoteText, "rhythm-unit-note");
        var unitBadge = new Border
        {
            Background = Palette.Brush("#1FE8914A"),
            BorderBrush = Palette.Brush("#44E8914A"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _unitNoteText,
        };
        tempo.Children.Add(unitBadge);
        tempo.Children.Add(BuildTempoPresets());

        var tapButton = Ui.Btn("Tap 测速", "onDark", "activity", onClick: HandleTap, automationId: "rhythm-tap");
        AutomationProperties.SetName(tapButton, "Tap tempo，连续点按测速度");
        _tapHint = Ui.T("连续点按 2 次以上，测出你的速度", 10, Palette.OnDarkMuted, lineHeight: 1.5);
        AutomationProperties.SetAutomationId(_tapHint, "rhythm-tap-hint");
        _tapHint.VerticalAlignment = VerticalAlignment.Center;
        var tapRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        Grid.SetColumn(tapButton, 0);
        Grid.SetColumn(_tapHint, 1);
        tapRow.Children.Add(tapButton);
        tapRow.Children.Add(_tapHint);
        tempo.Children.Add(tapRow);

        var tempoPanel = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16, 13, 16, 14),
            Background = DarkBrush(),
            BorderBrush = Palette.Brush("#22F7F2E7"),
            BorderThickness = new Thickness(1),
            Child = tempo,
        };

        // ---- Pulse rail --------------------------------------------------
        _barText = Ui.T("第 1 小节", 10, Palette.AmberInk, FontWeight.Bold, wrap: false);
        AutomationProperties.SetAutomationId(_barText, "rhythm-bar");
        var barChip = new Border
        {
            Background = Palette.Brush(Palette.AmberSoft),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            Child = _barText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _readout = Ui.T("等待开始", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false);
        AutomationProperties.SetAutomationId(_readout, "rhythm-readout");
        var pulseHead = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        var pulseEyebrow = Ui.Eyebrow("Pulse · 拍点", plain: true);
        Grid.SetColumn(pulseEyebrow, 0);
        Grid.SetColumn(barChip, 2);
        Grid.SetColumn(_readout, 3);
        pulseHead.Children.Add(pulseEyebrow);
        pulseHead.Children.Add(barChip);
        pulseHead.Children.Add(_readout);

        _beatsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0),
        };
        AutomationProperties.SetAutomationId(_beatsPanel, "rhythm-beats");
        _subPulsePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsVisible = false,
        };
        AutomationProperties.SetAutomationId(_subPulsePanel, "rhythm-subpulse");
        _accentHint = Ui.T("重音落在第 1 拍", 9.5, Palette.Muted, lineHeight: 1.5, alignment: TextAlignment.Center);
        AutomationProperties.SetAutomationId(_accentHint, "rhythm-accent-hint");

        var pulseContent = Ui.VStack(8, pulseHead, _beatsPanel, _subPulsePanel, _accentHint);
        var pulsePanel = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(12, 11),
            Child = pulseContent,
        };

        // ---- Time signature + subdivision --------------------------------
        var controls = new AdaptiveGrid
        {
            MinItemWidth = 250,
            MaxColumns = 2,
            ColumnSpacing = 16,
            RowSpacing = 12,
        };
        controls.Children.Add(BuildSignatureControl());
        controls.Children.Add(BuildSubdivisionControl());

        // ---- Accent switch row -------------------------------------------
        _accentTrack = new Border
        {
            Width = 34,
            Height = 19,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush(Palette.Forest),
            Child = _accentThumb = new Border
            {
                Width = 13,
                Height = 13,
                CornerRadius = new CornerRadius(7),
                Background = Palette.Brush(Palette.Amber),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(3, 0),
            },
        };
        _accentStateText = Ui.T("开", 9.5, Palette.Muted, FontWeight.Bold, wrap: false);
        _accentButton = new Button
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.LineStrong),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 6, 11, 6),
            Content = Ui.HStack(7, _accentTrack, Ui.T("重音强调", 11.5, Palette.InkSoft, FontWeight.Bold, wrap: false), _accentStateText),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetName(_accentButton, "重音强调开关");
        AutomationProperties.SetAutomationId(_accentButton, "rhythm-accent");
        _accentButton.Click += (_, _) => ToggleAccent();

        var accentNote = Ui.T("重拍更高、更响", 10, Palette.Muted, wrap: false);
        accentNote.VerticalAlignment = VerticalAlignment.Center;
        var accentRow = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 6 };
        accentRow.Children.Add(_accentButton);
        accentRow.Children.Add(accentNote);

        // ---- Transport ---------------------------------------------------
        _startIcon = new IconControl("play", 16, Palette.Forest, true);
        _startLabel = Ui.T("开始节拍", 14, Palette.Forest, FontWeight.Bold, wrap: false);
        _startButton = new Button
        {
            Content = Ui.HStack(8, _startIcon, _startLabel),
            Background = Palette.Brush(Palette.Amber),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(99),
            MinHeight = 52,
            MinWidth = 168,
            Padding = new Thickness(20, 12),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(_startButton, "rhythm-start");
        AutomationProperties.SetName(_startButton, "开始节拍器");
        _startButton.Click += (_, _) => ToggleMetronome();
        _startButton.PointerEntered += (_, _) => _startButton.Background = Palette.Brush(_isRunning ? Palette.Forest2 : "#F0A15D");
        _startButton.PointerExited += (_, _) => _startButton.Background = Palette.Brush(_isRunning ? Palette.Forest : Palette.Amber);

        var kbdHint = Ui.HStack(6, Keycap("Space"), Ui.T("开始 / 停止", 9.5, Palette.Muted, wrap: false));
        var transportLeft = Ui.VStack(7, _startButton, kbdHint);
        transportLeft.HorizontalAlignment = HorizontalAlignment.Left;

        _timerValue = Ui.Display("00:00", 28, Palette.Ink, lineHeight: 1.05);
        AutomationProperties.SetAutomationId(_timerValue, "rhythm-elapsed");
        _timerNote = Ui.T("满 5 秒自动记入档案", 9.5, Palette.Muted, wrap: false);
        AutomationProperties.SetAutomationId(_timerNote, "rhythm-elapsed-note");
        var timerBlock = Ui.VStack(2,
            Ui.HStack(5, new IconControl("clock", 12, Palette.Muted), Ui.T("本次练习", 10, Palette.Muted, FontWeight.Bold, wrap: false)),
            _timerValue,
            _timerNote);
        timerBlock.HorizontalAlignment = HorizontalAlignment.Right;
        timerBlock.VerticalAlignment = VerticalAlignment.Center;

        var transport = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(transportLeft, 0);
        Grid.SetColumn(timerBlock, 1);
        transport.Children.Add(transportLeft);
        transport.Children.Add(timerBlock);

        var root = Ui.VStack(13, cardHead, tempoPanel, pulsePanel, controls, accentRow, Ui.Divider(1, 0), transport);
        var card = Ui.Card(root, padding: 18, radius: 22, shadow: true);
        AutomationProperties.SetAutomationId(card, "rhythm-metronome");
        return card;
    }

    /// <summary>The three common tempos as quiet chips inside the tempo panel.</summary>
    private Control BuildTempoPresets()
    {
        var row = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        var caption = Ui.T("常用", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.Margin = new Thickness(0, 0, 2, 0);
        row.Children.Add(caption);

        foreach (var preset in Presets)
        {
            var bpm = preset.Bpm;
            var label = Ui.T($"{bpm} · {preset.Label}", 10, Palette.OnDarkMuted, FontWeight.Bold, wrap: false);
            var button = new Button
            {
                Background = Palette.Brush("#1FF7F2E7"),
                BorderBrush = Palette.Brush("#33F7F2E7"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(10, 3),
                MinHeight = 26,
                Content = label,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand),
                Focusable = true,
            };
            AutomationProperties.SetName(button, $"速度预设 {bpm} BPM，{preset.Label}");
            AutomationProperties.SetAutomationId(button, $"rhythm-preset-{bpm}");
            button.Click += (_, _) => SetBpm(bpm);
            button.PointerEntered += (_, _) =>
            {
                if (bpm != _bpm) button.Background = Palette.Brush("#33F7F2E7");
            };
            button.PointerExited += (_, _) => RefreshPresets();
            _presetRefs.Add(new PresetRefs { Bpm = bpm, Button = button, Label = label });
            row.Children.Add(button);
        }
        return row;
    }

    private Control BuildSignatureControl()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 2 };
        for (var i = 0; i < Signatures.Length; i += 1)
        {
            var signature = Signatures[i];
            var index = i;
            var (button, main, sub) = CreateSegButton(
                signature.Id,
                signature.Cn,
                $"拍号 {signature.Id}，{signature.Cn}",
                () => SetSignature(index),
                $"rhythm-ts-{signature.Id.Replace('/', '-')}");
            _signatureRefs.Add(new SegRefs { Button = button, Main = main, Sub = sub, Value = i });
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        var wrap = new Border
        {
            Background = Palette.Brush(Palette.PaperDeep),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(4),
            Child = grid,
        };
        return Ui.VStack(6, ControlHead("拍号", "Time Signature"), wrap);
    }

    private Control BuildSubdivisionControl()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 2 };
        for (var i = 0; i < Subdivisions.Length; i += 1)
        {
            var item = Subdivisions[i];
            var value = item.Value;
            var (button, main, sub) = CreateSegButton(
                item.Label,
                item.Hint,
                $"细分 {item.Label}，{item.Hint}",
                () => SetSubdivision(value),
                $"rhythm-subdivision-{value}");
            _subdivisionRefs.Add(new SegRefs { Button = button, Main = main, Sub = sub, Value = value });
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        var wrap = new Border
        {
            Background = Palette.Brush(Palette.PaperDeep),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(4),
            Child = grid,
        };
        return Ui.VStack(6, ControlHead("细分", "Subdivision"), wrap);
    }

    private static Control ControlHead(string label, string note)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var left = Ui.T(label, 10.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.8);
        var right = Ui.T(note, 9, Palette.MutedLight, FontWeight.SemiBold, wrap: false, letterSpacing: 0.3);
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        row.Children.Add(left);
        row.Children.Add(right);
        return row;
    }

    private static (Button Button, TextBlock Main, TextBlock Sub) CreateSegButton(
        string main,
        string sub,
        string ariaName,
        Action onClick,
        string automationId)
    {
        var mainText = Ui.T(main, 12.5, Palette.InkSoft, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center);
        var subText = Ui.T(sub, 9, Palette.MutedLight, wrap: false, alignment: TextAlignment.Center);
        var content = Ui.VStack(1, mainText, subText);
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(4, 7),
            MinHeight = 48,
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetName(button, ariaName);
        AutomationProperties.SetAutomationId(button, automationId);
        button.Click += (_, _) => onClick();
        return (button, mainText, subText);
    }

    private static void ApplySegState(SegRefs seg, bool active)
    {
        seg.Button.Background = Palette.Brush(active ? Palette.Forest : Palette.Transparent);
        seg.Main.Foreground = Palette.Brush(active ? Palette.Cream : Palette.InkSoft);
        seg.Sub.Foreground = Palette.Brush(active ? "#B8F7F2E7" : Palette.Muted);
    }

    // ------------------------------------------------------------------
    //  Refresh helpers
    // ------------------------------------------------------------------

    private void RefreshAll()
    {
        RefreshBpm();
        RefreshSignature();
        RefreshSubdivision();
        RefreshAccent();
        RefreshPulse();
        RefreshTransport();
        RefreshTimer();
        RefreshPresets();
        RefreshStats();
    }

    private void SyncSlider()
    {
        _syncingBpm = true;
        _slider.Value = _bpm;
        _syncingBpm = false;
    }

    private void RefreshBpm()
    {
        _bpmNumber.Text = _bpm.ToString();
        var mark = TempoMarks.First(entry => _bpm <= entry.Max);
        _tempoEn.Text = mark.En;
        _tempoCn.Text = mark.Cn;
        _tempoNote.Text = mark.Note;
        _minusButton.IsEnabled = _bpm > MinBpm;
        _minusButton.Opacity = _bpm > MinBpm ? 1 : 0.45;
        _plusButton.IsEnabled = _bpm < MaxBpm;
        _plusButton.Opacity = _bpm < MaxBpm ? 1 : 0.45;
        SyncSlider();
    }

    private void RefreshSignature()
    {
        foreach (var seg in _signatureRefs) ApplySegState(seg, seg.Value == _signatureIndex);
        var signature = CurrentSignature;
        _unitNoteText.Text = signature.Id == "6/8"
            ? "6/8 · 八分音符 = BPM"
            : $"{signature.Id} · 四分音符 = BPM";
        RefreshBeatDots();
        RefreshPulse();
        RefreshAccentHint();
    }

    private void RefreshSubdivision()
    {
        foreach (var seg in _subdivisionRefs) ApplySegState(seg, seg.Value == _subdivision);
        RefreshSubDots();
        RefreshPulse();
        RefreshAccentHint();
    }

    private void RefreshAccent()
    {
        _accentTrack.Background = Palette.Brush(_accentEnabled ? Palette.Forest : Palette.LineStrong);
        _accentThumb.Background = Palette.Brush(_accentEnabled ? Palette.Amber : Palette.SurfaceStrong);
        _accentThumb.HorizontalAlignment = _accentEnabled ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        _accentStateText.Text = _accentEnabled ? "开" : "关";
        _accentButton.Background = Palette.Brush(_accentEnabled ? Palette.SurfaceStrong : Palette.Surface);
        _accentButton.BorderBrush = Palette.Brush(_accentEnabled ? Palette.LineStrong : Palette.Line);
    }

    private void RefreshAccentHint()
    {
        var signature = CurrentSignature;
        if (!_accentEnabled)
        {
            _accentHint.Text = "重音强调已关闭，所有拍点使用同一种音色";
            return;
        }
        var beats = string.Join("、", signature.Accents.Select(index => index + 1));
        _accentHint.Text = signature.Id == "6/8"
            ? $"重音落在第 {beats} 拍（听成 2 组 × 3：强 · 弱 · 弱 | 次强 · 弱 · 弱）"
            : $"重音落在第 {beats} 拍";
    }

    private void RefreshBeatDots()
    {
        _beatsPanel.Children.Clear();
        _beatDots.Clear();
        var signature = CurrentSignature;
        for (var i = 0; i < signature.Beats; i += 1)
        {
            var accent = _accentEnabled && signature.Accents.Contains(i);
            var number = Ui.T((i + 1).ToString(), 12.5, Palette.Muted, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center);
            var circle = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(19),
                BorderThickness = new Thickness(1),
                Background = Palette.Brush(Palette.SurfaceStrong),
                BorderBrush = Palette.Brush(Palette.Line),
                Child = number,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var item = new Border
            {
                Child = circle,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = signature.Id == "6/8" && i == 3 ? new Thickness(8, 0, 0, 0) : new Thickness(0),
            };
            _beatDots.Add(new BeatDotRefs { Index = i, Accent = accent, Circle = circle, Number = number });
            _beatsPanel.Children.Add(item);
        }
        UpdateBeatColors();
    }

    private void UpdateBeatColors()
    {
        foreach (var dot in _beatDots)
        {
            var active = dot.Index == _currentBeat;
            if (active)
            {
                dot.Circle.Background = Palette.Brush(dot.Accent ? Palette.Amber : Palette.Forest);
                dot.Circle.BorderBrush = Palette.Brush(dot.Accent ? Palette.Amber : Palette.Forest);
                dot.Number.Foreground = Palette.Brush(dot.Accent ? Palette.Forest : Palette.Cream);
            }
            else if (dot.Accent)
            {
                dot.Circle.Background = Palette.Brush(Palette.AmberSoft);
                dot.Circle.BorderBrush = Palette.Brush(Palette.Amber);
                dot.Number.Foreground = Palette.Brush(Palette.AmberInk);
            }
            else
            {
                dot.Circle.Background = Palette.Brush(Palette.SurfaceStrong);
                dot.Circle.BorderBrush = Palette.Brush(Palette.Line);
                dot.Number.Foreground = Palette.Brush(Palette.Muted);
            }
        }
    }

    private void RefreshSubDots()
    {
        _subDots.Clear();
        _subPulsePanel.Children.Clear();
        if (_subdivision <= 1)
        {
            _subPulsePanel.IsVisible = false;
            return;
        }
        _subPulsePanel.IsVisible = true;
        var label = Ui.T("子拍", 9, Palette.Muted, FontWeight.Bold, wrap: false);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0, 0, 2, 0);
        _subPulsePanel.Children.Add(label);
        for (var i = 0; i < _subdivision; i += 1)
        {
            var dot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = Palette.Brush(Palette.PaperDeep),
                VerticalAlignment = VerticalAlignment.Center,
            };
            _subDots.Add(dot);
            _subPulsePanel.Children.Add(dot);
        }
        UpdateSubColors();
    }

    private void UpdateSubColors()
    {
        for (var i = 0; i < _subDots.Count; i += 1)
        {
            var on = _isRunning && _currentBeat >= 0 && i == _currentSub;
            _subDots[i].Background = Palette.Brush(on ? Palette.Amber : Palette.PaperDeep);
            _subDots[i].Width = on ? 9 : 7;
            _subDots[i].Height = on ? 9 : 7;
            _subDots[i].CornerRadius = new CornerRadius(on ? 5 : 4);
        }
    }

    private void ApplyBeat(int beat, int sub, int bar)
    {
        _currentBeat = beat;
        _currentSub = sub;
        _bar = bar;
        UpdateBeatColors();
        UpdateSubColors();
        _barText.Text = $"第 {bar} 小节";
        if (beat < 0)
        {
            _readout.Text = _isRunning ? "准备…" : "等待开始";
        }
        else if (_subdivision > 1 && sub >= 0)
        {
            _readout.Text = $"第 {beat + 1} 拍 · 子拍 {sub + 1}/{_subdivision}";
        }
        else
        {
            _readout.Text = $"第 {beat + 1} 拍";
        }
    }

    private void RefreshPulse()
    {
        ApplyBeat(_currentBeat, _currentSub, _bar);
    }

    private void RefreshTransport()
    {
        _statusText.Text = _isRunning ? "正在打拍" : "已停止";
        _statusText.Foreground = Palette.Brush(_isRunning ? Palette.AmberInk : Palette.Muted);
        _statusDot.Background = Palette.Brush(_isRunning ? Palette.Amber : Palette.MutedLight);
        _statusPill.Background = Palette.Brush(_isRunning ? Palette.AmberSoft : Palette.PaperDeep);

        if (_isRunning)
        {
            _startButton.Background = Palette.Brush(Palette.Forest);
            _startIcon.IconName = "square";
            _startIcon.Color = Palette.Amber;
            _startIcon.Filled = true;
            _startLabel.Text = "停止";
            _startLabel.Foreground = Palette.Brush(Palette.Cream);
            AutomationProperties.SetName(_startButton, "停止节拍器");
        }
        else
        {
            _startButton.Background = Palette.Brush(Palette.Amber);
            _startIcon.IconName = "play";
            _startIcon.Color = Palette.Forest;
            _startIcon.Filled = true;
            _startLabel.Text = "开始节拍";
            _startLabel.Foreground = Palette.Brush(Palette.Forest);
            AutomationProperties.SetName(_startButton, "开始节拍器");
        }
        _startIcon.InvalidateVisual();
    }

    private void RefreshTimer()
    {
        _timerValue.Text = FormatClock(_elapsedSeconds);
        if (_isRunning)
            _timerNote.Text = _elapsedSeconds >= RecordMinSeconds ? "停止后自动记入档案" : "满 5 秒后停止即记录";
        else if (_lastRecorded)
            _timerNote.Text = "本次练习已记入档案";
        else if (_elapsedSeconds > 0)
            _timerNote.Text = "未满 5 秒，未记录";
        else
            _timerNote.Text = "满 5 秒自动记入档案";
    }

    private void RefreshPresets()
    {
        foreach (var preset in _presetRefs)
        {
            var active = preset.Bpm == _bpm;
            preset.Button.Background = Palette.Brush(active ? Palette.Amber : "#1FF7F2E7");
            preset.Button.BorderBrush = Palette.Brush(active ? Palette.Amber : "#33F7F2E7");
            preset.Label.Foreground = Palette.Brush(active ? Palette.Forest : Palette.OnDarkMuted);
        }
    }

    private void RefreshStats()
    {
        var rhythm = _services.State.RhythmProgress;
        _statsText.Text = $"最佳 {(rhythm.BestBpm > 0 ? $"{rhythm.BestBpm} BPM" : "—")} · 已练 {rhythm.Sessions} 次";
    }

    private static string FormatClock(int seconds)
    {
        var safe = Math.Max(0, seconds);
        return $"{safe / 60:00}:{safe % 60:00}";
    }

    private static string MinutesText(int seconds)
    {
        var minutes = seconds / 60.0;
        var rounded = seconds < 60 ? Math.Max(0.1, Math.Round(minutes, 1)) : Math.Round(minutes, 1);
        return rounded.ToString("0.#", CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------
    //  Controls: BPM / signature / subdivision / accent
    // ------------------------------------------------------------------

    private void SetBpm(int value, bool fromSlider = false)
    {
        var next = Math.Clamp(value, MinBpm, MaxBpm);
        if (next == _bpm)
        {
            if (!fromSlider) SyncSlider();
            RefreshBpm();
            return;
        }
        _bpm = next;
        if (!fromSlider) SyncSlider();
        if (_isRunning) RestartLoop();
        RefreshBpm();
        RefreshPresets();
    }

    private void SetSignature(int index)
    {
        var next = Math.Clamp(index, 0, Signatures.Length - 1);
        if (next == _signatureIndex) return;
        _signatureIndex = next;
        if (_isRunning) RestartLoop();
        RefreshSignature();
    }

    private void SetSubdivision(int value)
    {
        var next = Math.Clamp(value, 1, 4);
        if (next == _subdivision) return;
        _subdivision = next;
        if (_isRunning) RestartLoop();
        RefreshSubdivision();
    }

    private void ToggleAccent()
    {
        _accentEnabled = !_accentEnabled;
        if (_isRunning) RestartLoop();
        RefreshAccent();
        RefreshBeatDots();
        RefreshPulse();
        RefreshAccentHint();
    }

    // ------------------------------------------------------------------
    //  Tap tempo
    // ------------------------------------------------------------------

    private void HandleTap()
    {
        var now = Environment.TickCount64;
        if (_tapTicks.Count > 0 && now - _tapTicks[^1] > 2000) _tapTicks.Clear();
        _tapTicks.Add(now);
        if (_tapTicks.Count > 5) _tapTicks.RemoveRange(0, _tapTicks.Count - 5);

        _tapTimer.Stop();
        _tapTimer.Start();

        if (_tapTicks.Count >= 2)
        {
            double total = 0;
            for (var i = 1; i < _tapTicks.Count; i += 1) total += _tapTicks[i] - _tapTicks[i - 1];
            var average = total / (_tapTicks.Count - 1);
            var raw = (int)Math.Round(60000.0 / Math.Max(1, average));
            var clamped = Math.Clamp(raw, MinBpm, MaxBpm);
            SetBpm(clamped);
            var intervals = Math.Min(_tapTicks.Count - 1, 4);
            _tapHint.Text = $"≈ {clamped} BPM · 取最近 {intervals} 个间隔平均" +
                            (raw != clamped ? $"（原始 {raw}，已限制在 {MinBpm}–{MaxBpm}）" : string.Empty);
        }
        else
        {
            _tapHint.Text = "再点一下，马上算出 BPM";
        }
    }

    private void ResetTap()
    {
        _tapTimer.Stop();
        _tapTicks.Clear();
        _tapHint.Text = "连续点按 2 次以上，测出你的速度";
    }

    // ------------------------------------------------------------------
    //  Metronome transport
    // ------------------------------------------------------------------

    private AudioClip BuildMetronomeClip()
    {
        var signature = CurrentSignature;
        var accents = _accentEnabled ? signature.Accents : Array.Empty<int>();
        return _services.Synth.RenderMetronomeBar(signature.Beats, _subdivision, _bpm, accents);
    }

    private void StartMetronome()
    {
        if (_isRunning) return;
        _services.StopAudio();

        _lastRecorded = false;
        _elapsedSeconds = 0;
        _currentBeat = -1;
        _currentSub = -1;
        _bar = 1;

        var clip = BuildMetronomeClip();
        _sessionClock.Restart();
        _beatClock.Restart();
        _isRunning = true;
        _services.PlayClip(clip, loop: true);
        _timer.Start();
        ApplyBeat(0, 0, 1);
        RefreshTransport();
        RefreshTimer();
    }

    private void StopMetronome()
    {
        if (!_isRunning) return;
        _timer.Stop();
        _services.StopAudio();
        _beatClock.Stop();
        _sessionClock.Stop();
        _isRunning = false;

        var seconds = Math.Max(0, (int)Math.Round(_sessionClock.Elapsed.TotalSeconds));
        _elapsedSeconds = seconds;
        _lastRecorded = false;
        ApplyBeat(-1, -1, 1);

        if (seconds >= RecordMinSeconds)
        {
            var session = _services.Store.RecordRhythm(seconds, _bpm);
            if (session is not null)
            {
                _lastRecorded = true;
                _services.Toast($"已记录 {MinutesText(seconds)} 分钟节奏练习");
            }
        }

        RefreshTransport();
        RefreshTimer();
        RefreshStats();
    }

    private void ToggleMetronome()
    {
        if (_isRunning) StopMetronome();
        else StartMetronome();
    }

    /// <summary>Stop the old loop and start the new one from beat 1 without losing practice time.</summary>
    private void RestartLoop()
    {
        if (!_isRunning) return;
        _services.StopAudio();
        var clip = BuildMetronomeClip();
        _services.PlayClip(clip, loop: true);
        _beatClock.Restart();
        ApplyBeat(0, 0, 1);
    }

    private void OnTick()
    {
        if (!_isRunning) return;
        var signature = CurrentSignature;
        var beatSeconds = 60.0 / _bpm;
        var position = _beatClock.Elapsed.TotalSeconds / beatSeconds;
        var beat = ((int)Math.Floor(position)) % signature.Beats;
        var sub = Math.Clamp((int)Math.Floor((position - Math.Floor(position)) * _subdivision), 0, _subdivision - 1);
        var bar = (int)Math.Floor(position / signature.Beats) + 1;
        if (beat != _currentBeat || sub != _currentSub || bar != _bar) ApplyBeat(beat, sub, bar);

        var elapsed = (int)Math.Floor(_sessionClock.Elapsed.TotalSeconds);
        if (elapsed != _elapsedSeconds)
        {
            _elapsedSeconds = elapsed;
            RefreshTimer();
        }
    }

    // ------------------------------------------------------------------
    //  Lifetime & keyboard
    // ------------------------------------------------------------------

    private TopLevel? _topLevel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Listen at the window level as well, so Space still works when nothing in the
        // page currently holds focus. The handler is removed again on detach.
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.KeyDown -= OnTopLevelKeyDown;
            _topLevel.KeyDown += OnTopLevelKeyDown;
        }
        // The window-level key handler above already covers Space when nothing is
        // focused; focusing the page here made the ScrollViewer jump past the header.
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
        {
            _topLevel.KeyDown -= OnTopLevelKeyDown;
            _topLevel = null;
        }
        _timer.Stop();
        _tapTimer.Stop();
        _sessionClock.Stop();
        _beatClock.Stop();
        _isRunning = false;
        _services.StopAudio();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e) => HandleSpaceKey(e);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!HandleSpaceKey(e)) base.OnKeyDown(e);
    }

    /// <summary>
    /// Toggle the metronome on Space, but never while typing, dragging a slider, choosing
    /// from a list or activating a focused button — those controls own the Space key.
    /// Returns true when the key was consumed.
    /// </summary>
    private bool HandleSpaceKey(KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None || e.Handled) return false;
        if (e.Source is TextBox or ComboBox or Slider or Button or ToggleButton or CheckBox or RadioButton or ListBoxItem or ListBox)
            return false;

        e.Handled = true;
        ToggleMetronome();
        return true;
    }
}
