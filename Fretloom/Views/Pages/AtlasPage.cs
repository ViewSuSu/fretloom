using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

public sealed class AtlasPage : UserControl
{
    private sealed record QuizQuestion(int TargetPc, string DegreeLabel);
    private sealed record QuizSelection(int String, int Fret, int Pc, bool Correct);

    private static readonly (string Label, string Short, int[]? Range)[] PositionPresets =
    [
        ("全指板 0–15", "全部", null),
        ("开放把位 0–4", "0–4", [0, 4]),
        ("第二把位 3–7", "3–7", [3, 7]),
        ("第三把位 5–9", "5–9", [5, 9]),
        ("第四把位 7–11", "7–11", [7, 11]),
        ("高把位 9–13", "9–13", [9, 13]),
        ("超高把位 12–15", "12–15", [12, 15]),
    ];

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Spacing = 14 };
    private ScrollViewer? _fbScroll;
    private ContentControl? _nowHost;

    private int _rootPc;
    private ScaleId _scaleId;
    private TuningId _tuning;
    private FretboardLabelMode _labelMode = FretboardLabelMode.Note;
    private bool _showOutside;
    private int _positionIndex;
    private FretNote? _lastNote;
    private string _mode = "explore";

    // Quiz state.
    private string _phase = "setup";
    private string _quizType = "name";
    private List<QuizQuestion> _questions = new();
    private int _qIndex;
    private List<bool> _answers = new();
    private QuizSelection? _selected;
    private int? _revealedPc;
    private string? _wrongCell;
    private int _correctCount;
    private int _streak;
    private int _bestStreak;
    private double _elapsed;
    private readonly Stopwatch _quizClock = new();
    private Dictionary<string, NoteStat> _noteStats = new();
    private bool _building;

    public AtlasPage(AppServices services)
    {
        _services = services;
        var parsed = AppServices.ParseRoute(services.CurrentRoute);
        _mode = parsed.Query.GetValueOrDefault("mode") == "quiz" ? "quiz" : "explore";
        _rootPc = int.TryParse(parsed.Query.GetValueOrDefault("root"), out var root) && root >= 0 && root < 12 ? root : services.State.Settings.DefaultRootPc;
        _scaleId = parsed.Query.TryGetValue("scale", out var scaleText) && Enum.TryParse<ScaleId>(scaleText, true, out var scale)
            ? scale
            : services.State.Settings.DefaultScaleId;
        _tuning = parsed.Query.TryGetValue("tuning", out var tuningText) && Enum.TryParse<TuningId>(tuningText, true, out var tuning)
            ? tuning
            : services.State.Settings.DefaultTuning;
        Content = _root;
        Build();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_fbScroll is not null)
            _fbScroll.HorizontalScrollBarVisibility = e.NewSize.Width > 0 && e.NewSize.Width < 900 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _services.StopAudio();
    }

    private void Build()
    {
        _building = true;
        _root.Children.Clear();
        _fbScroll = null;
        _nowHost = null;
        var state = _services.State;

        var actions = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        if (state.AtlasProgress.Rounds > 0)
            actions.Children.Add(Ui.BadgeWithIcon($"最佳 {state.AtlasProgress.BestScore}/10", "trophy", "sage"));
        actions.Children.Add(Ui.Btn("探索指板", _mode == "explore" ? "primary" : "secondary", "compass", () => SetMode("explore"), small: true));
        actions.Children.Add(Ui.Btn("寻音挑战", _mode == "quiz" ? "primary" : "secondary", "target", () => SetMode("quiz"), small: true));
        actions.Children.Add(Ui.Btn("CAGED 系统", "secondary", "map", () => _services.Navigate("/caged"), small: true));

        _root.Children.Add(Ui.PageTitle(
            string.Empty,
            "指板地图",
            "0–15 品音阶与把位分布，点击品格试听音高，支持音名、级数与音程视图。",
            actions));

        _root.Children.Add(BuildControls());
        if (_mode == "explore") BuildExplore();
        else BuildQuiz();
        _building = false;
    }

    private void SetMode(string mode)
    {
        _mode = mode;
        _phase = "setup";
        _selected = null;
        _revealedPc = null;
        _wrongCell = null;
        _services.CurrentRoute = mode == "quiz" ? "/atlas?mode=quiz" : "/atlas";
        Build();
    }

    private ComboBox BuildCombo(IReadOnlyList<string> items, int selectedIndex, Action<int> changed, string automationId)
    {
        var combo = new ComboBox
        {
            ItemsSource = items,
            SelectedIndex = Math.Clamp(selectedIndex, 0, Math.Max(0, items.Count - 1)),
            MinHeight = 34,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetAutomationId(combo, automationId);
        combo.SelectionChanged += (_, _) =>
        {
            if (_building) return;
            if (combo.SelectedIndex >= 0) changed(combo.SelectedIndex);
        };
        return combo;
    }

    private Control BuildControls()
    {
        var fields = new AdaptiveGrid { MinItemWidth = 148, MaxColumns = 3, ColumnSpacing = 12, RowSpacing = 10 };
        fields.Children.Add(Field("根音", BuildCombo(MusicTheory.Roots.Select(root => root.Name).ToList(), _rootPc, index =>
        {
            _rootPc = index;
            _services.Store.UpdateSettings(defaultRootPc: index);
            ResetQuiz();
            Build();
        }, "atlas-root")));
        fields.Children.Add(Field("音阶 / 调式", BuildCombo(MusicTheory.Scales.Select(scale => $"{scale.Name} ({scale.English})").ToList(), Array.IndexOf(MusicTheory.Scales, MusicTheory.ScaleById[_scaleId]), index =>
        {
            _scaleId = MusicTheory.Scales[index].Id;
            _services.Store.UpdateSettings(defaultScaleId: _scaleId);
            ResetQuiz();
            Build();
        }, "atlas-scale")));
        fields.Children.Add(Field("调弦", BuildCombo(MusicTheory.TuningList.Select(tuning => tuning.Name).ToList(), Array.IndexOf(MusicTheory.TuningList, MusicTheory.Tunings[_tuning]), index =>
        {
            _tuning = MusicTheory.TuningList[index].Id;
            _services.Store.UpdateSettings(defaultTuning: _tuning);
            ResetQuiz();
            Build();
        }, "atlas-tuning")));

        var content = Ui.VStack(11, fields);
        if (_mode == "explore")
        {
            var modeRow = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
            modeRow.Children.Add(Ui.T("显示", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
            modeRow.Children.Add(Ui.Btn("音名", _labelMode == FretboardLabelMode.Note ? "primary" : "secondary", null, () => { _labelMode = FretboardLabelMode.Note; Build(); }, small: true, automationId: "atlas-label-note"));
            modeRow.Children.Add(Ui.Btn("级数", _labelMode == FretboardLabelMode.Degree ? "primary" : "secondary", null, () => { _labelMode = FretboardLabelMode.Degree; Build(); }, small: true, automationId: "atlas-label-degree"));
            modeRow.Children.Add(Ui.Btn("音程", _labelMode == FretboardLabelMode.Interval ? "primary" : "secondary", null, () => { _labelMode = FretboardLabelMode.Interval; Build(); }, small: true, automationId: "atlas-label-interval"));

            var outside = new CheckBox { Content = Ui.T("显示音阶外音", 11.5, Palette.InkSoft, FontWeight.Medium), IsChecked = _showOutside, Margin = new Thickness(10, 0, 0, 0) };
            AutomationProperties.SetAutomationId(outside, "atlas-outside-toggle");
            outside.IsCheckedChanged += (_, _) =>
            {
                if (_building) return;
                _showOutside = outside.IsChecked == true;
                Build();
            };
            modeRow.Children.Add(outside);

            var positions = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
            positions.Children.Add(Ui.T("把位", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
            for (var index = 0; index < PositionPresets.Length; index += 1)
            {
                var captured = index;
                positions.Children.Add(Ui.Btn(PositionPresets[index].Short, _positionIndex == index ? "amber" : "secondary", null, () =>
                {
                    _positionIndex = captured;
                    Build();
                }, small: true, automationId: $"atlas-position-{index}"));
            }

            content.Children.Add(Ui.Divider(1, 0));
            content.Children.Add(new SplitLayout { SideWidth = 420, Gap = 12, Breakpoint = 900, Children = { modeRow, positions } });
        }
        else
        {
            content.Children.Add(Ui.Divider(1, 0));
            content.Children.Add(Ui.HStack(7, new IconControl("info", 13, Palette.AmberDeep), Ui.T($"测试范围：{MusicTheory.ScaleLabel(_rootPc, _scaleId)} · {MusicTheory.Tunings[_tuning].Name} · 0–15 品（任意八度均有效）", 11.5, Palette.Muted, lineHeight: 1.5)));
        }
        return Ui.Card(content, padding: 14, radius: 10);
    }

    private static Control Field(string label, Control input) =>
        Ui.VStack(4, Ui.T(label, 11, Palette.Muted, FontWeight.SemiBold, wrap: false), input);

    private void ResetQuiz()
    {
        _phase = "setup";
        _selected = null;
        _revealedPc = null;
        _wrongCell = null;
        _questions = new List<QuizQuestion>();
        _qIndex = 0;
        _answers = new List<bool>();
        _correctCount = 0;
        _streak = 0;
        _bestStreak = 0;
        _noteStats = new Dictionary<string, NoteStat>();
        _quizClock.Reset();
    }

    private void BuildExplore()
    {
        var scale = MusicTheory.ScaleById[_scaleId];
        var pcs = MusicTheory.GetScalePcs(_rootPc, _scaleId);

        var chips = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5, HorizontalAlignment = HorizontalAlignment.Right };
        for (var index = 0; index < pcs.Length; index += 1)
        {
            var pc = pcs[index];
            var isRoot = MusicTheory.NormalizePc(pc) == MusicTheory.NormalizePc(_rootPc);
            var chip = new Border
            {
                Background = Palette.Brush(isRoot ? Palette.Amber : Palette.Surface),
                BorderBrush = Palette.Brush(isRoot ? Palette.Amber : Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 4),
                Child = Ui.HStack(4,
                    Ui.Mono(MusicTheory.DisplayPitchClass(pc, _rootPc, _scaleId), 12.5, isRoot ? Palette.White : Palette.Ink, FontWeight.Bold),
                    Ui.Mono(scale.Degrees[index], 9.5, isRoot ? "#E6FFFFFF" : Palette.Muted, FontWeight.Medium)),
            };
            chips.Children.Add(chip);
        }

        var copy = Ui.VStack(3,
            Ui.HStack(8, Ui.T($"{MusicTheory.RootName(_rootPc)} {scale.Name}", 17, Palette.Ink, FontWeight.SemiBold, wrap: false), Ui.Badge(scale.Mood, "amber")),
            Ui.T(scale.Description, 11.5, Palette.Muted, lineHeight: 1.55, maxWidth: 620));
        _root.Children.Add(new SplitLayout { SideWidth = 400, Gap = 14, Breakpoint = 780, Children = { copy, new Border { Child = chips, VerticalAlignment = VerticalAlignment.Center } } });

        var range = PositionPresets[_positionIndex].Range;
        var board = new FretboardControl
        {
            Tuning = _tuning,
            RootPc = _rootPc,
            ScaleId = _scaleId,
            LabelMode = _labelMode,
            ShowOutside = _showOutside,
            PositionStart = range?[0] ?? -1,
            PositionEnd = range?[1] ?? -1,
        };
        board.NoteClicked += OnExploreNote;

        var boardLegend = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(10, 8, 10, 2) };
        var legend = new FlowPanel { HorizontalSpacing = 12, VerticalSpacing = 4 };
        legend.Children.Add(LegendDot("根音", Palette.Amber, false));
        legend.Children.Add(LegendDot("音阶内音", "#F4F2EC", true));
        legend.Children.Add(LegendDot("音阶外音", "#332F2B", false));
        boardLegend.Children.Add(legend);
        var playScale = Ui.Btn($"试听 {MusicTheory.RootName(_rootPc)} {scale.Name}", "secondary", "volume", () => _services.PlayClip(_services.Synth.RenderScale(scale.Intervals, _rootPc, 3)), small: true);
        Grid.SetColumn(playScale, 1);
        boardLegend.Children.Add(playScale);

        _fbScroll = new ScrollViewer
        {
            Content = board,
            HorizontalScrollBarVisibility = Bounds.Width > 0 && Bounds.Width < 900 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        var boardCard = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4, 4, 4, 8),
            Child = Ui.VStack(4, boardLegend, _fbScroll),
        };
        _root.Children.Add(boardCard);

        _nowHost = new ContentControl { Content = BuildNowPanel() };
        _root.Children.Add(_nowHost);
    }

    private static Control LegendDot(string label, string color, bool outlined)
    {
        var dot = new Border
        {
            Width = 9,
            Height = 9,
            CornerRadius = new CornerRadius(5),
            Background = Palette.Brush(color),
            BorderBrush = Palette.Brush(outlined ? Palette.LineStrong : Palette.Transparent),
            BorderThickness = outlined ? new Thickness(1) : new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        return Ui.HStack(5, dot, Ui.T(label, 10.5, Palette.Muted, FontWeight.Medium, wrap: false));
    }

    private Control BuildNowPanel()
    {
        var note = _lastNote;
        var left = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 4, VerticalAlignment = VerticalAlignment.Center };
        if (note is null)
        {
            left.Children.Add(Ui.T("当前音符", 11, Palette.MutedLight, FontWeight.SemiBold, wrap: false));
            left.Children.Add(Ui.T("点击指板上的任意品格，查看音名、把位与级数。", 12, Palette.Muted, wrap: true));
        }
        else
        {
            left.Children.Add(Ui.Mono(note.Label, 17, Palette.Ink, FontWeight.Bold));
            var degree = MusicTheory.GetScaleDegreeLabel(note.Pc, _rootPc, _scaleId);
            var inScale = MusicTheory.IsInScale(note.Pc, _rootPc, _scaleId);
            var desc = $"{PositionSpoken(note.String, note.Fret)} · {(note.Pc == MusicTheory.NormalizePc(_rootPc) ? "根音" : inScale ? $"{degree} 级" : "音阶外音")}";
            left.Children.Add(Ui.T(desc, 12, Palette.InkSoft, wrap: false));
        }

        var right = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        if (note is not null)
            right.Children.Add(Ui.Btn("重听", "secondary", "volume", () => PlayNote(note), small: true));
        right.Children.Add(Ui.Btn("风格乐句", "ghost", "music", () => _services.Navigate("/licks"), small: true));

        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        content.Children.Add(left);
        Grid.SetColumn(right, 1);
        content.Children.Add(right);

        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10),
            Child = content,
        };
    }

    private void PlayNote(FretNote note) => _services.PlayClip(_services.Synth.RenderSingleNote(note.Midi, Technique.Normal, 1.1, 0.82));

    private void OnExploreNote(FretNote note)
    {
        _lastNote = note;
        PlayNote(note);
        if (_nowHost is not null) _nowHost.Content = BuildNowPanel();
    }

    private static string PositionSpoken(int stringNumber, int fret) =>
        fret == 0 ? $"{stringNumber} 弦空弦" : $"{stringNumber} 弦 {fret} 品";

    // ---------------------------------------------------------------------
    //  Find-the-note challenge
    // ---------------------------------------------------------------------

    private void BuildQuiz()
    {
        if (_phase == "playing" && _questions.Count == 0) _phase = "setup";
        switch (_phase)
        {
            case "playing":
                BuildQuizPlaying();
                break;
            case "result":
                BuildQuizResult();
                break;
            default:
                BuildQuizSetup();
                break;
        }
    }

    private void BuildQuizSetup()
    {
        var copy = Ui.VStack(3,
            Ui.T("选择寻音模式", 16, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.T("每轮 10 题，不限时，完成后自动记录成绩。", 12, Palette.Muted, lineHeight: 1.55));
        var types = new AdaptiveGrid { MinItemWidth = 250, MaxColumns = 2, ColumnSpacing = 12, RowSpacing = 12 };
        types.Children.Add(QuizTypeCard("name", "guitar", "音名寻位", "给出目标音名，在 0–15 品指板上点选对应位置。"));
        types.Children.Add(QuizTypeCard("degree", "compass", "级数寻位", $"给出级数标记，在 {MusicTheory.ScaleLabel(_rootPc, _scaleId)} 中找到对应音。"));
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 2, 0, 0) };
        foot.Children.Add(Ui.HStack(6, new IconControl("clock", 13, Palette.Muted), Ui.T("约 2 分钟 · 任意八度均有效", 11.5, Palette.Muted, wrap: false)));
        var start = Ui.Btn("开始 10 题挑战", "amber", "target", () => StartQuiz(_quizType));
        Grid.SetColumn(start, 1);
        foot.Children.Add(start);
        _root.Children.Add(Ui.Card(Ui.VStack(14, copy, types, Ui.Divider(1, 0), foot), padding: 18, radius: 10));
    }

    private Button QuizTypeCard(string type, string icon, string title, string desc)
    {
        var active = _quizType == type;
        var iconBox = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(7),
            Background = Palette.Brush(active ? Palette.AmberSoft : Palette.PaperSoft),
            Child = new IconControl(icon, 17, active ? Palette.AmberDeep : Palette.InkSoft),
            VerticalAlignment = VerticalAlignment.Top,
        };
        var copy = Ui.VStack(3, Ui.T(title, 13.5, Palette.Ink, FontWeight.SemiBold, wrap: false), Ui.T(desc, 11.5, Palette.Muted, lineHeight: 1.5));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 11 };
        Grid.SetColumn(iconBox, 0);
        Grid.SetColumn(copy, 1);
        row.Children.Add(iconBox);
        row.Children.Add(copy);
        var button = new Button
        {
            Background = Palette.Brush(active ? Palette.PaperSoft : Palette.Surface),
            BorderBrush = Palette.Brush(active ? Palette.Amber : Palette.Line),
            BorderThickness = new Thickness(active ? 1.5 : 1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = row,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"quiz-type-{type}");
        button.Click += (_, _) => { _quizType = type; Build(); };
        return button;
    }

    private void StartQuiz(string type)
    {
        _quizType = type;
        _questions = GenerateQuestions(type);
        _qIndex = 0;
        _answers = new List<bool>();
        _selected = null;
        _revealedPc = null;
        _wrongCell = null;
        _correctCount = 0;
        _streak = 0;
        _bestStreak = 0;
        _noteStats = new Dictionary<string, NoteStat>();
        _elapsed = 0;
        _quizClock.Restart();
        _phase = "playing";
        _services.StopAudio();
        Build();
    }

    private List<QuizQuestion> GenerateQuestions(string type)
    {
        if (type == "name")
        {
            return Enumerable.Range(0, 12).OrderBy(_ => Random.Shared.Next()).Take(10)
                .Select(pc => new QuizQuestion(pc, MusicTheory.GetScaleDegreeLabel(pc, _rootPc, _scaleId) ?? "")).ToList();
        }
        var pcs = MusicTheory.GetScalePcs(_rootPc, _scaleId);
        var picked = new List<int>();
        while (picked.Count < 10)
        {
            foreach (var pc in pcs.OrderBy(_ => Random.Shared.Next()))
            {
                if (picked.Count > 0 && picked[^1] == pc) continue;
                picked.Add(pc);
                if (picked.Count == 10) break;
            }
        }
        return picked.Select(pc => new QuizQuestion(pc, MusicTheory.GetScaleDegreeLabel(pc, _rootPc, _scaleId) ?? "")).ToList();
    }

    private void BuildQuizPlaying()
    {
        var question = _questions[_qIndex];
        var targetName = MusicTheory.DisplayPitchClass(question.TargetPc, _rootPc, _scaleId);
        var keyLabel = MusicTheory.ScaleLabel(_rootPc, _scaleId);
        var answered = _selected is not null;

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        top.Children.Add(Ui.Mono($"{_qIndex + 1} / {_questions.Count}", 13, Palette.Ink, FontWeight.Bold));
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        for (var index = 0; index < _questions.Count; index += 1)
        {
            var color = index < _answers.Count ? (_answers[index] ? Palette.Success : Palette.Danger) : index == _qIndex ? Palette.Amber : Palette.Line;
            dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(2), Background = Palette.Brush(color), VerticalAlignment = VerticalAlignment.Center });
        }
        Grid.SetColumn(dots, 1);
        top.Children.Add(dots);
        var streak = Ui.Mono($"连对 {_streak}", 11, _streak >= 2 ? Palette.AmberDeep : Palette.Muted, FontWeight.SemiBold);
        Grid.SetColumn(streak, 2);
        top.Children.Add(streak);

        var prompt = Ui.VStack(3,
            Ui.T(_quizType == "name" ? "在指板上找到目标音" : $"在 {keyLabel} 中找到", 11.5, Palette.Muted, FontWeight.Medium, wrap: false, alignment: TextAlignment.Center),
            Ui.Mono(_quizType == "name" ? targetName : $"{question.DegreeLabel} 级", 32, Palette.Ink, FontWeight.Bold, alignment: TextAlignment.Center),
            Ui.T(_quizType == "name" ? "任意八度均有效" : $"对应音名：{targetName}", 10.5, Palette.MutedLight, wrap: false, alignment: TextAlignment.Center));
        prompt.HorizontalAlignment = HorizontalAlignment.Center;
        prompt.Margin = new Thickness(0, 6, 0, 6);

        var progress = new LineProgress((_qIndex + (answered ? 1 : 0)) / (double)_questions.Count, Palette.Amber, Palette.PaperDeep, 4);
        _root.Children.Add(Ui.Card(Ui.VStack(8, top, prompt, progress), padding: 14, radius: 10));

        var board = new FretboardControl
        {
            Tuning = _tuning,
            RootPc = _rootPc,
            ScaleId = _scaleId,
            QuizMode = true,
            RevealedPc = _revealedPc,
            WrongCell = _wrongCell,
            Disabled = answered,
        };
        board.NoteClicked += OnQuizNote;
        _fbScroll = new ScrollViewer
        {
            Content = board,
            HorizontalScrollBarVisibility = Bounds.Width > 0 && Bounds.Width < 900 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        _root.Children.Add(new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4, 6, 4, 8),
            Child = _fbScroll,
        });

        if (_selected is { } selection)
        {
            var targetMidi = PreviewMidiForPc(question.TargetPc);
            var iconBox = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(6), Background = Palette.Brush(selection.Correct ? Palette.Success : Palette.Danger), Child = new IconControl(selection.Correct ? "check" : "x", 15, Palette.White, false, 2.5), VerticalAlignment = VerticalAlignment.Center };
            var clickedName = MusicTheory.DisplayPitchClass(selection.Pc, _rootPc, _scaleId);
            var title = selection.Correct
                ? (_quizType == "name" ? $"正确 · {targetName}" : $"正确 · {targetName} ({question.DegreeLabel} 级)")
                : $"错误 · 目标为 {targetName}";
            var detail = selection.Correct
                ? PositionSpoken(selection.String, selection.Fret)
                : $"已点选 {clickedName}（{PositionSpoken(selection.String, selection.Fret)}），绿色标注为正确位置。";
            var copy = Ui.VStack(2, Ui.T(title, 12.5, Palette.Ink, FontWeight.SemiBold), Ui.T(detail, 11.5, Palette.Muted));
            var actions = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
            if (!selection.Correct)
                actions.Children.Add(Ui.Btn("听目标音", "secondary", "volume", () => _services.PlayClip(_services.Synth.RenderSingleNote(targetMidi, Technique.Normal, 0.9, 0.82)), small: true));
            actions.Children.Add(Ui.Btn(_qIndex + 1 >= _questions.Count ? "查看结果" : "下一题", "primary", "arrow-right", GoNextQuestion, small: true, automationId: "quiz-next"));
            var feedback = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            Grid.SetColumn(iconBox, 0);
            Grid.SetColumn(copy, 1);
            Grid.SetColumn(actions, 2);
            feedback.Children.Add(iconBox);
            feedback.Children.Add(copy);
            feedback.Children.Add(actions);
            _root.Children.Add(new Border
            {
                Background = Palette.Brush(selection.Correct ? Palette.SuccessSoft : Palette.DangerSoft),
                BorderBrush = Palette.Brush(selection.Correct ? "#402C7A4B" : "#40C13B2E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(13),
                Child = feedback,
            });
        }
    }

    private int PreviewMidiForPc(int pc)
    {
        var positions = MusicTheory.FindFretPositions(pc, _tuning, 15);
        if (positions.Count == 0) return 60;
        return positions.Select(position => MusicTheory.NoteAt(position.String, position.Fret, _tuning).Midi).OrderBy(midi => Math.Abs(midi - 57)).First();
    }

    private void OnQuizNote(FretNote note)
    {
        if (_phase != "playing" || _selected is not null || _qIndex >= _questions.Count) return;
        var question = _questions[_qIndex];
        var correct = note.Pc == question.TargetPc;
        var nextStreak = correct ? _streak + 1 : 0;
        _selected = new QuizSelection(note.String, note.Fret, note.Pc, correct);
        _revealedPc = question.TargetPc;
        _wrongCell = correct ? null : $"{note.String}-{note.Fret}";
        _answers.Add(correct);
        if (correct) _correctCount += 1;
        _streak = nextStreak;
        _bestStreak = Math.Max(_bestStreak, nextStreak);
        var key = question.TargetPc.ToString();
        if (!_noteStats.TryGetValue(key, out var stat)) _noteStats[key] = stat = new NoteStat();
        if (correct) stat.Correct += 1;
        else stat.Wrong += 1;
        _services.PlayClip(_services.Synth.RenderSingleNote(note.Midi, Technique.Normal, 0.9, correct ? 0.82 : 0.62));
        Build();
    }

    private void GoNextQuestion()
    {
        if (_selected is null) return;
        if (_qIndex + 1 >= _questions.Count)
        {
            FinishQuiz();
            return;
        }
        _qIndex += 1;
        _selected = null;
        _revealedPc = null;
        _wrongCell = null;
        Build();
    }

    private void FinishQuiz()
    {
        _elapsed = Math.Max(1, Math.Round(_quizClock.Elapsed.TotalSeconds));
        _quizClock.Stop();
        _phase = "result";
        _services.Store.RecordAtlasRound(_correctCount, _questions.Count, _elapsed, _bestStreak, _quizType, _noteStats);
        _services.Toast($"寻音挑战完成 · {_correctCount}/{_questions.Count} 正确");
        Build();
    }

    private void BuildQuizResult()
    {
        var total = Math.Max(1, _questions.Count);
        var accuracy = _correctCount / (double)total;
        var ring = new ProgressRingControl
        {
            Value = accuracy, RingSize = 132, StrokeWidth = 8, Color = Palette.Amber, TrackColor = Palette.PaperDeep,
            CenterMain = _correctCount.ToString(), CenterSub = $"/ {total} 正确", MainSize = 36, MainColor = Palette.Ink, SubColor = Palette.Muted,
        };
        var weak = _noteStats.Where(pair => pair.Value.Wrong > 0).OrderByDescending(pair => pair.Value.Wrong).Select(pair => MusicTheory.DisplayPitchClass(int.Parse(pair.Key), _rootPc, _scaleId)).ToList();
        var copy = new StackPanel { Spacing = 8 };
        copy.Children.Add(Ui.T($"本轮完成 · {(_quizType == "name" ? "音名寻位" : "级数寻位")}", 18, Palette.Ink, FontWeight.SemiBold));
        var summary = $"{MusicTheory.ScaleLabel(_rootPc, _scaleId)} · 用时 {_elapsed:0} 秒。" + (weak.Count > 0 ? $"错误音符：{string.Join("、", weak.Take(4))}。" : "本轮无错题。");
        copy.Children.Add(Ui.T(summary, 12, Palette.Muted, lineHeight: 1.6, maxWidth: 560));

        var stats = new AdaptiveGrid { MinItemWidth = 100, MaxColumns = 4, ColumnSpacing = 8, RowSpacing = 8 };
        stats.Children.Add(ResultStat("正确率", $"{Math.Round(accuracy * 100)}%"));
        stats.Children.Add(ResultStat("最长连对", $"{_bestStreak} 题"));
        stats.Children.Add(ResultStat("用时", $"{_elapsed:0} 秒"));
        stats.Children.Add(ResultStat("历史最佳", $"{_services.State.AtlasProgress.BestScore}/10"));
        copy.Children.Add(stats);

        if (weak.Count > 0)
        {
            var weakRow = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 5 };
            weakRow.Children.Add(Ui.T("错题音名", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
            foreach (var name in weak) weakRow.Children.Add(Ui.Badge(name, "clay"));
            copy.Children.Add(weakRow);
        }
        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn("再来一轮", "primary", "rotate", () => StartQuiz(_quizType), automationId: "quiz-again"));
        actions.Children.Add(Ui.Btn("切换模式", "secondary", null, () => { _phase = "setup"; _selected = null; _revealedPc = null; _wrongCell = null; Build(); }, automationId: "quiz-change-type"));
        actions.Children.Add(Ui.Btn("练习曲库", "ghost", "arrow-right", () => _services.Navigate("/library")));
        copy.Children.Add(actions);

        var main = new SplitLayout { SideWidth = 160, Gap = 20, Breakpoint = 620, Children = { copy, new Border { Child = ring, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } } };
        _root.Children.Add(Ui.Card(main, padding: 20, radius: 10));
    }

    private static Control ResultStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 10.5, Palette.Muted, FontWeight.Medium, wrap: false), Ui.Mono(value, 16, Palette.Ink, FontWeight.Bold)), padding: 10, radius: 8, background: Palette.PaperSoft);
}
