using System.Diagnostics;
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
/// CAGED 系统：0–15 品五型地图 + 所选指型详图，下方为 5 题记忆自测。
/// </summary>
public sealed class CagedPage : UserControl
{
    private static readonly IReadOnlyList<CagedShape> Shapes = ChordLibrary.CagedCMajor;
    private static readonly int[] StartFrets = [0, 3, 5, 8, 10];

    private sealed record QuizQuestion(int ShapeIndex);

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Spacing = 14 };
    private readonly Stopwatch _quizClock = new();
    private readonly List<bool> _answers = new();

    private ContentControl? _bestHost;
    private ContentControl? _chipsHost;
    private ContentControl? _detailHost;
    private ContentControl? _quizHost;
    private ScrollViewer? _mapScroll;
    private CagedMapControl? _map;
    private Control? _header;

    private int _selectedIndex;

    private string _phase = "idle";
    private string _quizMode = "shape";
    private string _roundMode = "shape";
    private List<QuizQuestion> _questions = new();
    private int _qIndex;
    private int? _pickedIndex;
    private int _correctCount;
    private int _streak;
    private int _bestStreak;
    private double _elapsed;
    private bool _recorded;
    private int[]? _lastOrder;

    public CagedPage(AppServices services)
    {
        _services = services;
        AutomationProperties.SetAutomationId(_root, "caged-page");
        Content = _root;
        Build();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_mapScroll is null) return;
        var auto = e.NewSize.Width > 0 && e.NewSize.Width < 800;
        var target = auto ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        if (_mapScroll.HorizontalScrollBarVisibility == target) return;
        _mapScroll.HorizontalScrollBarVisibility = target;
        if (auto) EnsureShapeVisible(_selectedIndex);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _quizClock.Stop();
        _services.StopAudio();
    }

    private void Build()
    {
        _root.Children.Clear();
        _header = BuildHeader();
        _root.Children.Add(_header);
        _root.Children.Add(BuildMapCard());
        _root.Children.Add(BuildFullNeckStrip());
        _quizHost = new ContentControl();
        _root.Children.Add(_quizHost);
        RebuildQuiz();
    }

    private Control BuildHeader()
    {
        _bestHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        RefreshBestBadge();
        return Ui.PageTitle(
            string.Empty,
            "CAGED 系统",
            "C 大三和弦在 0–15 品的五种可移动指型（C → A → G → E → D）。",
            _bestHost);
    }

    private void RefreshBestBadge()
    {
        if (_bestHost is null) return;
        var progress = _services.State.CagedProgress;
        if (progress.Rounds <= 0)
        {
            _bestHost.Content = null;
            return;
        }
        var badge = Ui.BadgeWithIcon($"最佳 {progress.BestScore}/5", "trophy", "sage");
        AutomationProperties.SetAutomationId(badge, "caged-best");
        AutomationProperties.SetName(badge, $"CAGED 记忆历史最佳 {progress.BestScore}/5");
        _bestHost.Content = badge;
    }

    private Control BuildMapCard()
    {
        _chipsHost = new ContentControl();
        RebuildChips();

        var legend = new FlowPanel
        {
            HorizontalSpacing = 12,
            VerticalSpacing = 4,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        legend.Children.Add(LegendDot("根音 C", Palette.Amber, false));
        legend.Children.Add(LegendDot("和弦音 E / G", "#F4F2EC", true));

        var head = new SplitLayout { SideWidth = 220, Gap = 12, Breakpoint = 620, Children = { _chipsHost, legend } };

        _map = new CagedMapControl { SelectedIndex = _selectedIndex, HorizontalAlignment = HorizontalAlignment.Stretch };
        _map.ShapeSelected += SelectShape;
        _mapScroll = new ScrollViewer
        {
            Content = _map,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 2, 0, 2),
        };

        _detailHost = new ContentControl();
        RebuildDetail();

        return Ui.Card(Ui.VStack(10, head, _mapScroll, Ui.Divider(2, 2), _detailHost), padding: 16, radius: 10);
    }

    private void RebuildChips()
    {
        if (_chipsHost is null) return;
        var row = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        for (var i = 0; i < Shapes.Count; i += 1)
        {
            var index = i;
            var shape = Shapes[i];
            var chip = Ui.Btn(shape.Shape, i == _selectedIndex ? "amber" : "secondary", null, () => SelectShape(index), small: true, automationId: $"caged-shape-{LetterOf(shape)}");
            AutomationProperties.SetName(chip, $"查看 {shape.Shape}，{shape.Position}");
            row.Children.Add(chip);
        }
        _chipsHost.Content = row;
    }

    private void RebuildDetail()
    {
        if (_detailHost is null) return;
        var shape = Shapes[_selectedIndex];

        var diagram = new ChordDiagramControl
        {
            Frets = shape.Frets,
            Fingers = shape.Fingers,
            Barre = shape.Barre,
            RootPc = 0,
            Tuning = TuningId.Standard,
            ShowFingers = true,
            DiagramWidth = 126,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var plate = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 8, 8, 6),
            Child = diagram,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var nameRow = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 4 };
        nameRow.Children.Add(Ui.T(shape.Shape, 20, Palette.Ink, FontWeight.SemiBold, wrap: false));
        nameRow.Children.Add(Ui.Badge(shape.Position, "amber"));

        var rootRow = Ui.HStack(6,
            new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = Palette.Brush(Palette.Amber), VerticalAlignment = VerticalAlignment.Center },
            Ui.T($"根音：{RootPositionsText(shape)}", 12, Palette.InkSoft, FontWeight.Medium));

        var practice = Ui.Btn("练这一型", "primary", "arrow-right", () => _services.Navigate($"/practice/{shape.Id}-shape"), automationId: "caged-practice-shape");
        AutomationProperties.SetName(practice, $"练这一型：{shape.Shape}，{shape.Position}");
        var listen = Ui.Btn("试听", "secondary", "volume", () => PlayShape(shape), automationId: "caged-shape-listen");
        AutomationProperties.SetName(listen, $"试听 {shape.Shape} C 大三和弦");
        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        actions.Children.Add(practice);
        actions.Children.Add(listen);

        var copy = Ui.VStack(6,
            nameRow,
            Ui.T("C 大三和弦 · 标准调弦", 11.5, Palette.Muted, wrap: false),
            rootRow,
            actions);
        copy.VerticalAlignment = VerticalAlignment.Center;

        _detailHost.Content = new SplitLayout { SideWidth = 156, Gap = 20, Breakpoint = 560, Children = { copy, plate } };
    }

    private void SelectShape(int index)
    {
        if (index < 0 || index >= Shapes.Count || index == _selectedIndex) return;
        _selectedIndex = index;
        _services.StopAudio();
        if (_map is not null) _map.SelectedIndex = index;
        RebuildChips();
        RebuildDetail();
        EnsureShapeVisible(index);
    }

    private void EnsureShapeVisible(int index)
    {
        if (_mapScroll is null || _map is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_mapScroll is null || _map is null) return;
            var viewport = _mapScroll.Viewport.Width;
            var extent = _mapScroll.Extent.Width;
            if (viewport <= 0 || extent <= viewport + 1) return;
            var target = Math.Clamp(_map.CenterXOf(index) - viewport / 2, 0, extent - viewport);
            _mapScroll.Offset = new Vector(target, _mapScroll.Offset.Y);
        }, DispatcherPriority.Background);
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

    private static string LetterOf(CagedShape shape)
    {
        if (shape.Id.StartsWith("caged-", StringComparison.Ordinal) && shape.Id.Length > "caged-".Length)
            return shape.Id["caged-".Length..].ToLowerInvariant();
        return shape.Shape.Length > 0 ? shape.Shape[..1].ToLowerInvariant() : "c";
    }

    private static string RootPositionsText(CagedShape shape)
    {
        var positions = new List<string>();
        for (var index = 0; index < shape.Frets.Length && index < 6; index += 1)
        {
            var fret = shape.Frets[index];
            if (fret < 0) continue;
            var stringNumber = 6 - index;
            if (MusicTheory.NoteAt(stringNumber, fret, TuningId.Standard).Pc != MusicTheory.NormalizePc(0)) continue;
            positions.Add(fret == 0 ? $"{stringNumber} 弦空弦" : $"{stringNumber} 弦 {fret} 品");
        }
        return positions.Count == 0 ? "—" : string.Join("、", positions);
    }

    private static int[] ShapeMidis(CagedShape shape)
    {
        var midis = new List<int>(6);
        for (var index = 0; index < shape.Frets.Length && index < 6; index += 1)
        {
            var fret = shape.Frets[index];
            if (fret < 0) continue;
            midis.Add(MusicTheory.FretMidi(6 - index, fret, TuningId.Standard));
        }
        return midis.ToArray();
    }

    private void PlayShape(CagedShape shape)
    {
        var midis = ShapeMidis(shape);
        if (midis.Length == 0) return;
        _services.StopAudio();
        _services.PlayClip(_services.Synth.RenderChord(midis, false));
    }

    private Control BuildFullNeckStrip()
    {
        var copy = Ui.VStack(1,
            Ui.T("五型贯通练习", 13.5, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.T("沿琴颈依次串接 C → A → G → E → D 五个把位", 11.5, Palette.Muted, wrap: true));
        copy.VerticalAlignment = VerticalAlignment.Center;
        var go = Ui.HStack(4, Ui.T("开始跟练", 12, Palette.AmberDeep, FontWeight.SemiBold, wrap: false), new IconControl("arrow-right", 14, Palette.AmberDeep));
        go.VerticalAlignment = VerticalAlignment.Center;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(copy, 0);
        Grid.SetColumn(go, 1);
        row.Children.Add(copy);
        row.Children.Add(go);

        var button = new Button
        {
            Content = row,
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            MinHeight = 0,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, "caged-full-neck");
        AutomationProperties.SetName(button, "五型贯通：把 C→A→G→E→D 连成一条上行线，去跟练");
        button.Click += (_, _) => _services.Navigate("/practice/caged-full-neck");
        button.PointerEntered += (_, _) => button.BorderBrush = Palette.Brush(Palette.Amber);
        button.PointerExited += (_, _) => button.BorderBrush = Palette.Brush(Palette.Line);
        return button;
    }

    // ---------------------------------------------------------------------
    //  Recall quiz
    // ---------------------------------------------------------------------

    private void RebuildQuiz()
    {
        if (_quizHost is null) return;
        _quizHost.Content = _phase switch
        {
            "playing" => BuildQuizPlaying(),
            "result" => BuildQuizResult(),
            _ => BuildQuizIdle(),
        };
    }

    private Control BuildQuizIdle()
    {
        var copy = Ui.VStack(4,
            Ui.T("记忆自测", 16, Palette.Ink, FontWeight.SemiBold),
            Ui.T("每轮 5 题，覆盖全部五型，随机顺序出题并记录成绩。", 12, Palette.Muted, lineHeight: 1.55, maxWidth: 540));

        var modeRow = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        modeRow.Children.Add(Ui.T("题型", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
        modeRow.Children.Add(Ui.Btn("认形状", _quizMode == "shape" ? "primary" : "secondary", null, () => SetQuizMode("shape"), small: true, automationId: "caged-quiz-mode-shape"));
        modeRow.Children.Add(Ui.Btn("记位置", _quizMode == "position" ? "primary" : "secondary", null, () => SetQuizMode("position"), small: true, automationId: "caged-quiz-mode-position"));

        var side = Ui.VStack(8,
            modeRow,
            Ui.Btn("开始自测", "amber", "target", () => StartQuiz(_quizMode), block: true, automationId: "caged-quiz-start"),
            Ui.T(_quizMode == "shape" ? "看和弦图判断指型" : "看指型名称回忆起始品位", 10.5, Palette.MutedLight, wrap: true, alignment: TextAlignment.Center));

        return Ui.Card(new SplitLayout { SideWidth = 230, Gap = 20, Breakpoint = 640, Children = { copy, side } }, padding: 16, radius: 10);
    }

    private void SetQuizMode(string mode)
    {
        if (_phase != "idle") return;
        var next = mode == "position" ? "position" : "shape";
        if (next == _quizMode) return;
        _quizMode = next;
        RebuildQuiz();
    }

    private Control BuildQuizPlaying()
    {
        var question = _questions[_qIndex];
        var shape = Shapes[question.ShapeIndex];
        var answered = _pickedIndex is not null;
        var isShapeMode = _quizMode == "shape";

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        top.Children.Add(Ui.Mono($"{_qIndex + 1} / {_questions.Count}", 13, Palette.Ink, FontWeight.Bold));

        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < _questions.Count; i += 1)
        {
            var color = i < _answers.Count ? (_answers[i] ? Palette.Success : Palette.Danger) : i == _qIndex ? Palette.Amber : Palette.Line;
            dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(2), Background = Palette.Brush(color), VerticalAlignment = VerticalAlignment.Center });
        }
        Grid.SetColumn(dots, 1);
        top.Children.Add(dots);

        var streak = Ui.Mono($"连对 {_streak}", 11, _streak >= 2 ? Palette.AmberDeep : Palette.Muted, FontWeight.SemiBold);
        Grid.SetColumn(streak, 2);
        top.Children.Add(streak);

        var progress = new LineProgress((_qIndex + (answered ? 1 : 0)) / (double)_questions.Count, Palette.Amber, Palette.PaperDeep, 4);

        var prompt = new StackPanel { Orientation = Orientation.Vertical, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 2) };
        if (isShapeMode)
        {
            prompt.Children.Add(Ui.T("判断当前 CAGED 指型", 16, Palette.Ink, FontWeight.SemiBold, alignment: TextAlignment.Center));
            var diagram = new ChordDiagramControl
            {
                Frets = shape.Frets,
                Fingers = shape.Fingers,
                Barre = shape.Barre,
                RootPc = 0,
                Tuning = TuningId.Standard,
                ShowFingers = true,
                DiagramWidth = 140,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            prompt.Children.Add(new Border
            {
                Background = Palette.Brush(Palette.PaperSoft),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = diagram,
            });
            prompt.Children.Add(Ui.T("C 大三和弦 · 标准调弦", 10.5, Palette.MutedLight, wrap: false, alignment: TextAlignment.Center));
        }
        else
        {
            prompt.Children.Add(Ui.T($"C 大调 {shape.Shape} 从第几品开始？", 17, Palette.Ink, FontWeight.SemiBold, alignment: TextAlignment.Center));
            prompt.Children.Add(Ui.T("选择该把位区间的起始品位", 11, Palette.MutedLight, wrap: true, alignment: TextAlignment.Center));
        }

        var options = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        for (var i = 0; i < Shapes.Count && i < StartFrets.Length; i += 1)
        {
            var index = i;
            var label = isShapeMode ? Shapes[i].Shape : $"{StartFrets[i]} 品";
            options.Children.Add(BuildOption(index, label, answered, _pickedIndex == i, i == question.ShapeIndex));
        }

        var body = new StackPanel { Orientation = Orientation.Vertical, Spacing = 10 };
        body.Children.Add(top);
        body.Children.Add(progress);
        body.Children.Add(prompt);
        body.Children.Add(options);
        if (answered) body.Children.Add(BuildFeedback(question, _pickedIndex == question.ShapeIndex));

        return Ui.Card(body, padding: 16, radius: 10);
    }

    private Button BuildOption(int index, string label, bool answered, bool picked, bool correct)
    {
        string bg, fg, border;
        if (!answered)
        {
            bg = Palette.Surface;
            fg = Palette.Ink;
            border = Palette.LineStrong;
        }
        else if (correct)
        {
            bg = Palette.Success;
            fg = Palette.White;
            border = Palette.Success;
        }
        else if (picked)
        {
            bg = Palette.Danger;
            fg = Palette.White;
            border = Palette.Danger;
        }
        else
        {
            bg = Palette.Surface;
            fg = Palette.Muted;
            border = Palette.Line;
        }

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (answered && correct) content.Children.Add(new IconControl("check", 13, fg, false, 2.4));
        else if (answered && picked) content.Children.Add(new IconControl("x", 13, fg, false, 2.4));
        content.Children.Add(Ui.T(label, 13, fg, FontWeight.SemiBold, wrap: false));

        var button = new Button
        {
            Content = content,
            Background = Palette.Brush(bg),
            BorderBrush = Palette.Brush(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(16, 9),
            MinHeight = 40,
            MinWidth = 74,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Opacity = answered && !correct && !picked ? 0.5 : 1,
        };
        if (!answered)
        {
            button.PointerEntered += (_, _) =>
            {
                button.Background = Palette.Brush(Palette.PaperSoft);
                button.BorderBrush = Palette.Brush(Palette.Amber);
            };
            button.PointerExited += (_, _) =>
            {
                button.Background = Palette.Brush(Palette.Surface);
                button.BorderBrush = Palette.Brush(Palette.LineStrong);
            };
            button.Click += (_, _) => PickOption(index);
        }
        AutomationProperties.SetAutomationId(button, $"caged-quiz-option-{index}");
        AutomationProperties.SetName(button, answered
            ? correct ? $"{label}，正确答案" : picked ? $"{label}，你选的答案，错误" : label
            : label);
        return button;
    }

    private Control BuildFeedback(QuizQuestion question, bool correct)
    {
        var shape = Shapes[question.ShapeIndex];
        var isShapeMode = _quizMode == "shape";
        var picked = _pickedIndex ?? -1;
        var pickedLabel = isShapeMode
            ? picked >= 0 && picked < Shapes.Count ? Shapes[picked].Shape : "—"
            : picked >= 0 && picked < StartFrets.Length ? $"{StartFrets[picked]} 品" : "—";

        string title, detail;
        if (isShapeMode)
        {
            title = correct ? $"正确 · {shape.Shape}" : $"正确答案：{shape.Shape}（已选 {pickedLabel}）";
            detail = $"{shape.Position} · 根音：{RootPositionsText(shape)}";
        }
        else
        {
            var start = StartFrets[question.ShapeIndex];
            title = correct ? $"正确 · {shape.Shape} 起始于第 {start} 品" : $"正确答案：{shape.Shape} 起始于第 {start} 品";
            detail = $"把位 {shape.Position} · 根音：{RootPositionsText(shape)}";
        }

        var iconBox = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(6),
            Background = Palette.Brush(correct ? Palette.Success : Palette.Danger),
            Child = new IconControl(correct ? "check" : "x", 15, Palette.White, false, 2.5),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var copy = Ui.VStack(2,
            Ui.T(title, 12.5, Palette.Ink, FontWeight.SemiBold),
            Ui.T(detail, 11.5, Palette.Muted));
        var nextLabel = _qIndex + 1 >= _questions.Count ? "查看结果" : "下一题";
        var next = Ui.Btn(nextLabel, "primary", "arrow-right", GoNext, small: true, automationId: "caged-quiz-next");
        next.VerticalAlignment = VerticalAlignment.Center;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        grid.Children.Add(iconBox);
        Grid.SetColumn(copy, 1);
        grid.Children.Add(copy);
        Grid.SetColumn(next, 2);
        grid.Children.Add(next);

        return new Border
        {
            Background = Palette.Brush(correct ? Palette.SuccessSoft : Palette.DangerSoft),
            BorderBrush = Palette.Brush(correct ? "#402C7A4B" : "#40C13B2E"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 4, 0, 0),
            Child = grid,
        };
    }

    private void StartQuiz(string mode)
    {
        _quizMode = mode == "position" ? "position" : "shape";
        _roundMode = _quizMode;
        _questions = BuildQuestions();
        _qIndex = 0;
        _answers.Clear();
        _pickedIndex = null;
        _correctCount = 0;
        _streak = 0;
        _bestStreak = 0;
        _elapsed = 0;
        _recorded = false;
        _quizClock.Restart();
        _phase = "playing";
        _services.StopAudio();
        RebuildQuiz();
    }

    private List<QuizQuestion> BuildQuestions()
    {
        int[] order;
        var attempts = 0;
        do
        {
            order = [0, 1, 2, 3, 4];
            Random.Shared.Shuffle(order);
            attempts += 1;
        }
        while (attempts < 8 && _lastOrder is not null && order.SequenceEqual(_lastOrder));
        _lastOrder = order;
        return order.Select(index => new QuizQuestion(index)).ToList();
    }

    private void PickOption(int optionIndex)
    {
        if (_phase != "playing" || _pickedIndex is not null || _qIndex < 0 || _qIndex >= _questions.Count) return;
        if (optionIndex < 0 || optionIndex >= Shapes.Count) return;
        var correct = optionIndex == _questions[_qIndex].ShapeIndex;
        _pickedIndex = optionIndex;
        _answers.Add(correct);
        if (correct)
        {
            _correctCount += 1;
            _streak += 1;
            _bestStreak = Math.Max(_bestStreak, _streak);
        }
        else
        {
            _streak = 0;
        }
        RebuildQuiz();
    }

    private void GoNext()
    {
        if (_phase != "playing" || _pickedIndex is null) return;
        if (_qIndex + 1 >= _questions.Count)
        {
            FinishQuiz();
            return;
        }
        _qIndex += 1;
        _pickedIndex = null;
        RebuildQuiz();
    }

    private void FinishQuiz()
    {
        if (_phase != "playing" || _recorded) return;
        _recorded = true;
        _quizClock.Stop();
        _elapsed = Math.Max(1, Math.Round(_quizClock.Elapsed.TotalSeconds));
        var total = Math.Max(1, _questions.Count);
        _phase = "result";
        _services.Store.RecordCagedRound(_correctCount, total, _elapsed, _bestStreak, _roundMode);
        _services.Toast($"CAGED 自测完成 · {_correctCount}/{total} 正确");
        RefreshBestBadge();
        RebuildQuiz();
        Dispatcher.UIThread.Post(() => _quizHost?.BringIntoView(), DispatcherPriority.Background);
    }

    private Control BuildQuizResult()
    {
        var total = Math.Max(1, _questions.Count);
        var accuracy = _correctCount / (double)total;
        var best = _services.State.CagedProgress.BestScore;

        var ring = new ProgressRingControl
        {
            Value = accuracy,
            RingSize = 104,
            StrokeWidth = 7,
            Color = Palette.Amber,
            TrackColor = Palette.PaperDeep,
            CenterMain = _correctCount.ToString(),
            CenterSub = $"/ {total}",
            MainSize = 30,
            MainColor = Palette.Ink,
            SubColor = Palette.Muted,
        };
        var headCopy = Ui.VStack(4,
            Ui.T($"本轮完成 · {ModeLabel(_roundMode)}", 17, Palette.Ink, FontWeight.SemiBold),
            Ui.T($"答对 {_correctCount} / {total} 题 · 用时 {_elapsed:0} 秒", 12, Palette.Muted));
        headCopy.VerticalAlignment = VerticalAlignment.Center;

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16 };
        head.Children.Add(new Border { Child = ring, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left });
        Grid.SetColumn(headCopy, 1);
        head.Children.Add(headCopy);

        var stats = new AdaptiveGrid { MinItemWidth = 80, MaxColumns = 4, ColumnSpacing = 8, RowSpacing = 8, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        stats.Children.Add(ResultStat("答对", $"{_correctCount} / {total}"));
        stats.Children.Add(ResultStat("连对", $"{_bestStreak} 题"));
        stats.Children.Add(ResultStat("用时", $"{_elapsed:0} 秒"));
        stats.Children.Add(ResultStat("历史最佳", $"{best} / 5"));

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8, Margin = new Thickness(0, 2, 0, 0) };
        actions.Children.Add(Ui.Btn("再来一轮", "primary", "rotate", () => StartQuiz(_roundMode), automationId: "caged-quiz-restart"));
        actions.Children.Add(Ui.Btn("返回五型地图", "secondary", "map", ReturnToMap, automationId: "caged-quiz-back"));

        var card = Ui.Card(Ui.VStack(12, head, stats, actions), padding: 18, radius: 10);
        AutomationProperties.SetAutomationId(card, "caged-quiz-result");
        return card;
    }

    private void ReturnToMap()
    {
        _phase = "idle";
        _questions = new List<QuizQuestion>();
        _pickedIndex = null;
        _answers.Clear();
        _quizClock.Reset();
        _services.StopAudio();
        RebuildQuiz();
        Dispatcher.UIThread.Post(() => _header?.BringIntoView(), DispatcherPriority.Background);
    }

    private static string ModeLabel(string mode) => mode == "position" ? "记位置" : "认形状";

    private static Control ResultStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 10.5, Palette.Muted, FontWeight.Medium, wrap: false), Ui.Mono(value, 15, Palette.Ink, FontWeight.Bold)), padding: 9, radius: 8, background: Palette.PaperSoft);
}
