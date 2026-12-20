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
        ("全指板", "全部", null),
        ("开放把位 0–4", "0–4", [0, 4]),
        ("第二把位 3–7", "3–7", [3, 7]),
        ("第三把位 5–9", "5–9", [5, 9]),
        ("第四把位 7–11", "7–11", [7, 11]),
        ("高把位 9–12", "9–12", [9, 12]),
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

        var modeButtons = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        modeButtons.Children.Add(Ui.Btn("探索指板", _mode == "explore" ? "primary" : "secondary", "compass", () => SetMode("explore"), small: true));
        modeButtons.Children.Add(Ui.Btn("寻音挑战", _mode == "quiz" ? "primary" : "secondary", "target", () => SetMode("quiz"), small: true));
        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        if (state.AtlasProgress.Rounds > 0)
            actions.Children.Add(Ui.BadgeWithIcon($"最佳 {state.AtlasProgress.BestScore}/10", "trophy", "sage"));
        actions.Children.Add(modeButtons);
        _root.Children.Add(Ui.PageTitle(
            "指板地图 · Fretboard Atlas",
            "指板地图",
            "不是背格子，是看懂音与音之间的关系。先找到根音，再用级数推相邻音——整张指板会慢慢连成一张网。",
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
            MinHeight = 38,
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
        var fields = new AdaptiveGrid { MinItemWidth = 138, MaxColumns = 3, ColumnSpacing = 11, RowSpacing = 10 };
        fields.Children.Add(Field("根音", BuildCombo(MusicTheory.Roots.Select(root => root.Name).ToList(), _rootPc, index =>
        {
            _rootPc = index;
            _services.Store.UpdateSettings(defaultRootPc: index);
            ResetQuiz();
            Build();
        }, "atlas-root")));
        fields.Children.Add(Field("音阶 / 调式", BuildCombo(MusicTheory.Scales.Select(scale => $"{scale.Name} · {scale.English}").ToList(), Array.IndexOf(MusicTheory.Scales, MusicTheory.ScaleById[_scaleId]), index =>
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
            var modeRow = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 7 };
            modeRow.Children.Add(Ui.T("指板上显示", 9.5, Palette.Muted, FontWeight.Bold, wrap: false));
            modeRow.Children.Add(Ui.Btn("音名", _labelMode == FretboardLabelMode.Note ? "primary" : "secondary", null, () => { _labelMode = FretboardLabelMode.Note; Build(); }, small: true, automationId: "atlas-label-note"));
            modeRow.Children.Add(Ui.Btn("级数", _labelMode == FretboardLabelMode.Degree ? "primary" : "secondary", null, () => { _labelMode = FretboardLabelMode.Degree; Build(); }, small: true, automationId: "atlas-label-degree"));
            modeRow.Children.Add(Ui.Btn("音程", _labelMode == FretboardLabelMode.Interval ? "primary" : "secondary", null, () => { _labelMode = FretboardLabelMode.Interval; Build(); }, small: true, automationId: "atlas-label-interval"));
            var outside = new CheckBox { Content = Ui.T("显示音阶外音", 11, Palette.InkSoft, FontWeight.SemiBold), IsChecked = _showOutside, Margin = new Thickness(8, 0, 0, 0) };
            AutomationProperties.SetAutomationId(outside, "atlas-outside-toggle");
            outside.IsCheckedChanged += (_, _) =>
            {
                if (_building) return;
                _showOutside = outside.IsChecked == true;
                Build();
            };
            modeRow.Children.Add(outside);
            content.Children.Add(Ui.Divider(2, 0));
            content.Children.Add(modeRow);

            var positions = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
            positions.Children.Add(Ui.T("把位", 9.5, Palette.Muted, FontWeight.Bold, wrap: false));
            for (var index = 0; index < PositionPresets.Length; index += 1)
            {
                var captured = index;
                positions.Children.Add(Ui.Btn(PositionPresets[index].Short, _positionIndex == index ? "amber" : "secondary", null, () =>
                {
                    _positionIndex = captured;
                    Build();
                }, small: true, automationId: $"atlas-position-{index}"));
            }
            content.Children.Add(positions);
        }
        else
        {
            content.Children.Add(Ui.Divider(2, 0));
            content.Children.Add(Ui.HStack(7, new IconControl("info", 14, Palette.AmberDeep), Ui.T($"挑战范围：{MusicTheory.ScaleLabel(_rootPc, _scaleId)} · {MusicTheory.Tunings[_tuning].Name} · 第 0–12 品。任意八度都算对。", 10.5, Palette.Muted, lineHeight: 1.5)));
        }
        return Ui.Card(content, padding: 14, radius: 20);
    }

    private static Control Field(string label, Control input) =>
        Ui.VStack(5, Ui.T(label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.6), input);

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
        var keyLabel = MusicTheory.ScaleLabel(_rootPc, _scaleId);
        var chips = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        for (var index = 0; index < pcs.Length; index += 1)
        {
            var pc = pcs[index];
            var isRoot = MusicTheory.NormalizePc(pc) == MusicTheory.NormalizePc(_rootPc);
            var chip = new Border
            {
                Background = Palette.Brush(isRoot ? Palette.Amber : Palette.Surface),
                BorderBrush = Palette.Brush(isRoot ? Palette.Amber : Palette.Line),
                BorderThickness = isRoot ? new Thickness(0) : new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 4),
                Child = Ui.HStack(4, Ui.T(MusicTheory.DisplayPitchClass(pc, _rootPc, _scaleId), 14, isRoot ? Palette.Forest : Palette.Ink, FontWeight.Medium, display: true, wrap: false), Ui.T(scale.Degrees[index], 8.5, isRoot ? Palette.Forest : Palette.Muted, FontWeight.Bold, wrap: false)),
            };
            chips.Children.Add(chip);
        }
        var copy = Ui.VStack(4,
            Ui.HStack(8, Ui.Display($"{MusicTheory.RootName(_rootPc)} {scale.Name}", 26, lineHeight: 30), Ui.Badge(scale.Mood, "amber")),
            Ui.T(scale.Description, 10.5, Palette.Muted, lineHeight: 1.65, maxWidth: 620));
        _root.Children.Add(new SplitLayout { SideWidth = 410, Gap = 16, Breakpoint = 760, Children = { copy, new Border { Child = chips, VerticalAlignment = VerticalAlignment.Center } } });

        var legend = new FlowPanel { HorizontalSpacing = 13, VerticalSpacing = 5 };
        legend.Children.Add(LegendDot("根音", Palette.Amber, false));
        legend.Children.Add(LegendDot("音阶内音", Palette.SurfaceStrong, true));
        legend.Children.Add(LegendDot("音阶外音", Palette.Transparent, false, true));
        var head = new FlowPanel { HorizontalSpacing = 14, VerticalSpacing = 5 };
        head.Children.Add(legend);
        head.Children.Add(Ui.HStack(4, new IconControl("volume", 13, Palette.AmberDeep), Ui.T("点击任意音，听一听它的位置", 9.5, Palette.Muted, wrap: false)));
        _root.Children.Add(head);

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
        _fbScroll = new ScrollViewer
        {
            Content = new Border { Background = Palette.Brush(Palette.Surface), BorderBrush = Palette.Brush(Palette.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(22), Child = board },
            HorizontalScrollBarVisibility = Bounds.Width > 0 && Bounds.Width < 900 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        _root.Children.Add(_fbScroll);

        _nowHost = new ContentControl { Content = BuildNowPanel() };
        _root.Children.Add(_nowHost);

        var notes = new AdaptiveGrid { MinItemWidth = 250, MaxColumns = 3, ColumnSpacing = 13, RowSpacing = 13 };
        notes.Children.Add(BuildTipsCard());
        notes.Children.Add(BuildPracticeCard(scale, pcs));
        notes.Children.Add(BuildFurtherCard());
        _root.Children.Add(notes);
    }

    private static Control LegendDot(string label, string color, bool outlined, bool dashed = false)
    {
        var dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = Palette.Brush(color), BorderBrush = Palette.Brush(outlined ? Palette.LineStrong : Palette.Transparent), BorderThickness = outlined ? new Thickness(1) : new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        if (dashed) dot.BorderBrush = Palette.Brush(Palette.MutedLight);
        return Ui.HStack(5, dot, Ui.T(label, 9.5, Palette.Muted, FontWeight.SemiBold, wrap: false));
    }

    private Control BuildNowPanel()
    {
        var note = _lastNote;
        var left = new FlowPanel { HorizontalSpacing = 11, VerticalSpacing = 5 };
        left.Children.Add(Ui.T("刚才听到", 9, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 0.6));
        if (note is null)
        {
            left.Children.Add(Ui.T("点击指板上的任意圆点，这里会告诉你它的音名、位置与级数。", 10.5, Palette.Muted, wrap: true));
        }
        else
        {
            left.Children.Add(Ui.Display(note.Label, 23, lineHeight: 25));
            var degree = MusicTheory.GetScaleDegreeLabel(note.Pc, _rootPc, _scaleId);
            var inScale = MusicTheory.IsInScale(note.Pc, _rootPc, _scaleId);
            var desc = $"{PositionSpoken(note.String, note.Fret)} · {(note.Pc == MusicTheory.NormalizePc(_rootPc) ? "根音" : inScale ? $"{degree} 级" : "音阶外音")}";
            left.Children.Add(Ui.T(desc, 10.5, Palette.Muted, wrap: false));
        }
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        content.Children.Add(left);
        if (note is not null)
        {
            var again = Ui.Btn("再听一次", "secondary", "volume", () => PlayNote(note), small: true);
            Grid.SetColumn(again, 1);
            again.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(again);
        }
        return new Border
        {
            Background = Palette.Brush(note is null ? Palette.PaperSoft : Palette.Surface),
            BorderBrush = Palette.Brush(note is null ? Palette.Line : Palette.LineStrong),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 10, 14, 10),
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
        fret == 0 ? $"第 {stringNumber} 弦空弦" : $"第 {stringNumber} 弦第 {fret} 品";

    private Control BuildTipsCard()
    {
        var list = new StackPanel { Spacing = 8 };
        void Tip(string number, string text)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("20,*"), ColumnSpacing = 6 };
            var n = Ui.T(number, 9.5, Palette.AmberDeep, FontWeight.SemiBold, display: true, wrap: false);
            n.VerticalAlignment = VerticalAlignment.Top;
            var body = Ui.T(text, 10.5, Palette.Muted, lineHeight: 1.65);
            Grid.SetColumn(body, 1);
            row.Children.Add(n);
            row.Children.Add(body);
            list.Children.Add(row);
        }
        Tip("01", "琥珀色是根音。先在一个把位里找到它，再用 3、5 级搭出和弦骨架。");
        Tip("02", "把位只是窗口，不是牢笼。先在一个窗口里弹稳，再向左右扩张一格。");
        Tip("03", "切换「级数」视图，把音名暂时忘掉：同一级在不同调里长着同一张脸。");
        return Ui.Card(Ui.VStack(9, Ui.Eyebrow("读图提示"), Ui.Display("先找根音，再找邻居", 21, lineHeight: 25), list), padding: 18, radius: 21);
    }

    private Control BuildPracticeCard(ScaleDef scale, int[] pcs)
    {
        var related = ExerciseLibrary.All.Where(exercise => exercise.RootPc == _rootPc && exercise.ScaleId == _scaleId).Take(2).ToList();
        if (related.Count == 0) related = ExerciseLibrary.All.Where(exercise => exercise.ScaleId == _scaleId).Take(2).ToList();
        if (related.Count == 0) related = ExerciseLibrary.All.Where(exercise => exercise.Featured).Take(2).ToList();
        var relatedPanel = new StackPanel { Spacing = 5 };
        foreach (var exercise in related)
        {
            var button = new Button
            {
                Background = Palette.Brush(Palette.Transparent), BorderThickness = new Thickness(0), Padding = new Thickness(0, 6, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = Ui.HStack(6, Ui.VStack(0, Ui.T($"《{exercise.Title}》", 10.5, Palette.Ink, FontWeight.Bold, wrap: false), Ui.T(exercise.Subtitle, 9, Palette.Muted, wrap: false)), Ui.Spacer(), new IconControl("chevron-right", 14, Palette.MutedLight)),
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            };
            button.Click += (_, _) => _services.Navigate($"/practice/{exercise.Id}");
            relatedPanel.Children.Add(button);
        }
        var play = Ui.Btn($"听一遍 {MusicTheory.RootName(_rootPc)} {scale.Name}", "amber", "play", () =>
        {
            _services.PlayClip(_services.Synth.RenderScale(scale.Intervals, _rootPc, 3));
        }, block: true);
        return Ui.Card(Ui.VStack(9,
            Ui.Eyebrow("Listen & Play"),
            Ui.Display("把这组音弹出来", 21, lineHeight: 25),
            Ui.T("先听一遍上行与下行，再把耳朵听到的颜色，和指板上的形状对上。", 10.5, Palette.Muted, lineHeight: 1.65),
            play,
            Ui.Divider(2, 0),
            Ui.T("配套练习", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.6),
            relatedPanel), padding: 18, radius: 21);
    }

    private Control BuildFurtherCard()
    {
        var links = new StackPanel { Spacing = 7 };
        links.Children.Add(LinkRow("chords", Palette.ForestSoft, "和弦词典 · CAGED 五型", "看形状、听和弦、记根音", () => _services.Navigate("/chords")));
        links.Children.Add(LinkRow("ear", Palette.AmberSoft, "耳力训练 · 音阶度数", "用耳朵验证你看到的级数", () => _services.Navigate("/ear?mode=degree")));
        return Ui.Card(Ui.VStack(9,
            Ui.Eyebrow("Go Further"),
            Ui.Display("把音阶放回和弦里", 21, lineHeight: 25),
            Ui.T("音阶不是孤立的格子。看懂 CAGED 五种和弦形状，就知道根音为什么总在这些地方出现。", 10.5, Palette.Muted, lineHeight: 1.65),
            links,
            Ui.Btn("准备好了？开始寻音挑战", "secondary", "target", () => SetMode("quiz"), block: true)), padding: 18, radius: 21);
    }

    private static Button LinkRow(string icon, string iconBg, string title, string sub, Action onClick)
    {
        var iconBox = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = Palette.Brush(iconBg), Child = new IconControl(icon, 15, Palette.InkSoft), VerticalAlignment = VerticalAlignment.Center };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 9 };
        Grid.SetColumn(iconBox, 0);
        var copy = Ui.VStack(0, Ui.T(title, 10.5, Palette.Ink, FontWeight.Bold, wrap: false), Ui.T(sub, 9, Palette.Muted, wrap: false));
        Grid.SetColumn(copy, 1);
        var arrow = new IconControl("arrow-right", 14, Palette.MutedLight);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(arrow, 2);
        row.Children.Add(iconBox);
        row.Children.Add(copy);
        row.Children.Add(arrow);
        var button = new Button
        {
            Background = Palette.Brush(Palette.SurfaceStrong), BorderBrush = Palette.Brush(Palette.Line), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(9), HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = row, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        button.Click += (_, _) => onClick();
        button.PointerEntered += (_, _) => button.BorderBrush = Palette.Brush(Palette.LineStrong);
        button.PointerExited += (_, _) => button.BorderBrush = Palette.Brush(Palette.Line);
        return button;
    }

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
        var state = _services.State;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        var copy = Ui.VStack(4, Ui.Eyebrow("Find the Note"), Ui.Display("先选一种寻音方式", 27, lineHeight: 31), Ui.T("10 道题，不限时。答错会标出正确位置；完成后自动记录成绩。不需要一次满分，只要每次都比上次快一点。", 10.5, Palette.Muted, lineHeight: 1.65, maxWidth: 620));
        head.Children.Add(copy);
        var best = Ui.Card(Ui.HStack(7, new IconControl("trophy", 16, Palette.AmberDeep), Ui.T($"最佳 {state.AtlasProgress.BestScore}/10", 11, Palette.AmberInk, FontWeight.Bold, wrap: false)), padding: 10, radius: 13, background: Palette.AmberSoft, border: null);
        best.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(best, 1);
        head.Children.Add(best);
        var types = new AdaptiveGrid { MinItemWidth = 250, MaxColumns = 2, ColumnSpacing = 11, RowSpacing = 11 };
        types.Children.Add(QuizTypeCard("name", "guitar", "音名寻位", "看到音名，在指板上找到它。从 12 个音名里随机抽 10 个，把「音名 → 位置」练成条件反射。"));
        types.Children.Add(QuizTypeCard("degree", "sparkles", "级数寻位", $"看到「5 级」「♭3 级」，在 {MusicTheory.ScaleLabel(_rootPc, _scaleId)} 里找到它。把音阶级数与指板位置连起来，即兴时才能想哪弹哪。"));
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 3, 0, 0) };
        foot.Children.Add(Ui.HStack(6, new IconControl("clock", 13, Palette.Muted), Ui.T("约 2 分钟 · 任意八度都算对", 10, Palette.Muted, wrap: false)));
        var start = Ui.Btn("开始 10 题挑战", "primary", "target", () => StartQuiz(_quizType), large: true);
        Grid.SetColumn(start, 1);
        foot.Children.Add(start);
        _root.Children.Add(Ui.Card(Ui.VStack(14, head, types, Ui.Divider(2, 0), foot), padding: 23, radius: 24));
    }

    private Button QuizTypeCard(string type, string icon, string title, string desc)
    {
        var active = _quizType == type;
        var iconBox = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = Palette.Brush(active ? Palette.Amber : Palette.Paper), Child = new IconControl(icon, 21, active ? Palette.Forest : Palette.InkSoft), VerticalAlignment = VerticalAlignment.Top };
        var copy = Ui.VStack(3, Ui.T(title, 13, Palette.Ink, FontWeight.Bold, wrap: false), Ui.T(desc, 10, Palette.Muted, lineHeight: 1.65));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 11 };
        Grid.SetColumn(iconBox, 0);
        Grid.SetColumn(copy, 1);
        row.Children.Add(iconBox);
        row.Children.Add(copy);
        var button = new Button
        {
            Background = Palette.Brush(active ? "#FFFAF2" : Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(active ? Palette.AmberDeep : Palette.Line),
            BorderThickness = new Thickness(active ? 1.6 : 1),
            CornerRadius = new CornerRadius(18), Padding = new Thickness(15),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = row, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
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
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 10 };
        var count = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        count.Children.Add(Ui.T("第 ", 10.5, Palette.Muted, FontWeight.Bold, wrap: false));
        count.Children.Add(Ui.Display((_qIndex + 1).ToString(), 18, lineHeight: 20));
        count.Children.Add(Ui.T($" / {_questions.Count} 题", 10.5, Palette.Muted, FontWeight.Bold, wrap: false));
        top.Children.Add(count);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        for (var index = 0; index < _questions.Count; index += 1)
        {
            var color = index < _answers.Count ? (_answers[index] ? Palette.Success : Palette.Danger) : index == _qIndex ? Palette.Amber : Palette.Line;
            dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Palette.Brush(color), VerticalAlignment = VerticalAlignment.Center });
        }
        Grid.SetColumn(dots, 1);
        top.Children.Add(dots);
        var streak = Ui.HStack(4, new IconControl("sparkles", 12, _streak >= 2 ? Palette.AmberDeep : Palette.Muted), Ui.T($"连对 {_streak}", 10, _streak >= 2 ? Palette.AmberDeep : Palette.Muted, FontWeight.Bold, wrap: false));
        Grid.SetColumn(streak, 2);
        top.Children.Add(streak);
        var prompt = Ui.VStack(2,
            Ui.T(_quizType == "name" ? "在指板上找到这个音" : $"在 {keyLabel} 里，找到", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false, alignment: TextAlignment.Center),
            Ui.Display(_quizType == "name" ? targetName : $"{question.DegreeLabel} 级", 42, lineHeight: 48),
            Ui.T(_quizType == "name" ? "任意八度都算对 · 点击你认为正确的位置" : $"这个级数的音是 {targetName} · 任意八度都算对", 9.5, Palette.MutedLight, wrap: false));
        prompt.HorizontalAlignment = HorizontalAlignment.Center;
        prompt.Margin = new Thickness(0, 8, 0, 8);
        var progress = new LineProgress((_qIndex + (answered ? 1 : 0)) / (double)_questions.Count, Palette.Forest, Palette.Line, 4);
        var hud = Ui.Card(Ui.VStack(8, top, prompt, progress), padding: 14, radius: 20);
        _root.Children.Add(hud);

        var head = new FlowPanel { HorizontalSpacing = 14, VerticalSpacing = 5 };
        head.Children.Add(Ui.HStack(5, new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = Palette.Brush("#1A183B2D"), BorderBrush = Palette.Brush("#4D183B2D"), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center }, Ui.T("音名已隐藏", 9.5, Palette.Muted, FontWeight.SemiBold, wrap: false)));
        head.Children.Add(Ui.T(answered ? "答案已标出，看看绿色位置" : "凭记忆点击位置 · 不确定也没关系，先选一个最像的", 9.5, Palette.Muted, wrap: false));
        _root.Children.Add(head);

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
            Content = new Border { Background = Palette.Brush(Palette.Surface), BorderBrush = Palette.Brush(Palette.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(22), Child = board },
            HorizontalScrollBarVisibility = Bounds.Width > 0 && Bounds.Width < 900 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        _root.Children.Add(_fbScroll);

        if (_selected is { } selection)
        {
            var targetMidi = PreviewMidiForPc(question.TargetPc);
            var iconBox = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Palette.Brush(selection.Correct ? Palette.Success : Palette.Danger), Child = new IconControl(selection.Correct ? "check" : "x", 17, Palette.Cream, false, 2.6), VerticalAlignment = VerticalAlignment.Top };
            var clickedName = MusicTheory.DisplayPitchClass(selection.Pc, _rootPc, _scaleId);
            var title = selection.Correct
                ? (_quizType == "name" ? $"答对了，这里就是 {targetName}。" : $"答对了，{targetName} 是 {keyLabel} 的 {question.DegreeLabel} 级。")
                : "还差一点，看看绿色标出的位置。";
            var detail = selection.Correct
                ? $"{PositionSpoken(selection.String, selection.Fret)} · 记住这个形状，下一题继续。"
                : $"你点的是 {clickedName}（{PositionSpoken(selection.String, selection.Fret)}），目标是 {targetName}。";
            var copy = Ui.VStack(2, Ui.T(title, 11.5, Palette.Ink, FontWeight.Bold, lineHeight: 1.5), Ui.T(detail, 10, Palette.Muted, lineHeight: 1.55));
            var actions = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
            if (!selection.Correct)
                actions.Children.Add(Ui.Btn("听目标音", "ghost", "volume", () => _services.PlayClip(_services.Synth.RenderSingleNote(targetMidi, Technique.Normal, 0.9, 0.82)), small: true));
            actions.Children.Add(Ui.Btn(_qIndex + 1 >= _questions.Count ? "查看结果" : "下一题", "primary", "arrow-right", GoNextQuestion, small: true, automationId: "quiz-next"));
            var feedback = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            Grid.SetColumn(iconBox, 0);
            Grid.SetColumn(copy, 1);
            Grid.SetColumn(actions, 2);
            feedback.Children.Add(iconBox);
            feedback.Children.Add(copy);
            feedback.Children.Add(actions);
            _root.Children.Add(new Border { Background = Palette.Brush(selection.Correct ? Palette.SuccessSoft : "#F8E9E3"), BorderBrush = Palette.Brush(selection.Correct ? "#403C7858" : "#33AD4A3B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(13), Child = feedback });
        }
        else
        {
            var hint = Ui.HStack(6, new IconControl("info", 13, Palette.Muted), Ui.T("答案提交后会立即显示正确位置，不需要赶时间。", 10, Palette.Muted, wrap: false));
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            _root.Children.Add(hint);
        }
    }

    private int PreviewMidiForPc(int pc)
    {
        var positions = MusicTheory.FindFretPositions(pc, _tuning, 12);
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
        _services.Toast($"寻音挑战完成 · {_correctCount}/{_questions.Count} 正确，已记录");
        Build();
    }

    private void BuildQuizResult()
    {
        var total = Math.Max(1, _questions.Count);
        var accuracy = _correctCount / (double)total;
        var message = accuracy >= 0.9 ? "指板开始听你的了。" : accuracy >= 0.7 ? "位置感正在成形。" : accuracy >= 0.5 ? "路线已经出现，再多走几遍。" : "慢一点，先把根音找稳。";
        var ring = new ProgressRingControl
        {
            Value = accuracy, RingSize = 178, StrokeWidth = 10, Color = Palette.Amber, TrackColor = "#1A183B2D",
            CenterMain = _correctCount.ToString(), CenterSub = $"/ {total} 正确", MainSize = 52, MainColor = Palette.Ink, SubColor = Palette.Muted,
        };
        var weak = _noteStats.Where(pair => pair.Value.Wrong > 0).OrderByDescending(pair => pair.Value.Wrong).Select(pair => MusicTheory.DisplayPitchClass(int.Parse(pair.Key), _rootPc, _scaleId)).ToList();
        var copy = new StackPanel { Spacing = 7 };
        copy.Children.Add(Ui.Eyebrow("Round Complete"));
        copy.Children.Add(Ui.Display(message, 34, lineHeight: 38));
        var summary = $"{(_quizType == "name" ? "音名寻位" : "级数寻位")} · {MusicTheory.ScaleLabel(_rootPc, _scaleId)} · 用时 {_elapsed:0} 秒。" + (weak.Count > 0 ? $"这一轮最需要再认一认的是 {string.Join("、", weak.Take(3))}。" : "这一轮没有明显薄弱音，试试换一个调性再来。");
        copy.Children.Add(Ui.T(summary, 10.5, Palette.Muted, lineHeight: 1.7, maxWidth: 560));
        var stats = new AdaptiveGrid { MinItemWidth = 100, MaxColumns = 4, ColumnSpacing = 7, RowSpacing = 7 };
        stats.Children.Add(ResultStat("正确率", $"{Math.Round(accuracy * 100)}%"));
        stats.Children.Add(ResultStat("最长连对", $"{_bestStreak} 题"));
        stats.Children.Add(ResultStat("本轮用时", $"{_elapsed:0} 秒"));
        stats.Children.Add(ResultStat("历史最佳", $"{_services.State.AtlasProgress.BestScore}/10"));
        copy.Children.Add(stats);
        if (weak.Count > 0)
        {
            var weakRow = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 5 };
            weakRow.Children.Add(Ui.T("需要再认一认", 9, Palette.Muted, FontWeight.Bold, wrap: false));
            foreach (var name in weak) weakRow.Children.Add(Ui.Badge(name, "clay"));
            copy.Children.Add(weakRow);
        }
        var actions = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 7 };
        actions.Children.Add(Ui.Btn("再来一轮", "primary", "rotate", () => StartQuiz(_quizType), automationId: "quiz-again"));
        actions.Children.Add(Ui.Btn("换个题型", "secondary", null, () => { _phase = "setup"; _selected = null; _revealedPc = null; _wrongCell = null; Build(); }, automationId: "quiz-change-type"));
        actions.Children.Add(Ui.Btn("去跟练", "ghost", "arrow-right", () => _services.Navigate("/library")));
        copy.Children.Add(actions);
        var main = new SplitLayout { SideWidth = 210, Gap = 24, Breakpoint = 620, Children = { new Border { Child = ring, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, copy } };
        _root.Children.Add(Ui.Card(main, padding: 24, radius: 24));
    }

    private static Control ResultStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 8.5, Palette.Muted, FontWeight.Bold, wrap: false), Ui.Display(value, 18, lineHeight: 21)), padding: 9, radius: 12, background: Palette.SurfaceStrong);
}
