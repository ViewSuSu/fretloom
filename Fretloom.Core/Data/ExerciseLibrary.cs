using Fretloom.Core;

namespace Fretloom.Core.Data;

/// <summary>
/// The nine built-in exercises migrated from the Fretloom prototype
/// (<c>src/data/exercises.ts</c>). Every note, backing chord, tag and piece of
/// copy is preserved verbatim so the C# app can render the same practice room.
/// </summary>
public static partial class ExerciseLibrary
{
    // ------------------------------------------------------------------
    //  Built-in exercises, in display order (declared before All so the
    //  static initializers run in a safe order).
    // ------------------------------------------------------------------

    private static readonly Exercise MorningCMajor = BuildMorningCMajor();
    private static readonly Exercise DewCPentatonic = BuildDewCPentatonic();
    private static readonly Exercise PineGMajorThirds = BuildPineGMajorThirds();
    private static readonly Exercise TrailDyads = BuildTrailDyads();
    private static readonly Exercise FingerprintTravis = BuildFingerprintTravis();
    private static readonly Exercise GlowEm7Arpeggio = BuildGlowEm7Arpeggio();
    private static readonly Exercise ValleyDadgad = BuildValleyDadgad();
    private static readonly Exercise SpiderChromatic = BuildSpiderChromatic();
    private static readonly Exercise NightflightABlues = BuildNightflightABlues();

    // ------------------------------------------------------------------
    //  Public API
    // ------------------------------------------------------------------

    /// <summary>All nine exercises, in their display order.</summary>
    public static IReadOnlyList<Exercise> All { get; } =
    [
        MorningCMajor,
        DewCPentatonic,
        PineGMajorThirds,
        TrailDyads,
        FingerprintTravis,
        GlowEm7Arpeggio,
        ValleyDadgad,
        SpiderChromatic,
        NightflightABlues,
        // Whole-neck scale runs (0–15 frets, no single-position limit).
        BuildLongLadderCMajor(),
        BuildRidgeGMajorFullNeck(),
        BuildTideAMinorPentatonicFullNeck(),
        // CAGED system: one arpeggio per shape plus a run through all five shapes.
        BuildCagedShape("caged-c-shape"),
        BuildCagedShape("caged-a-shape"),
        BuildCagedShape("caged-g-shape"),
        BuildCagedShape("caged-e-shape"),
        BuildCagedShape("caged-d-shape"),
        BuildCagedFullNeck(),
    ];

    /// <summary>Lookup by exercise id; the values are the same instances as <see cref="All"/>.</summary>
    public static IReadOnlyDictionary<string, Exercise> ById { get; } =
        All.ToDictionary(exercise => exercise.Id, StringComparer.Ordinal);

    /// <summary>The exercises highlighted on the dashboard (same order as <see cref="All"/>).</summary>
    public static IReadOnlyList<Exercise> Featured { get; } =
        All.Where(exercise => exercise.Featured).ToArray();

    /// <summary>
    /// Everything the practice room can open: the main library plus the
    /// style-specific phrase licks. Used for next-exercise navigation.
    /// </summary>
    public static IReadOnlyList<Exercise> PracticePool { get; } = [.. All, .. LickLibrary.All];

    /// <summary>Display labels for the four training categories (from the prototype's <c>types.ts</c>).</summary>
    public static readonly IReadOnlyDictionary<ExerciseCategory, string> CategoryLabels =
        new Dictionary<ExerciseCategory, string>
        {
            [ExerciseCategory.Scale] = "音阶与模进",
            [ExerciseCategory.Fretboard] = "指板定位",
            [ExerciseCategory.Fingerstyle] = "指弹表达",
            [ExerciseCategory.Technique] = "技法专项",
        };

    /// <summary>Display labels for difficulty levels 1–3 (from the prototype's <c>types.ts</c>).</summary>
    public static readonly IReadOnlyDictionary<int, string> LevelLabels =
        new Dictionary<int, string>
        {
            [1] = "入门",
            [2] = "进阶",
            [3] = "挑战",
        };

    /// <summary>
    /// Look up an exercise by id. Missing, empty and unknown ids return <c>null</c>
    /// (mirrors <c>getExercise(id)</c> in the prototype).
    /// </summary>
    public static Exercise? Get(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (ById.TryGetValue(id, out var exercise)) return exercise;
        return LickLibrary.Get(id);
    }

    /// <summary>Total length of an exercise in quarter-note beats.</summary>
    public static int LengthBeats(Exercise exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return exercise.Bars * exercise.BeatsPerBar;
    }

    /// <summary>
    /// Group simultaneous notes (chords, dyads, stacked voices) so the UI and
    /// scheduler can treat them as one beat group. Groups are ordered by start
    /// beat; notes within a group keep their input order. Beats are compared at
    /// millisecond resolution, matching the prototype's <c>groupNotesByBeat</c>.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<ExerciseNote>> GroupByBeat(IEnumerable<ExerciseNote> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        var groups = new SortedDictionary<double, List<ExerciseNote>>();
        foreach (var note in notes)
        {
            var key = Math.Round(note.Beat * 1000, MidpointRounding.AwayFromZero) / 1000;
            if (!groups.TryGetValue(key, out var group))
            {
                group = [];
                groups[key] = group;
            }
            group.Add(note);
        }
        return groups.Values.Select(group => (IReadOnlyList<ExerciseNote>)group).ToArray();
    }

    // ------------------------------------------------------------------
    //  Builders — note/beat helpers
    // ------------------------------------------------------------------

    private static ExerciseNote Note(
        int stringNumber,
        int fret,
        double beat,
        double duration = 1,
        int? finger = null,
        RightHand? right = null,
        Technique technique = Technique.Normal) => new()
        {
            String = stringNumber,
            Fret = fret,
            Beat = beat,
            Duration = duration,
            Finger = finger,
            Right = right,
            Technique = technique,
        };

    private static ExerciseNote Harm(int stringNumber, int fret, double beat, double duration = 0.5) =>
        Note(stringNumber, fret, beat, duration, technique: Technique.Harmonic);

    private static ExerciseNote Shift(ExerciseNote source, double beatOffset) => new()
    {
        String = source.String,
        Fret = source.Fret,
        Beat = source.Beat + beatOffset,
        Duration = source.Duration,
        Finger = source.Finger,
        Right = source.Right,
        Technique = source.Technique,
    };

    /// <summary>Build an eighth-note bar from (string, fret, right-hand finger) rows.</summary>
    private static ExerciseNote[] EighthBar(
        double startBeat,
        params (int String, int Fret, RightHand? Right)[] rows)
    {
        var result = new ExerciseNote[rows.Length];
        for (var index = 0; index < rows.Length; index += 1)
        {
            var row = rows[index];
            result[index] = Note(row.String, row.Fret, startBeat + index * 0.5, 0.5, right: row.Right);
        }
        return result;
    }

    /// <summary>Build a run of third pairs: the low note lands on the beat, the high note half a beat later.</summary>
    private static ExerciseNote[] ThirdRun(
        double startBeat,
        ((int String, int Fret) Low, (int String, int Fret) High)[] pairs)
    {
        var notes = new List<ExerciseNote>(pairs.Length * 2);
        for (var index = 0; index < pairs.Length; index += 1)
        {
            var (low, high) = pairs[index];
            notes.Add(Note(low.String, low.Fret, startBeat + index, 0.5));
            notes.Add(Note(high.String, high.Fret, startBeat + index + 0.5, 0.5));
        }
        return notes.ToArray();
    }

    /// <summary>One six-string chromatic spider pass: 1–2–3–4 up the neck or 4–3–2–1 back down.</summary>
    private static ExerciseNote[] SpiderHalf(bool ascending, double startBeat)
    {
        int[] strings = ascending ? [6, 5, 4, 3, 2, 1] : [1, 2, 3, 4, 5, 6];
        int[] frets = ascending ? [1, 2, 3, 4] : [4, 3, 2, 1];
        int[] fingers = ascending ? [1, 2, 3, 4] : [4, 3, 2, 1];
        var result = new List<ExerciseNote>(24);
        var index = 0;
        foreach (var stringNumber in strings)
        {
            for (var i = 0; i < 4; i += 1)
            {
                result.Add(Note(stringNumber, frets[i], startBeat + index * 0.25, 0.25, finger: fingers[i]));
                index += 1;
            }
        }
        return result.ToArray();
    }

    private static BackingChord Chord(double beat, string name, int rootPc, ChordQuality quality) => new()
    {
        Beat = beat,
        Name = name,
        RootPc = rootPc,
        Quality = quality,
    };

    // ------------------------------------------------------------------
    //  01 · 晨光 — C 大调双八度音阶
    // ------------------------------------------------------------------

    private static Exercise BuildMorningCMajor()
    {
        ExerciseNote[] ascending =
        [
            Note(5, 3, 0, 0.5),
            Note(4, 0, 0.5, 0.5),
            Note(4, 2, 1, 0.5),
            Note(4, 3, 1.5, 0.5),
            Note(3, 0, 2, 0.5),
            Note(3, 2, 2.5, 0.5),
            Note(2, 0, 3, 0.5),
            Note(2, 1, 3.5, 0.5),
            Note(2, 3, 4, 0.5),
            Note(1, 0, 4.5, 0.5),
            Note(1, 1, 5, 0.5),
            Note(1, 3, 5.5, 0.5),
            Note(1, 5, 6, 0.5),
            Note(1, 7, 6.5, 0.5),
            Note(1, 8, 7, 1),
        ];

        ExerciseNote[] descending =
        [
            Note(1, 8, 8, 1),
            Note(1, 7, 9, 0.5),
            Note(1, 5, 9.5, 0.5),
            Note(1, 3, 10, 0.5),
            Note(1, 1, 10.5, 0.5),
            Note(1, 0, 11, 0.5),
            Note(2, 3, 11.5, 0.5),
            Note(2, 1, 12, 0.5),
            Note(2, 0, 12.5, 0.5),
            Note(3, 2, 13, 0.5),
            Note(3, 0, 13.5, 0.5),
            Note(4, 3, 14, 0.5),
            Note(4, 2, 14.5, 0.5),
            Note(4, 0, 15, 0.5),
            Note(5, 3, 15.5, 0.5),
        ];

        ExerciseNote[] run = [.. ascending, .. descending];

        return new Exercise
        {
            Id = "morning-c-major",
            Title = "晨光",
            Subtitle = "C 大调双八度音阶",
            Category = ExerciseCategory.Scale,
            Level = 1,
            RootPc = 0,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = 76,
            BeatsPerBar = 4,
            Bars = 8,
            DurationMin = 4,
            Tone = ExerciseTone.Amber,
            Tags = ["音阶", "开放把位", "热身"],
            Focus = "开放把位 · 双八度音阶",
            Description = "从 C3 一路走到 C5，再原路返回。把“全全半全全全半”弹成手上的路线，而不是脑子里的口诀。",
            Goals =
            [
                "在开放把位找到 C 大调的双八度路线",
                "保持每个音的时值均匀，听清 3–4 与 7–1 的半音",
                "用节拍器跟弹，不抢拍、不拖拍",
            ],
            Tips =
            [
                "左手手指尽量留在同一把位，减少不必要的抬起。",
                "先不听示范，只跟节拍器弹一遍，再打开示范对照。",
                "半音处（E–F、B–C）手指靠近品丝，音色会更干净。",
            ],
            Steps =
            [
                "60 BPM 跟弹一遍，只求位置正确",
                "76 BPM 跟示范弹两遍",
                "开启循环，把第 5–8 小节当作收尾句练习",
            ],
            Notes = [.. run, .. run.Select(item => Shift(item, 16))],
            Chords =
            [
                Chord(0, "C", 0, ChordQuality.Major),
                Chord(4, "C", 0, ChordQuality.Major),
                Chord(8, "Am", 9, ChordQuality.Minor),
                Chord(12, "Am", 9, ChordQuality.Minor),
                Chord(16, "F", 5, ChordQuality.Major),
                Chord(20, "F", 5, ChordQuality.Major),
                Chord(24, "G", 7, ChordQuality.Major),
                Chord(28, "G", 7, ChordQuality.Major),
            ],
        };
    }

    // ------------------------------------------------------------------
    //  02 · 晨露 — C 大调五声开放把位
    // ------------------------------------------------------------------

    private static Exercise BuildDewCPentatonic() => new()
    {
        Id = "dew-c-pentatonic",
        Title = "晨露",
        Subtitle = "C 大调五声开放把位",
        Category = ExerciseCategory.Scale,
        Level = 1,
        RootPc = 0,
        ScaleId = ScaleId.MajorPentatonic,
        Tuning = TuningId.Standard,
        Bpm = 72,
        BeatsPerBar = 4,
        Bars = 4,
        DurationMin = 3,
        Tone = ExerciseTone.Sage,
        Tags = ["五声音阶", "开放把位", "入门"],
        Focus = "五个音，一条明亮的弧线",
        Description = "只用 C D E G A 五个音，在 0–8 品之间画出一条明亮的弧线。它是即兴时最安全、也最像“歌”的音阶。",
        Goals =
        [
            "记住 C 大调五声音阶的五个音：C D E G A",
            "找到开放把位里 1、2、3、5、6 级的位置",
            "用均匀的八分音符完成一次上行与下行",
        ],
        Tips =
        [
            "先用“1 2 3 5 6”唱一遍，再在琴上找对应的音。",
            "第 2 小节的 E–G 与 A–C 是跳进，别把它们弹成相邻品。",
            "下行时让高音自然延音，不要急着把手指全部抬起。",
        ],
        Steps =
        [
            "只弹第 1–2 小节的上行",
            "接上第 3–4 小节的下行",
            "72 BPM 跟弹，最后两小节留白收尾",
        ],
        Notes =
        [
            Note(5, 3, 0, 1),
            Note(4, 0, 1, 1),
            Note(4, 2, 2, 0.5),
            Note(3, 0, 2.5, 0.5),
            Note(3, 2, 3, 0.5),
            Note(2, 1, 3.5, 0.5),
            Note(2, 3, 4, 1),
            Note(1, 0, 5, 1),
            Note(1, 3, 6, 0.5),
            Note(1, 5, 6.5, 0.5),
            Note(1, 8, 7, 1),
            Note(1, 8, 8, 1),
            Note(1, 5, 9, 0.5),
            Note(1, 3, 9.5, 0.5),
            Note(1, 0, 10, 0.5),
            Note(2, 3, 10.5, 0.5),
            Note(2, 1, 11, 0.5),
            Note(3, 2, 11.5, 0.5),
            Note(3, 0, 12, 0.5),
            Note(4, 2, 12.5, 0.5),
            Note(4, 0, 13, 1),
            Note(5, 3, 14, 2),
        ],
        Chords =
        [
            Chord(0, "C", 0, ChordQuality.Major),
            Chord(4, "C", 0, ChordQuality.Major),
            Chord(8, "Am", 9, ChordQuality.Minor),
            Chord(12, "G", 7, ChordQuality.Major),
        ],
    };

    // ------------------------------------------------------------------
    //  03 · 松风 — G 大调三度模进
    // ------------------------------------------------------------------

    private static Exercise BuildPineGMajorThirds()
    {
        ((int String, int Fret) Low, (int String, int Fret) High)[] ascending =
        [
            ((6, 3), (5, 2)),
            ((6, 5), (5, 3)),
            ((5, 2), (5, 5)),
            ((5, 3), (4, 2)),
            ((5, 5), (4, 4)),
            ((4, 2), (4, 5)),
            ((4, 4), (3, 2)),
            ((4, 5), (3, 4)),
            ((3, 2), (3, 5)),
            ((3, 4), (2, 3)),
            ((3, 5), (2, 5)),
            ((2, 3), (2, 7)),
            ((2, 5), (1, 3)),
            ((1, 2), (1, 5)),
            ((1, 3), (1, 7)),
            ((1, 5), (1, 8)),
        ];

        ((int String, int Fret) Low, (int String, int Fret) High)[] descending =
        [
            ((1, 10), (1, 7)),
            ((1, 7), (1, 3)),
            ((1, 5), (1, 2)),
            ((1, 3), (2, 5)),
            ((1, 2), (2, 3)),
            ((2, 5), (3, 5)),
            ((2, 3), (3, 4)),
            ((3, 5), (3, 2)),
            ((3, 4), (4, 5)),
            ((3, 2), (4, 4)),
            ((4, 5), (4, 2)),
            ((4, 4), (5, 5)),
            ((4, 2), (5, 3)),
            ((5, 5), (5, 2)),
            ((5, 3), (6, 5)),
            ((5, 2), (6, 3)),
        ];

        return new Exercise
        {
            Id = "pine-g-major-thirds",
            Title = "松风",
            Subtitle = "G 大调三度模进",
            Category = ExerciseCategory.Scale,
            Level = 2,
            RootPc = 7,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = 86,
            BeatsPerBar = 4,
            Bars = 8,
            DurationMin = 5,
            Tone = ExerciseTone.Forest,
            Tags = ["三度模进", "G 大调", "把位移动"],
            Focus = "跳过一个音，手指仍知道下一站",
            Description = "以三度为单位向上攀爬，再顺着同一张地图走回来。它训练的不是速度，而是“跳过一个音”时手指仍然知道下一站在哪里。",
            Goals =
            [
                "在 2–10 品之间找到 G 大调三度模进的完整路线",
                "听出大三度与小三度交替的色彩",
                "换弦时保持音色与音量一致，不出现“断崖”",
            ],
            Tips =
            [
                "每一组三度先在心里唱出两个音，再同时落指。",
                "第 3 小节开始移到高音弦，注意右手拨弦位置跟着微调。",
                "先用 65 BPM，等换把没有杂音后再回到 86 BPM。",
            ],
            Steps =
            [
                "只练第 1–2 小节的上行四组",
                "接上第 3–4 小节，再单独练下行",
                "开启循环，86 BPM 完整跟弹",
            ],
            Notes = [.. ThirdRun(0, ascending), .. ThirdRun(16, descending)],
            Chords =
            [
                Chord(0, "G", 7, ChordQuality.Major),
                Chord(4, "Em", 4, ChordQuality.Minor),
                Chord(8, "C", 0, ChordQuality.Major),
                Chord(12, "D", 2, ChordQuality.Major),
                Chord(16, "G", 7, ChordQuality.Major),
                Chord(20, "Em", 4, ChordQuality.Minor),
                Chord(24, "C", 0, ChordQuality.Major),
                Chord(28, "D", 2, ChordQuality.Major),
            ],
        };
    }

    // ------------------------------------------------------------------
    //  04 · 双声 — G/B 弦三度双音导航
    // ------------------------------------------------------------------

    private static Exercise BuildTrailDyads()
    {
        (int G, int B)[] ascending = [(0, 0), (2, 1), (4, 3), (5, 5), (7, 6), (9, 8), (10, 10), (12, 12)];
        (int G, int B)[] descending = [(10, 10), (9, 8), (7, 6), (5, 5), (4, 3), (2, 1), (0, 0)];

        var notes = new List<ExerciseNote>(30);

        for (var index = 0; index < ascending.Length; index += 1)
        {
            var (gFret, bFret) = ascending[index];
            notes.Add(Note(3, gFret, index * 2, 2));
            notes.Add(Note(2, bFret, index * 2, 2));
        }

        for (var index = 0; index < descending.Length; index += 1)
        {
            var (gFret, bFret) = descending[index];
            var duration = index == descending.Length - 1 ? 4 : 2;
            notes.Add(Note(3, gFret, 16 + index * 2, duration));
            notes.Add(Note(2, bFret, 16 + index * 2, duration));
        }

        return new Exercise
        {
            Id = "trail-dyads",
            Title = "双声",
            Subtitle = "G/B 弦三度双音导航",
            Category = ExerciseCategory.Fretboard,
            Level = 2,
            RootPc = 0,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = 72,
            BeatsPerBar = 4,
            Bars = 8,
            DurationMin = 4,
            Tone = ExerciseTone.Clay,
            Tags = ["双音", "三度", "指板定位"],
            Focus = "把两个音，听成一个形状",
            Description = "三度是最像“人声和声”的音程。沿着 G/B 两根弦上下移动，手指记住的是两音之间的距离，而不是两个孤立的格子。",
            Goals =
            [
                "在 G/B 弦上找到 C 大调的八个三度双音",
                "同时拨响两根弦，让两个音一样清晰",
                "分辨每一组双音是大三度还是小三度",
            ],
            Tips =
            [
                "右手用 i、m 或拇指与食指同时拨响两根弦。",
                "按弦手指靠近品丝，但不要压到相邻弦。",
                "上行时留意 D–F 是小三度；其余按大、小交替去听。",
            ],
            Steps =
            [
                "只弹第 1–2 小节的四组双音",
                "加入下行，保持两音同时起音",
                "闭眼随机停在某一组，说出两音的音名",
            ],
            Notes = notes,
            Chords =
            [
                Chord(0, "C", 0, ChordQuality.Major),
                Chord(4, "Am", 9, ChordQuality.Minor),
                Chord(8, "F", 5, ChordQuality.Major),
                Chord(12, "G", 7, ChordQuality.Major),
                Chord(16, "F", 5, ChordQuality.Major),
                Chord(20, "C", 0, ChordQuality.Major),
                Chord(24, "G", 7, ChordQuality.Major),
                Chord(28, "C", 0, ChordQuality.Major),
            ],
        };
    }

    // ------------------------------------------------------------------
    //  05 · 指纹 — Travis 交替低音
    // ------------------------------------------------------------------

    private static Exercise BuildFingerprintTravis() => new()
    {
        Id = "fingerprint-travis",
        Title = "指纹",
        Subtitle = "Travis 交替低音 · C 大调",
        Category = ExerciseCategory.Fingerstyle,
        Level = 2,
        RootPc = 0,
        ScaleId = ScaleId.Major,
        Tuning = TuningId.Standard,
        Bpm = 68,
        BeatsPerBar = 4,
        Bars = 8,
        DurationMin = 6,
        Tone = ExerciseTone.Ink,
        Tags = ["Travis Picking", "交替低音", "指弹"],
        Focus = "让低音像钟摆一样稳定",
        Description = "拇指在两根低音弦之间来回走，食指与中指在中间弦上织出内声部。先让低音像钟摆一样稳定，再让旋律浮出来。",
        Goals =
        [
            "建立 p–i–m 的右手分工",
            "拇指交替低音不中断",
            "在慢速下保持每个音清晰、均匀",
        ],
        Tips =
        [
            "拇指用手腕轻微摆动，不要整条手臂用力。",
            "先只弹低音（p）与内声部（m），加入旋律（i）后再整体合起来。",
            "想更松弛，可以把每个八分音符想象成一次呼吸。",
        ],
        Steps =
        [
            "只弹 p 与 m，让低音与内声部稳定",
            "加入 i 的旋律音，慢速 50 BPM",
            "68 BPM 完整跟弹两遍",
        ],
        Notes =
        [
            // C
            .. EighthBar(0,
                (5, 3, RightHand.P), (3, 0, RightHand.M), (1, 0, RightHand.I), (3, 0, RightHand.M),
                (6, 3, RightHand.P), (3, 0, RightHand.M), (2, 1, RightHand.I), (3, 0, RightHand.M)),
            // Am
            .. EighthBar(4,
                (5, 0, RightHand.P), (3, 2, RightHand.M), (2, 1, RightHand.I), (3, 2, RightHand.M),
                (6, 0, RightHand.P), (3, 2, RightHand.M), (1, 0, RightHand.I), (3, 2, RightHand.M)),
            // F
            .. EighthBar(8,
                (6, 1, RightHand.P), (3, 2, RightHand.M), (1, 1, RightHand.I), (3, 2, RightHand.M),
                (4, 3, RightHand.P), (3, 2, RightHand.M), (2, 1, RightHand.I), (3, 2, RightHand.M)),
            // G
            .. EighthBar(12,
                (6, 3, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (3, 0, RightHand.M),
                (4, 0, RightHand.P), (3, 0, RightHand.M), (2, 3, RightHand.I), (3, 0, RightHand.M)),
            // C (variation)
            .. EighthBar(16,
                (5, 3, RightHand.P), (3, 0, RightHand.M), (1, 0, RightHand.I), (3, 0, RightHand.M),
                (6, 3, RightHand.P), (3, 0, RightHand.M), (2, 3, RightHand.I), (3, 0, RightHand.M)),
            // Am (variation)
            .. EighthBar(20,
                (5, 0, RightHand.P), (3, 2, RightHand.M), (2, 1, RightHand.I), (3, 2, RightHand.M),
                (6, 0, RightHand.P), (3, 2, RightHand.M), (1, 3, RightHand.I), (3, 2, RightHand.M)),
            // F
            .. EighthBar(24,
                (6, 1, RightHand.P), (3, 2, RightHand.M), (1, 1, RightHand.I), (3, 2, RightHand.M),
                (4, 3, RightHand.P), (3, 2, RightHand.M), (2, 1, RightHand.I), (3, 2, RightHand.M)),
            // G
            .. EighthBar(28,
                (6, 3, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (3, 0, RightHand.M),
                (4, 0, RightHand.P), (3, 0, RightHand.M), (2, 3, RightHand.I), (3, 0, RightHand.M)),
        ],
        Chords =
        [
            Chord(0, "C", 0, ChordQuality.Major),
            Chord(4, "Am", 9, ChordQuality.Minor),
            Chord(8, "F", 5, ChordQuality.Major),
            Chord(12, "G", 7, ChordQuality.Major),
            Chord(16, "C", 0, ChordQuality.Major),
            Chord(20, "Am", 9, ChordQuality.Minor),
            Chord(24, "F", 5, ChordQuality.Major),
            Chord(28, "G", 7, ChordQuality.Major),
        ],
        Featured = true,
    };

    // ------------------------------------------------------------------
    //  06 · 微光 — Em7 分解和弦律动
    // ------------------------------------------------------------------

    private static Exercise BuildGlowEm7Arpeggio() => new()
    {
        Id = "glow-em7-arpeggio",
        Title = "微光",
        Subtitle = "Em7 分解和弦律动",
        Category = ExerciseCategory.Fingerstyle,
        Level = 2,
        RootPc = 4,
        ScaleId = ScaleId.Minor,
        Tuning = TuningId.Standard,
        Bpm = 70,
        BeatsPerBar = 4,
        Bars = 8,
        DurationMin = 5,
        Tone = ExerciseTone.Gold,
        Tags = ["分解和弦", "Em7", "指弹律动"],
        Focus = "四个和弦，一条流动的河",
        Description = "四个和弦，一条不断流动的八分音符河。右手按 p–m–i–a 的顺序把和弦拆开，让和声在指尖下慢慢发亮。",
        Goals =
        [
            "掌握 Em7–Cmaj7–G–D 的分解和弦指型",
            "右手 p / m / i / a 分工清晰，声音连贯",
            "在 70 BPM 下保持均匀的八分音符",
        ],
        Tips =
        [
            "和弦转换时先移动低音与内声部，旋律音可以稍后到位。",
            "想象每个和弦都是一条小溪，不要在每个音上“砸”一下。",
            "试着闭上眼睛，只听四个和弦的色彩变化。",
        ],
        Steps =
        [
            "按 p–m–i–a 的顺序慢速拆解每个和弦",
            "两个和弦一组练习转换",
            "70 BPM 完整跟弹，再尝试循环第 5–8 小节",
        ],
        Notes =
        [
            // Em7
            .. EighthBar(0,
                (6, 0, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 0, RightHand.A),
                (3, 0, RightHand.M), (2, 3, RightHand.I), (1, 0, RightHand.A), (3, 0, RightHand.M)),
            // Cmaj7
            .. EighthBar(4,
                (5, 3, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 0, RightHand.A),
                (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 3, RightHand.A), (3, 0, RightHand.M)),
            // G
            .. EighthBar(8,
                (6, 3, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (2, 3, RightHand.A),
                (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 3, RightHand.A), (3, 0, RightHand.M)),
            // D
            .. EighthBar(12,
                (4, 0, RightHand.P), (3, 2, RightHand.M), (2, 3, RightHand.I), (1, 2, RightHand.A),
                (3, 2, RightHand.M), (2, 3, RightHand.I), (1, 2, RightHand.A), (3, 2, RightHand.M)),
            // Em7 (lift)
            .. EighthBar(16,
                (6, 0, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 3, RightHand.A),
                (3, 0, RightHand.M), (2, 3, RightHand.I), (1, 3, RightHand.A), (3, 0, RightHand.M)),
            // Cmaj7
            .. EighthBar(20,
                (5, 3, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 0, RightHand.A),
                (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 3, RightHand.A), (3, 0, RightHand.M)),
            // G
            .. EighthBar(24,
                (6, 3, RightHand.P), (3, 0, RightHand.M), (2, 0, RightHand.I), (2, 3, RightHand.A),
                (3, 0, RightHand.M), (2, 0, RightHand.I), (1, 3, RightHand.A), (3, 0, RightHand.M)),
            // D
            .. EighthBar(28,
                (4, 0, RightHand.P), (3, 2, RightHand.M), (2, 3, RightHand.I), (1, 2, RightHand.A),
                (3, 2, RightHand.M), (2, 3, RightHand.I), (1, 2, RightHand.A), (3, 2, RightHand.M)),
        ],
        Chords =
        [
            Chord(0, "Em7", 4, ChordQuality.Minor7),
            Chord(4, "Cmaj7", 0, ChordQuality.Major7),
            Chord(8, "G", 7, ChordQuality.Major),
            Chord(12, "D", 2, ChordQuality.Major),
            Chord(16, "Em7", 4, ChordQuality.Minor7),
            Chord(20, "Cmaj7", 0, ChordQuality.Major7),
            Chord(24, "G", 7, ChordQuality.Major),
            Chord(28, "D", 2, ChordQuality.Major),
        ],
    };

    // ------------------------------------------------------------------
    //  07 · 山谷回声 — DADGAD 泛音与留白
    // ------------------------------------------------------------------

    private static Exercise BuildValleyDadgad() => new()
    {
        Id = "valley-dadgad",
        Title = "山谷回声",
        Subtitle = "DADGAD 泛音与留白",
        Category = ExerciseCategory.Fingerstyle,
        Level = 2,
        RootPc = 2,
        ScaleId = ScaleId.Major,
        Tuning = TuningId.Dadgad,
        Bpm = 60,
        BeatsPerBar = 4,
        Bars = 8,
        DurationMin = 5,
        Tone = ExerciseTone.Forest,
        Tags = ["DADGAD", "泛音", "留白", "特殊调弦"],
        Focus = "在 DADGAD 里，留白也是旋律",
        Description = "把琴调成 DADGAD，让空弦的共振托住泛音。每个音都留一点空间——在 DADGAD 里，留白也是旋律的一部分。",
        Goals =
        [
            "熟悉 DADGAD 六根空弦的音名与位置",
            "在 12 品弹出清澈的自然泛音",
            "让空弦与泛音自然延音，不急着弹下一个音",
        ],
        Tips =
        [
            "泛音不是“按”出来的：左手轻触 12 品品丝正上方，拨弦后立刻松开。",
            "右手用指腹靠近琴桥的位置拨弦，泛音会更亮。",
            "先让每个空弦音自然响 3 秒，再开始练习泛音。",
        ],
        Steps =
        [
            "先听一遍空弦，记住 D–A–D–G–A–D 的排列",
            "只练 12 品泛音，找到最省力的触弦位置",
            "60 BPM 完整跟弹，把留白当作节奏的一部分",
        ],
        Notes =
        [
            // bar 1 · Dsus4
            Note(6, 0, 0, 1),
            Harm(6, 12, 1, 0.5),
            Harm(5, 12, 1.5, 0.5),
            Harm(4, 12, 2, 1),
            Harm(3, 12, 3, 1),
            // bar 2 · D5
            Note(6, 0, 4, 1),
            Note(4, 0, 5, 0.5),
            Note(3, 2, 5.5, 0.5),
            Note(2, 0, 6, 1),
            Note(1, 0, 7, 1),
            // bar 3 · D5
            Note(6, 0, 8, 1),
            Note(5, 0, 9, 0.5),
            Note(4, 0, 9.5, 0.5),
            Note(3, 2, 10, 1),
            Note(2, 5, 11, 1),
            // bar 4 · G/D
            Note(6, 0, 12, 1),
            Note(5, 0, 13, 0.5),
            Note(4, 0, 13.5, 0.5),
            Note(3, 0, 14, 0.5),
            Note(2, 5, 14.5, 0.5),
            Note(1, 5, 15, 1),
            // bar 5 · Dsus4
            Note(6, 0, 16, 1),
            Harm(6, 12, 17, 0.5),
            Harm(5, 12, 17.5, 0.5),
            Harm(4, 12, 18, 1),
            Harm(3, 12, 19, 1),
            // bar 6 · Dsus2
            Note(6, 0, 20, 1),
            Note(5, 0, 21, 0.5),
            Note(4, 2, 21.5, 0.5),
            Note(3, 2, 22, 1),
            Note(2, 5, 23, 1),
            // bar 7 · Gsus2/D
            Note(6, 0, 24, 1),
            Note(4, 0, 25, 0.5),
            Note(3, 0, 25.5, 0.5),
            Note(2, 0, 26, 1),
            Note(1, 5, 27, 1),
            // bar 8 · Dsus4 harmonic cascade
            Note(6, 0, 28, 1),
            Harm(6, 12, 29, 0.5),
            Harm(5, 12, 29.5, 0.5),
            Harm(4, 12, 30, 0.5),
            Harm(3, 12, 30.5, 0.5),
            Harm(2, 12, 31, 0.5),
            Harm(1, 12, 31.5, 0.5),
        ],
        Chords =
        [
            Chord(0, "Dsus4", 2, ChordQuality.Sus4),
            Chord(4, "D5", 2, ChordQuality.Power5),
            Chord(8, "D5", 2, ChordQuality.Power5),
            Chord(12, "G/D", 7, ChordQuality.Major),
            Chord(16, "Dsus4", 2, ChordQuality.Sus4),
            Chord(20, "Dsus2", 2, ChordQuality.Sus2),
            Chord(24, "Gsus2/D", 7, ChordQuality.Sus2),
            Chord(28, "Dsus4", 2, ChordQuality.Sus4),
        ],
        Featured = true,
    };

    // ------------------------------------------------------------------
    //  08 · 蛛网 — 半音阶爬格
    // ------------------------------------------------------------------

    private static Exercise BuildSpiderChromatic() => new()
    {
        Id = "spider-chromatic",
        Title = "蛛网",
        Subtitle = "半音阶爬格 · 1–2–3–4",
        Category = ExerciseCategory.Technique,
        Level = 2,
        RootPc = 0,
        ScaleId = ScaleId.Chromatic,
        Tuning = TuningId.Standard,
        Bpm = 64,
        BeatsPerBar = 4,
        Bars = 6,
        DurationMin = 4,
        Tone = ExerciseTone.Ink,
        Tags = ["半音阶", "爬格", "手指独立性"],
        Focus = "四根手指，各自独立又彼此同步",
        Description = "1–2–3–4 四根手指依次落下，从 6 弦爬到 1 弦，再原路返回。它不是音阶，而是让每根手指学会独立、均匀地工作。",
        Goals =
        [
            "建立 1–2–3–4 的左手顺序感",
            "每个音时值均匀，不依赖“滚”过去",
            "保持手腕与肩膀放松，不追求蛮力速度",
        ],
        Tips =
        [
            "用 16 分音符跟节拍器，速度从 50 BPM 起步。",
            "指尖立起来，避免碰到相邻弦；拇指在琴颈后方轻靠。",
            "如果第 3、4 指跟不上，先单独练 2–3–4 的组合。",
        ],
        Steps =
        [
            "只练 6–4 弦，慢速 50 BPM",
            "扩展到全部六根弦，注意换弦不卡顿",
            "64 BPM 完整跟弹，录下来听均匀度",
        ],
        Notes =
        [
            .. SpiderHalf(ascending: true, startBeat: 0),
            .. SpiderHalf(ascending: false, startBeat: 6),
            .. SpiderHalf(ascending: true, startBeat: 12),
            .. SpiderHalf(ascending: false, startBeat: 18),
        ],
    };

    // ------------------------------------------------------------------
    //  09 · 夜航 — A 小调布鲁斯 12 小节
    // ------------------------------------------------------------------

    private static Exercise BuildNightflightABlues() => new()
    {
        Id = "nightflight-a-blues",
        Title = "夜航",
        Subtitle = "A 小调布鲁斯 · 12 小节",
        Category = ExerciseCategory.Scale,
        Level = 3,
        RootPc = 9,
        ScaleId = ScaleId.Blues,
        Tuning = TuningId.Standard,
        Bpm = 78,
        BeatsPerBar = 4,
        Bars = 12,
        DurationMin = 5,
        Tone = ExerciseTone.Clay,
        Tags = ["布鲁斯", "12 小节", "即兴", "A 小调"],
        Focus = "十二小节，一问一答",
        Description = "十二小节，一问一答。第一句在低把位提出动机，第二句把同一句话抬高八度；最后四小节用 E7–D7–A7–E7 转回起点。",
        Goals =
        [
            "熟悉 A 小调布鲁斯音阶在 5–8 品的路线",
            "听懂 12 小节布鲁斯的和声走向",
            "用四分与八分音符的交替制造“说话”的节奏",
        ],
        Tips =
        [
            "注意 ♭5（E♭）只是经过音，别在每个和弦上都停留。",
            "第 5–6 小节把旋律移到高音弦，音色会更亮。",
            "先跟着伴奏只弹根音与 3 音，熟悉和声后再加乐句。",
        ],
        Steps =
        [
            "按 60 BPM 慢速跟弹，标出每一句的起音",
            "78 BPM 完整跟练两遍",
            "循环第 1–4 小节，把它当作自己的即兴开头",
        ],
        Notes =
        [
            // 1 · A7
            Note(6, 5, 0, 1),
            Note(6, 8, 1, 0.5),
            Note(5, 5, 1.5, 0.5),
            Note(5, 6, 2, 0.5),
            Note(5, 7, 2.5, 0.5),
            Note(4, 5, 3, 1),
            // 2 · D7
            Note(4, 7, 4, 0.5),
            Note(4, 5, 4.5, 0.5),
            Note(5, 7, 5, 1),
            Note(5, 5, 6, 0.5),
            Note(6, 8, 6.5, 0.5),
            Note(6, 5, 7, 1),
            // 3 · A7
            Note(6, 5, 8, 1),
            Note(6, 8, 9, 0.5),
            Note(5, 5, 9.5, 0.5),
            Note(5, 6, 10, 0.5),
            Note(5, 7, 10.5, 0.5),
            Note(4, 5, 11, 1),
            // 4 · A7
            Note(4, 7, 12, 1),
            Note(4, 5, 13, 0.5),
            Note(5, 7, 13.5, 0.5),
            Note(5, 5, 14, 0.5),
            Note(6, 8, 14.5, 0.5),
            Note(6, 5, 15, 1),
            // 5 · D7
            Note(3, 7, 16, 1),
            Note(3, 5, 17, 0.5),
            Note(4, 7, 17.5, 0.5),
            Note(4, 5, 18, 0.5),
            Note(4, 7, 18.5, 0.5),
            Note(3, 5, 19, 1),
            // 6 · D7
            Note(3, 7, 20, 0.5),
            Note(3, 8, 20.5, 0.5),
            Note(2, 5, 21, 1),
            Note(3, 7, 22, 0.5),
            Note(3, 5, 22.5, 0.5),
            Note(4, 7, 23, 1),
            // 7 · A7
            Note(4, 7, 24, 0.5),
            Note(3, 5, 24.5, 0.5),
            Note(3, 7, 25, 0.5),
            Note(3, 8, 25.5, 0.5),
            Note(2, 5, 26, 1),
            Note(3, 7, 27, 0.5),
            Note(3, 5, 27.5, 0.5),
            // 8 · A7
            Note(4, 7, 28, 1),
            Note(4, 5, 29, 0.5),
            Note(5, 7, 29.5, 0.5),
            Note(5, 5, 30, 0.5),
            Note(6, 8, 30.5, 0.5),
            Note(6, 5, 31, 1),
            // 9 · E7
            Note(5, 7, 32, 1),
            Note(4, 5, 33, 0.5),
            Note(4, 7, 33.5, 0.5),
            Note(3, 5, 34, 0.5),
            Note(3, 7, 34.5, 0.5),
            Note(2, 5, 35, 1),
            // 10 · D7
            Note(3, 7, 36, 0.5),
            Note(3, 5, 36.5, 0.5),
            Note(4, 7, 37, 0.5),
            Note(4, 5, 37.5, 0.5),
            Note(4, 7, 38, 0.5),
            Note(3, 5, 38.5, 0.5),
            Note(3, 7, 39, 1),
            // 11 · A7
            Note(6, 5, 40, 0.5),
            Note(6, 8, 40.5, 0.5),
            Note(5, 5, 41, 0.5),
            Note(5, 6, 41.5, 0.5),
            Note(5, 7, 42, 0.5),
            Note(4, 5, 42.5, 0.5),
            Note(4, 7, 43, 1),
            // 12 · E7
            Note(2, 5, 44, 0.5),
            Note(3, 7, 44.5, 0.5),
            Note(3, 5, 45, 0.5),
            Note(4, 7, 45.5, 0.5),
            Note(4, 5, 46, 0.5),
            Note(5, 7, 46.5, 0.5),
            Note(6, 5, 47, 1),
        ],
        Chords =
        [
            Chord(0, "A7", 9, ChordQuality.Dominant7),
            Chord(4, "D7", 2, ChordQuality.Dominant7),
            Chord(8, "A7", 9, ChordQuality.Dominant7),
            Chord(12, "A7", 9, ChordQuality.Dominant7),
            Chord(16, "D7", 2, ChordQuality.Dominant7),
            Chord(20, "D7", 2, ChordQuality.Dominant7),
            Chord(24, "A7", 9, ChordQuality.Dominant7),
            Chord(28, "A7", 9, ChordQuality.Dominant7),
            Chord(32, "E7", 4, ChordQuality.Dominant7),
            Chord(36, "D7", 2, ChordQuality.Dominant7),
            Chord(40, "A7", 9, ChordQuality.Dominant7),
            Chord(44, "E7", 4, ChordQuality.Dominant7),
        ],
        Featured = true,
    };
}
