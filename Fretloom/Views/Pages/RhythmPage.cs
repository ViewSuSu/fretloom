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
/// Studio metronome: hardware-inspired graphite tempo display, beat LEDs,
/// crisp time-signature & subdivision segments, Tap tempo, and Space shortcut.
/// </summary>
public sealed class RhythmPage : UserControl
{
    private const int MinBpm = 40;
    private const int MaxBpm = 220;
    private const int DefaultBpm = 80;
    private const int RecordMinSeconds = 5;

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
        new(1, "四分", "×1"),
        new(2, "八分", "×2"),
        new(3, "三连音", "×3"),
        new(4, "十六分", "×4"),
    ];

    private static readonly (int Bpm, string Label)[] Presets =
    [
        (60, "慢练"),
        (80, "中速"),
        (100, "流畅"),
        (120, "快板"),
    ];

    private static readonly (int Max, string En, string Cn)[] TempoMarks =
    [
        (59, "Largo", "广板"),
        (79, "Andante", "行板"),
        (107, "Moderato", "中板"),
        (139, "Allegro", "快板"),
        (220, "Presto", "急板"),
    ];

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

    private TopLevel? _topLevel;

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

    private Control BuildRoot()
    {
        _statsText = Ui.Mono("最佳 — · 已练 0 次", 11, Palette.Muted, FontWeight.Medium);
        AutomationProperties.SetAutomationId(_statsText, "rhythm-stats");

        var header = Ui.PageTitle(
            string.Empty,
            "节拍器",
            "支持拍号、细分、重音设置与 Tap 测速，按 Space 启停。",
            _statsText);

        var body = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 14,
            MaxWidth = 920,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { BuildMetronomeCard() },
        };

        return Ui.VStack(16, header, body);
    }

    private static Border Keycap(string text) => new()
    {
        Background = Palette.Brush(Palette.PaperSoft),
        BorderBrush = Palette.Brush(Palette.LineStrong),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(6, 1, 6, 2),
        Child = Ui.Mono(text, 9.5, Palette.InkSoft, FontWeight.SemiBold),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private Control BuildMetronomeCard()
    {
        // Hardware LCD-like tempo unit
        var statusRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _unitNoteText = Ui.Mono("4/4 · ♩ = BPM", 10.5, Palette.OnDarkMuted, FontWeight.Medium);
        AutomationProperties.SetAutomationId(_unitNoteText, "rhythm-unit-note");
        statusRow.Children.Add(_unitNoteText);

        _statusDot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = Palette.Brush(Palette.OnDarkFaint),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _statusText = Ui.T("已停止", 10.5, Palette.OnDarkMuted, FontWeight.SemiBold, wrap: false);
        _statusPill = new Border
        {
            Background = Palette.Brush("#18FFFFFF"),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(5, _statusDot, _statusText),
        };
        AutomationProperties.SetAutomationId(_statusPill, "rhythm-status");
        Grid.SetColumn(_statusPill, 1);
        statusRow.Children.Add(_statusPill);

        _bpmNumber = Ui.Mono(_bpm.ToString(), 58, Palette.Cream, FontWeight.Bold, lineHeight: 1.0);
        AutomationProperties.SetAutomationId(_bpmNumber, "rhythm-bpm");
        var bpmUnit = Ui.Mono("BPM", 11.5, Palette.OnDarkMuted, FontWeight.SemiBold);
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

        _minusButton = Ui.IconBtn("minus", () => SetBpm(_bpm - 1), "降低 1 BPM", "onDark", 36, automationId: "rhythm-bpm-down");
        _plusButton = Ui.IconBtn("plus", () => SetBpm(_bpm + 1), "提高 1 BPM", "onDark", 36, automationId: "rhythm-bpm-up");
        var bpmRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(_minusButton, 0);
        Grid.SetColumn(bpmStack, 1);
        Grid.SetColumn(_plusButton, 2);
        bpmRow.Children.Add(_minusButton);
        bpmRow.Children.Add(bpmStack);
        bpmRow.Children.Add(_plusButton);

        _tempoEn = Ui.Mono("Moderato", 12, Palette.Amber, FontWeight.SemiBold);
        AutomationProperties.SetAutomationId(_tempoEn, "rhythm-tempo-en");
        _tempoCn = Ui.T("中板", 12, Palette.OnDarkMuted, FontWeight.Medium, wrap: false);
        AutomationProperties.SetAutomationId(_tempoCn, "rhythm-tempo-cn");
        var markRow = Ui.HStack(6, _tempoEn, Ui.T("·", 12, Palette.OnDarkFaint, wrap: false), _tempoCn);
        markRow.HorizontalAlignment = HorizontalAlignment.Center;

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

        var scale = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*") };
        var scaleLabels = new[] { "40", "80", "120", "160", "220" };
        for (var i = 0; i < scaleLabels.Length; i += 1)
        {
            var alignment = i == 0 ? TextAlignment.Left : i == scaleLabels.Length - 1 ? TextAlignment.Right : TextAlignment.Center;
            var label = Ui.Mono(scaleLabels[i], 9.5, Palette.OnDarkFaint, FontWeight.Medium, alignment: alignment);
            Grid.SetColumn(label, i);
            scale.Children.Add(label);
        }

        var tapButton = Ui.Btn("Tap 测速", "onDark", "activity", onClick: HandleTap, small: true, automationId: "rhythm-tap");
        _tapHint = Ui.T("连续点按测速", 10.5, Palette.OnDarkMuted, wrap: false);
        AutomationProperties.SetAutomationId(_tapHint, "rhythm-tap-hint");
        var bottomDark = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 4, 0, 0) };
        bottomDark.Children.Add(BuildTempoPresets());
        var tapGroup = Ui.HStack(8, _tapHint, tapButton);
        Grid.SetColumn(tapGroup, 1);
        bottomDark.Children.Add(tapGroup);

        var tempoPanel = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18, 14, 18, 14),
            Background = Palette.Brush(Palette.StudioDark),
            Child = Ui.VStack(8, statusRow, bpmRow, markRow, _slider, scale, bottomDark),
        };

        // Beat indicator strip
        _barText = Ui.Mono("第 1 小节", 11, Palette.Ink, FontWeight.SemiBold);
        AutomationProperties.SetAutomationId(_barText, "rhythm-bar");
        _readout = Ui.Mono("就绪", 11, Palette.Muted, FontWeight.Medium);
        AutomationProperties.SetAutomationId(_readout, "rhythm-readout");
        var pulseHead = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
        pulseHead.Children.Add(_barText);
        Grid.SetColumn(_readout, 2);
        pulseHead.Children.Add(_readout);

        _beatsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 2),
        };
        AutomationProperties.SetAutomationId(_beatsPanel, "rhythm-beats");
        _subPulsePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsVisible = false,
        };
        AutomationProperties.SetAutomationId(_subPulsePanel, "rhythm-subpulse");
        _accentHint = Ui.T("重音落在第 1 拍", 10.5, Palette.Muted, alignment: TextAlignment.Center);
        AutomationProperties.SetAutomationId(_accentHint, "rhythm-accent-hint");

        var pulsePanel = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            Child = Ui.VStack(7, pulseHead, _beatsPanel, _subPulsePanel, _accentHint),
        };

        // Signature + subdivision
        var controls = new AdaptiveGrid
        {
            MinItemWidth = 250,
            MaxColumns = 2,
            ColumnSpacing = 14,
            RowSpacing = 12,
        };
        controls.Children.Add(BuildSignatureControl());
        controls.Children.Add(BuildSubdivisionControl());

        // Accent switch
        _accentTrack = new Border
        {
            Width = 32,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            Background = Palette.Brush(Palette.Amber),
            Child = _accentThumb = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = Palette.Brush(Palette.White),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(3, 0),
            },
        };
        _accentStateText = Ui.T("开", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false);
        _accentButton = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.LineStrong),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 6, 11, 6),
            Content = Ui.HStack(7, _accentTrack, Ui.T("重音强调", 12, Palette.Ink, FontWeight.Medium, wrap: false), _accentStateText),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetName(_accentButton, "重音强调开关");
        AutomationProperties.SetAutomationId(_accentButton, "rhythm-accent");
        _accentButton.Click += (_, _) => ToggleAccent();

        // Transport
        _startIcon = new IconControl("play", 15, Palette.White, true);
        _startLabel = Ui.T("开始节拍", 13.5, Palette.White, FontWeight.SemiBold, wrap: false);
        _startButton = new Button
        {
            Content = Ui.HStack(8, _startIcon, _startLabel),
            Background = Palette.Brush(Palette.Amber),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7),
            MinHeight = 42,
            MinWidth = 148,
            Padding = new Thickness(18, 9),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(_startButton, "rhythm-start");
        AutomationProperties.SetName(_startButton, "开始节拍器");
        _startButton.Click += (_, _) => ToggleMetronome();
        _startButton.PointerEntered += (_, _) => _startButton.Background = Palette.Brush(_isRunning ? Palette.Forest2 : Palette.AmberDeep);
        _startButton.PointerExited += (_, _) => _startButton.Background = Palette.Brush(_isRunning ? Palette.Forest : Palette.Amber);

        var leftTransport = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 8 };
        leftTransport.Children.Add(_startButton);
        leftTransport.Children.Add(_accentButton);
        leftTransport.Children.Add(Ui.HStack(5, Keycap("Space"), Ui.T("启停", 10.5, Palette.MutedLight, wrap: false)));

        _timerValue = Ui.Mono("00:00", 22, Palette.Ink, FontWeight.Bold, lineHeight: 1.05);
        AutomationProperties.SetAutomationId(_timerValue, "rhythm-elapsed");
        _timerNote = Ui.T("满 5 秒自动记录", 10, Palette.MutedLight, wrap: false);
        AutomationProperties.SetAutomationId(_timerNote, "rhythm-elapsed-note");
        var timerBlock = Ui.VStack(2, _timerValue, _timerNote);
        timerBlock.HorizontalAlignment = HorizontalAlignment.Right;
        timerBlock.VerticalAlignment = VerticalAlignment.Center;

        var transport = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(leftTransport, 0);
        Grid.SetColumn(timerBlock, 1);
        transport.Children.Add(leftTransport);
        transport.Children.Add(timerBlock);

        var card = Ui.Card(Ui.VStack(12, tempoPanel, pulsePanel, controls, Ui.Divider(2, 0), transport), padding: 16, radius: 10);
        AutomationProperties.SetAutomationId(card, "rhythm-metronome");
        return card;
    }

    private Control BuildTempoPresets()
    {
        var row = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        foreach (var preset in Presets)
        {
            var bpm = preset.Bpm;
            var label = Ui.Mono($"{bpm}", 10.5, Palette.OnDarkMuted, FontWeight.SemiBold);
            var button = new Button
            {
                Background = Palette.Brush("#16FFFFFF"),
                BorderBrush = Palette.Brush("#26FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 4),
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
            button.PointerEntered += (_, _) => { if (bpm != _bpm) button.Background = Palette.Brush("#26FFFFFF"); };
            button.PointerExited += (_, _) => RefreshPresets();
            _presetRefs.Add(new PresetRefs { Bpm = bpm, Button = button, Label = label });
            row.Children.Add(button);
        }
        return row;
    }

    private Control BuildSignatureControl()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 3 };
        for (var i = 0; i < Signatures.Length; i += 1)
        {
            var signature = Signatures[i];
            var index = i;
            var (button, main, sub) = CreateSegButton(
                signature.Id, signature.Cn,
                $"拍号 {signature.Id}，{signature.Cn}",
                () => SetSignature(index),
                $"rhythm-ts-{signature.Id.Replace('/', '-')}");
            _signatureRefs.Add(new SegRefs { Button = button, Main = main, Sub = sub, Value = i });
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        var wrap = new Border { Background = Palette.Brush(Palette.PaperDeep), CornerRadius = new CornerRadius(8), Padding = new Thickness(3), Child = grid };
        return Ui.VStack(5, Ui.T("拍号", 11, Palette.Muted, FontWeight.SemiBold, wrap: false), wrap);
    }

    private Control BuildSubdivisionControl()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 3 };
        for (var i = 0; i < Subdivisions.Length; i += 1)
        {
            var item = Subdivisions[i];
            var value = item.Value;
            var (button, main, sub) = CreateSegButton(
                item.Label, item.Hint,
                $"细分 {item.Label}，{item.Hint}",
                () => SetSubdivision(value),
                $"rhythm-subdivision-{value}");
            _subdivisionRefs.Add(new SegRefs { Button = button, Main = main, Sub = sub, Value = value });
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        var wrap = new Border { Background = Palette.Brush(Palette.PaperDeep), CornerRadius = new CornerRadius(8), Padding = new Thickness(3), Child = grid };
        return Ui.VStack(5, Ui.T("细分", 11, Palette.Muted, FontWeight.SemiBold, wrap: false), wrap);
    }

    private static (Button Button, TextBlock Main, TextBlock Sub) CreateSegButton(
        string main, string sub, string ariaName, Action onClick, string automationId)
    {
        var mainText = Ui.T(main, 12, Palette.InkSoft, FontWeight.SemiBold, wrap: false, alignment: TextAlignment.Center);
        var subText = Ui.Mono(sub, 9.5, Palette.MutedLight, FontWeight.Medium, alignment: TextAlignment.Center);
        var content = Ui.VStack(1, mainText, subText);
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4, 6),
            MinHeight = 42,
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
        seg.Button.Background = Palette.Brush(active ? Palette.Surface : Palette.Transparent);
        seg.Main.Foreground = Palette.Brush(active ? Palette.Ink : Palette.Muted);
        seg.Sub.Foreground = Palette.Brush(active ? Palette.AmberDeep : Palette.MutedLight);
    }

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
        _minusButton.IsEnabled = _bpm > MinBpm;
        _minusButton.Opacity = _bpm > MinBpm ? 1 : 0.4;
        _plusButton.IsEnabled = _bpm < MaxBpm;
        _plusButton.Opacity = _bpm < MaxBpm ? 1 : 0.4;
        SyncSlider();
    }

    private void RefreshSignature()
    {
        foreach (var seg in _signatureRefs) ApplySegState(seg, seg.Value == _signatureIndex);
        var signature = CurrentSignature;
        _unitNoteText.Text = signature.Id == "6/8" ? "6/8 · 八分音符 = BPM" : $"{signature.Id} · 四分音符 = BPM";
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
        _accentTrack.Background = Palette.Brush(_accentEnabled ? Palette.Amber : Palette.LineStrong);
        _accentThumb.HorizontalAlignment = _accentEnabled ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        _accentStateText.Text = _accentEnabled ? "开" : "关";
    }

    private void RefreshAccentHint()
    {
        var signature = CurrentSignature;
        if (!_accentEnabled)
        {
            _accentHint.Text = "重音已关闭";
            return;
        }
        var beats = string.Join("、", signature.Accents.Select(index => index + 1));
        _accentHint.Text = signature.Id == "6/8"
            ? $"重音：第 {beats} 拍（强·弱·弱 | 次强·弱·弱）"
            : $"重音：第 {beats} 拍";
    }

    private void RefreshBeatDots()
    {
        _beatsPanel.Children.Clear();
        _beatDots.Clear();
        var signature = CurrentSignature;
        for (var i = 0; i < signature.Beats; i += 1)
        {
            var accent = _accentEnabled && signature.Accents.Contains(i);
            var number = Ui.Mono((i + 1).ToString(), 13, Palette.Muted, FontWeight.Bold, alignment: TextAlignment.Center);
            var circle = new Border
            {
                Width = 38,
                Height = 36,
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Background = Palette.Brush(Palette.Surface),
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
                dot.Number.Foreground = Palette.Brush(Palette.White);
            }
            else if (dot.Accent)
            {
                dot.Circle.Background = Palette.Brush(Palette.AmberSoft);
                dot.Circle.BorderBrush = Palette.Brush("#55C85A32");
                dot.Number.Foreground = Palette.Brush(Palette.AmberDeep);
            }
            else
            {
                dot.Circle.Background = Palette.Brush(Palette.Surface);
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
        var label = Ui.T("子拍", 10, Palette.Muted, FontWeight.Medium, wrap: false);
        label.VerticalAlignment = VerticalAlignment.Center;
        _subPulsePanel.Children.Add(label);
        for (var i = 0; i < _subdivision; i += 1)
        {
            var dot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(2),
                Background = Palette.Brush(Palette.Line),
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
            _subDots[i].Background = Palette.Brush(on ? Palette.Amber : Palette.Line);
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
        if (beat < 0) _readout.Text = _isRunning ? "准备…" : "就绪";
        else if (_subdivision > 1 && sub >= 0) _readout.Text = $"第 {beat + 1} 拍 · {sub + 1}/{_subdivision}";
        else _readout.Text = $"第 {beat + 1} 拍";
    }

    private void RefreshPulse() => ApplyBeat(_currentBeat, _currentSub, _bar);

    private void RefreshTransport()
    {
        _statusText.Text = _isRunning ? "运行中" : "已停止";
        _statusText.Foreground = Palette.Brush(_isRunning ? Palette.Cream : Palette.OnDarkMuted);
        _statusDot.Background = Palette.Brush(_isRunning ? Palette.Amber : Palette.OnDarkFaint);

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
            _startIcon.Color = Palette.White;
            _startIcon.Filled = true;
            _startLabel.Text = "开始节拍";
            _startLabel.Foreground = Palette.Brush(Palette.White);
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
            _timerNote.Text = "已记入档案";
        else if (_elapsedSeconds > 0)
            _timerNote.Text = "未满 5 秒，未记录";
        else
            _timerNote.Text = "满 5 秒自动记录";
    }

    private void RefreshPresets()
    {
        foreach (var preset in _presetRefs)
        {
            var active = preset.Bpm == _bpm;
            preset.Button.Background = Palette.Brush(active ? Palette.Amber : "#16FFFFFF");
            preset.Button.BorderBrush = Palette.Brush(active ? Palette.Amber : "#26FFFFFF");
            preset.Label.Foreground = Palette.Brush(active ? Palette.White : Palette.OnDarkMuted);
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
            _tapHint.Text = $"≈ {clamped} BPM";
        }
        else
        {
            _tapHint.Text = "继续点按…";
        }
    }

    private void ResetTap()
    {
        _tapTimer.Stop();
        _tapTicks.Clear();
        _tapHint.Text = "连续点按测速";
    }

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

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.KeyDown -= OnTopLevelKeyDown;
            _topLevel.KeyDown += OnTopLevelKeyDown;
        }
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
