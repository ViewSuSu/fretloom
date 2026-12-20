using System.Globalization;
using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Core.Tests;

/// <summary>
/// Migrated from the prototype's <c>src/data/exercises.test.ts</c>. The tests
/// pin the nine exercises, their rhythm, pitch content, scale membership,
/// harmonics, twelve-bar blues progression and simultaneous-note grouping.
/// </summary>
public class ExerciseLibraryTests
{
    private static Exercise Ex(string id) => ExerciseLibrary.ById[id];

    // ------------------------------------------------------------------
    //  The eleven prototype assertions
    // ------------------------------------------------------------------

    [Fact]
    public void Ships_Eighteen_Distinct_Exercises_Across_All_Four_Training_Categories()
    {
        var exercises = ExerciseLibrary.All;
        Assert.Equal(18, exercises.Count);
        Assert.Equal(
            exercises.Count,
            exercises.Select(exercise => exercise.Id).Distinct(StringComparer.Ordinal).Count());

        var categories = exercises.Select(exercise => exercise.Category).ToHashSet();
        Assert.Equal(4, categories.Count);
        Assert.Equal(
            Enum.GetValues<ExerciseCategory>().OrderBy(category => category).ToArray(),
            categories.OrderBy(category => category).ToArray());

        foreach (var exercise in exercises)
        {
            Assert.True(
                ExerciseLibrary.CategoryLabels.ContainsKey(exercise.Category),
                $"{exercise.Id} is missing a category label");
            Assert.True(
                ExerciseLibrary.LevelLabels.ContainsKey(exercise.Level),
                $"{exercise.Id} is missing a level label");
            Assert.Same(exercise, ExerciseLibrary.ById[exercise.Id]);
            Assert.Same(exercise, ExerciseLibrary.Get(exercise.Id));
        }

        Assert.Equal(
            new[]
            {
                "morning-c-major",
                "dew-c-pentatonic",
                "pine-g-major-thirds",
                "trail-dyads",
                "fingerprint-travis",
                "glow-em7-arpeggio",
                "valley-dadgad",
                "spider-chromatic",
                "nightflight-a-blues",
                "long-ladder-c-major",
                "ridge-g-major-full",
                "tide-a-minor-pentatonic-full",
                "caged-c-shape",
                "caged-a-shape",
                "caged-g-shape",
                "caged-e-shape",
                "caged-d-shape",
                "caged-full-neck",
            },
            exercises.Select(exercise => exercise.Id).ToArray());

        Assert.Equal(exercises.Count, ExerciseLibrary.ById.Count);
        Assert.Null(ExerciseLibrary.Get(null));
        Assert.Null(ExerciseLibrary.Get(string.Empty));
        Assert.Null(ExerciseLibrary.Get("no-such-exercise"));
    }

    [Fact]
    public void Whole_neck_scale_runs_travel_from_low_to_high_frets()
    {
        var cMajor = Ex("long-ladder-c-major");
        Assert.Equal(6, cMajor.Bars);
        Assert.Equal(47, cMajor.Notes.Count);
        Assert.Equal(0, cMajor.Notes.Min(note => note.Fret));
        Assert.Equal(15, cMajor.Notes.Max(note => note.Fret));
        Assert.Equal("E2", MusicTheory.NoteAt(cMajor.Notes[0].String, cMajor.Notes[0].Fret).Label);
        Assert.Equal("E2", MusicTheory.NoteAt(cMajor.Notes[^1].String, cMajor.Notes[^1].Fret).Label);
        // The top note is G5 on the 15th fret of the high E string.
        Assert.Contains(cMajor.Notes, note => note.String == 1 && note.Fret == 15);
        Assert.Contains(cMajor.Notes, note => note.String == 1 && note.Fret == 12);
        Assert.Contains(cMajor.Notes, note => note.String == 6 && note.Fret == 0);
        // More than one position window is used.
        Assert.True(cMajor.Notes.Select(note => note.Fret).Distinct().Count() >= 12);

        var gMajor = Ex("ridge-g-major-full");
        Assert.Equal(43, gMajor.Notes.Count);
        Assert.Equal(3, gMajor.Notes.Min(note => note.Fret));
        Assert.Equal(15, gMajor.Notes.Max(note => note.Fret));
        Assert.Equal("G2", MusicTheory.NoteAt(gMajor.Notes[0].String, gMajor.Notes[0].Fret).Label);
        Assert.Equal("G5", MusicTheory.NoteAt(gMajor.Notes.Single(note => note.String == 1 && note.Fret == 15).String, 15).Label);

        var pentatonic = Ex("tide-a-minor-pentatonic-full");
        Assert.Equal(29, pentatonic.Notes.Count);
        Assert.Equal(0, pentatonic.Notes.Min(note => note.Fret));
        Assert.Equal(15, pentatonic.Notes.Max(note => note.Fret));
        Assert.Equal(ScaleId.MinorPentatonic, pentatonic.ScaleId);
        Assert.Equal("A2", MusicTheory.NoteAt(pentatonic.Notes[0].String, pentatonic.Notes[0].Fret).Label);
        Assert.All(pentatonic.Notes, note =>
            Assert.True(MusicTheory.IsInScale(MusicTheory.NoteAt(note.String, note.Fret).Pc, 9, ScaleId.MinorPentatonic)));
    }

    [Fact]
    public void Caged_exercises_walk_the_five_shapes_up_the_neck()
    {
        var expectations = new (string Id, int MinFret, int MaxFret)[]
        {
            ("caged-c-shape", 0, 3),
            ("caged-a-shape", 3, 5),
            ("caged-g-shape", 5, 8),
            ("caged-e-shape", 8, 10),
            ("caged-d-shape", 10, 13),
        };
        foreach (var (id, minFret, maxFret) in expectations)
        {
            var exercise = Ex(id);
            Assert.Equal(ExerciseCategory.Fretboard, exercise.Category);
            Assert.Equal(4, exercise.Bars);
            Assert.Equal(minFret, exercise.Notes.Min(note => note.Fret));
            Assert.Equal(maxFret, exercise.Notes.Max(note => note.Fret));
            Assert.Contains("CAGED", exercise.Tags);
            Assert.Contains(exercise.Tags, tag => tag.EndsWith(" 型"));
            // C major arpeggio: only chord tones C, E, G.
            foreach (var note in exercise.Notes)
            {
                var pc = MusicTheory.NoteAt(note.String, note.Fret).Pc;
                Assert.Contains(pc, new[] { 0, 4, 7 });
            }
            Assert.True(exercise.Notes.Count >= 32);
        }

        var full = Ex("caged-full-neck");
        Assert.Equal(10, full.Bars);
        Assert.Equal(80, full.Notes.Count);
        Assert.Equal(0, full.Notes.Min(note => note.Fret));
        Assert.Equal(13, full.Notes.Max(note => note.Fret));
        // The first notes belong to the C shape, the last to the D shape.
        Assert.True(full.Notes[0].Fret <= 3);
        Assert.True(full.Notes[^1].Fret >= 10);
        // Each shape occupies two bars and all five shapes appear.
        Assert.Equal(5, Enumerable.Range(0, 5).Count(block =>
            full.Notes.Any(note => note.Beat >= block * 8 && note.Beat < block * 8 + 8)));
        // Root notes are played on the 5th, 6th and 4th strings across the shapes.
        Assert.Contains(full.Notes, note => note.String == 5 && note.Fret == 3);
        Assert.Contains(full.Notes, note => note.String == 6 && note.Fret == 8);
        Assert.Contains(full.Notes, note => note.String == 4 && note.Fret == 10);
    }

    [Fact]
    public void Has_Complete_Playable_Metadata_For_Every_Exercise()
    {
        foreach (var exercise in ExerciseLibrary.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(exercise.Title), $"{exercise.Id} title");
            Assert.False(string.IsNullOrWhiteSpace(exercise.Subtitle), $"{exercise.Id} subtitle");
            Assert.False(string.IsNullOrWhiteSpace(exercise.Focus), $"{exercise.Id} focus");
            Assert.True(exercise.Description.Length > 20, $"{exercise.Id} description");
            Assert.True(exercise.Goals.Length >= 2, $"{exercise.Id} goals");
            Assert.True(exercise.Tips.Length >= 2, $"{exercise.Id} tips");
            Assert.True(exercise.Steps.Length >= 2, $"{exercise.Id} steps");
            Assert.True(exercise.Tags.Length >= 2, $"{exercise.Id} tags");
            Assert.InRange(exercise.Bpm, 40, 160);
            Assert.True(exercise.Bars >= 4, $"{exercise.Id} bars");
            Assert.True(exercise.Notes.Count > 15, $"{exercise.Id} notes");
            Assert.True(exercise.DurationMin >= 3, $"{exercise.Id} durationMin");
            Assert.InRange(exercise.Level, 1, 3);
            Assert.InRange(exercise.RootPc, 0, 11);
            Assert.True(exercise.BeatsPerBar > 0, $"{exercise.Id} beatsPerBar");
        }
    }

    [Fact]
    public void Fills_Every_Bar_And_Stays_Within_The_Exercise_Length()
    {
        foreach (var exercise in ExerciseLibrary.All)
        {
            var totalBeats = ExerciseLibrary.LengthBeats(exercise);
            Assert.Equal(exercise.Bars * exercise.BeatsPerBar, totalBeats);

            var notesByBar = new Dictionary<int, int>();
            foreach (var item in exercise.Notes)
            {
                Assert.True(item.String >= 1, $"{exercise.Id} string {item.String}");
                Assert.True(item.String <= 6, $"{exercise.Id} string {item.String}");
                Assert.True(item.Fret >= 0, $"{exercise.Id} fret {item.Fret}");
                Assert.True(item.Fret <= 24, $"{exercise.Id} fret {item.Fret}");
                Assert.True(item.Duration > 0, $"{exercise.Id} duration {item.Duration}");
                Assert.True(item.Beat >= 0, $"{exercise.Id} beat {item.Beat}");
                Assert.True(
                    item.Beat + item.Duration <= totalBeats + 1e-6,
                    $"{exercise.Id} note ending at {item.Beat + item.Duration} exceeds {totalBeats} beats");

                var barIndex = (int)Math.Floor(item.Beat / exercise.BeatsPerBar);
                notesByBar[barIndex] = notesByBar.GetValueOrDefault(barIndex) + 1;
            }

            for (var bar = 0; bar < exercise.Bars; bar += 1)
            {
                Assert.True(
                    notesByBar.GetValueOrDefault(bar) > 0,
                    $"{exercise.Id} bar {bar + 1} is empty");
            }
            Assert.Equal(exercise.Bars, notesByBar.Count);
        }
    }

    [Fact]
    public void Never_Asks_One_String_To_Play_Two_Notes_At_The_Same_Instant()
    {
        foreach (var exercise in ExerciseLibrary.All)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in exercise.Notes)
            {
                var key = $"{item.Beat.ToString("F3", CultureInfo.InvariantCulture)}:{item.String}";
                Assert.True(seen.Add(key), $"{exercise.Id} duplicate {key}");
            }
        }
    }

    [Fact]
    public void Keeps_Notes_Ordered_By_Start_Beat()
    {
        foreach (var exercise in ExerciseLibrary.All)
        {
            for (var index = 1; index < exercise.Notes.Count; index += 1)
            {
                Assert.True(
                    exercise.Notes[index].Beat >= exercise.Notes[index - 1].Beat,
                    $"{exercise.Id} note {index} starts before note {index - 1}");
            }
        }
    }

    [Fact]
    public void Keeps_Every_Note_Inside_The_Exercise_Scale()
    {
        foreach (var exercise in ExerciseLibrary.All)
        {
            var pcs = MusicTheory.GetScalePcs(exercise.RootPc, exercise.ScaleId).ToHashSet();
            Assert.NotEmpty(pcs);

            foreach (var item in exercise.Notes)
            {
                var note = MusicTheory.NoteAt(item.String, item.Fret, exercise.Tuning);
                Assert.True(
                    MusicTheory.IsInScale(note.Pc, exercise.RootPc, exercise.ScaleId),
                    $"{exercise.Id}: string {item.String} fret {item.Fret} = {note.Label} is outside {exercise.ScaleId}");
                Assert.False(
                    string.IsNullOrEmpty(MusicTheory.GetScaleDegreeLabel(note.Pc, exercise.RootPc, exercise.ScaleId)),
                    $"{exercise.Id}: {note.Label} has no scale-degree label");
            }
        }
    }

    [Fact]
    public void Aligns_Backing_Chords_To_Bar_Starts_When_Present()
    {
        foreach (var exercise in ExerciseLibrary.All)
        {
            if (exercise.Chords is null) continue;

            Assert.Equal(exercise.Bars, exercise.Chords.Count);
            for (var index = 0; index < exercise.Chords.Count; index += 1)
            {
                var item = exercise.Chords[index];
                Assert.Equal(index * exercise.BeatsPerBar, item.Beat, 6);
                Assert.False(string.IsNullOrWhiteSpace(item.Name), $"{exercise.Id} chord {index} name");
                Assert.InRange(item.RootPc, 0, 11);
            }
        }

        // Only the chromatic spider exercise is played without a backing progression.
        Assert.Null(Ex("spider-chromatic").Chords);
        Assert.All(
            ExerciseLibrary.All.Where(exercise => exercise.Id != "spider-chromatic"),
            exercise => Assert.NotNull(exercise.Chords));
    }

    [Fact]
    public void Starts_And_Ends_The_CMajor_Scale_Run_On_C()
    {
        var morning = Ex("morning-c-major");
        Assert.Equal(0, MusicTheory.NoteAt(morning.Notes[0].String, morning.Notes[0].Fret).Pc);
        Assert.Equal("C5", MusicTheory.NoteAt(morning.Notes[14].String, morning.Notes[14].Fret).Label);
        var last = morning.Notes[^1];
        Assert.Equal("C3", MusicTheory.NoteAt(last.String, last.Fret).Label);
        Assert.Equal(60, morning.Notes.Count);

        // The second half is the same 30-note run shifted by 16 beats.
        Assert.Equal(30, morning.Notes.Count(note => note.Beat < 16));
        for (var index = 0; index < 30; index += 1)
        {
            var first = morning.Notes[index];
            var second = morning.Notes[index + 30];
            Assert.Equal(first.String, second.String);
            Assert.Equal(first.Fret, second.Fret);
            Assert.Equal(first.Duration, second.Duration);
            Assert.Equal(first.Beat + 16, second.Beat);
        }
    }

    [Fact]
    public void Uses_Natural_Harmonics_At_The_12th_Fret_In_The_Dadgad_Piece()
    {
        var valley = Ex("valley-dadgad");
        var harmonics = valley.Notes.Where(item => item.Technique == Technique.Harmonic).ToList();
        Assert.True(harmonics.Count >= 10);
        Assert.Equal(14, harmonics.Count);
        Assert.Equal(TuningId.Dadgad, valley.Tuning);

        foreach (var item in harmonics)
        {
            Assert.Equal(12, item.Fret);
            Assert.Equal(
                MusicTheory.NoteAt(item.String, 0, valley.Tuning).Midi + 12,
                MusicTheory.NoteAt(item.String, item.Fret, valley.Tuning).Midi);
        }

        Assert.All(
            valley.Notes.Where(item => item.Technique != Technique.Harmonic),
            item => Assert.Equal(Technique.Normal, item.Technique));
    }

    [Fact]
    public void Includes_A_Twelve_Bar_Blues_With_A_I_IV_V_Progression()
    {
        var blues = Ex("nightflight-a-blues");
        Assert.Equal(12, blues.Bars);
        Assert.Equal(
            new[] { "A7", "D7", "A7", "A7", "D7", "D7", "A7", "A7", "E7", "D7", "A7", "E7" },
            blues.Chords!.Select(item => item.Name).ToArray());
        Assert.All(blues.Chords!, item => Assert.Equal(ChordQuality.Dominant7, item.Quality));
        Assert.Equal(
            new[] { 9, 2, 9, 9, 2, 2, 9, 9, 4, 2, 9, 4 },
            blues.Chords!.Select(item => item.RootPc).ToArray());
        Assert.Equal(76, blues.Notes.Count);
    }

    [Fact]
    public void Groups_Simultaneous_Notes_Into_One_Beat_Group()
    {
        var dyads = Ex("trail-dyads");
        var groups = ExerciseLibrary.GroupByBeat(dyads.Notes);
        Assert.Equal(15, groups.Count);
        Assert.Equal(2, groups[0].Count);
        Assert.Equal(
            new[] { 2, 3 },
            groups[0].Select(item => item.String).OrderBy(value => value).ToArray());
        Assert.Equal(4d, groups[^1][0].Duration);
        Assert.Equal(2, groups[^1].Count);
        Assert.Equal(28d, groups[^1][0].Beat);
        Assert.Equal(4d, groups[^1][1].Duration);

        // Every note lands in exactly one group and each group shares its start beat.
        Assert.Equal(dyads.Notes.Count, groups.Sum(group => group.Count));
        Assert.All(groups, group => Assert.All(group, item => Assert.Equal(group[0].Beat, item.Beat)));

        var single = Ex("spider-chromatic");
        Assert.Equal(96, ExerciseLibrary.GroupByBeat(single.Notes).Count);
    }

    // ------------------------------------------------------------------
    //  Additional migration guards
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("morning-c-major", 32)]
    [InlineData("dew-c-pentatonic", 16)]
    [InlineData("pine-g-major-thirds", 32)]
    [InlineData("trail-dyads", 32)]
    [InlineData("fingerprint-travis", 32)]
    [InlineData("glow-em7-arpeggio", 32)]
    [InlineData("valley-dadgad", 32)]
    [InlineData("spider-chromatic", 24)]
    [InlineData("nightflight-a-blues", 48)]
    public void LengthBeats_Is_Bars_Times_BeatsPerBar(string id, int expected)
    {
        var exercise = Ex(id);
        Assert.Equal(expected, ExerciseLibrary.LengthBeats(exercise));
        Assert.Equal(exercise.Bars * exercise.BeatsPerBar, ExerciseLibrary.LengthBeats(exercise));
    }

    [Fact]
    public void Migrates_Every_Note_And_Chord_From_The_Prototype()
    {
        var expected = new (string Id, int Notes, int? Chords, bool Featured)[]
        {
            ("morning-c-major", 60, 8, false),
            ("dew-c-pentatonic", 22, 4, false),
            ("pine-g-major-thirds", 64, 8, false),
            ("trail-dyads", 30, 8, false),
            ("fingerprint-travis", 64, 8, true),
            ("glow-em7-arpeggio", 64, 8, false),
            ("valley-dadgad", 43, 8, true),
            ("spider-chromatic", 96, null, false),
            ("nightflight-a-blues", 76, 12, true),
        };

        // The original nine prototype exercises keep their exact data; the
        // whole-neck and CAGED exercises are appended after them.
        var prototype = ExerciseLibrary.All.Take(9).ToArray();
        Assert.Equal(expected.Length, prototype.Length);
        for (var index = 0; index < expected.Length; index += 1)
        {
            var exercise = prototype[index];
            Assert.Equal(expected[index].Id, exercise.Id);
            Assert.Equal(expected[index].Notes, exercise.Notes.Count);
            Assert.Equal(expected[index].Chords, exercise.Chords?.Count);
            Assert.Equal(expected[index].Featured, exercise.Featured);
        }

        Assert.Equal(519, prototype.Sum(exercise => exercise.Notes.Count));
        Assert.Equal(64, prototype.Sum(exercise => exercise.Chords?.Count ?? 0));
    }

    private sealed record ExpectedMeta(
        string Id,
        string Title,
        string Subtitle,
        ExerciseCategory Category,
        int Level,
        int RootPc,
        ScaleId ScaleId,
        TuningId Tuning,
        int Bpm,
        int Bars,
        int DurationMin,
        ExerciseTone Tone,
        bool Featured,
        string Focus,
        string[] Tags);

    [Fact]
    public void Preserves_Prototype_Metadata_For_All_Nine_Exercises()
    {
        var expected = new ExpectedMeta[]
        {
            new("morning-c-major", "晨光", "C 大调双八度音阶", ExerciseCategory.Scale, 1, 0,
                ScaleId.Major, TuningId.Standard, 76, 8, 4, ExerciseTone.Amber, false,
                "开放把位 · 双八度音阶", ["音阶", "开放把位", "热身"]),
            new("dew-c-pentatonic", "晨露", "C 大调五声开放把位", ExerciseCategory.Scale, 1, 0,
                ScaleId.MajorPentatonic, TuningId.Standard, 72, 4, 3, ExerciseTone.Sage, false,
                "五个音，一条明亮的弧线", ["五声音阶", "开放把位", "入门"]),
            new("pine-g-major-thirds", "松风", "G 大调三度模进", ExerciseCategory.Scale, 2, 7,
                ScaleId.Major, TuningId.Standard, 86, 8, 5, ExerciseTone.Forest, false,
                "跳过一个音，手指仍知道下一站", ["三度模进", "G 大调", "把位移动"]),
            new("trail-dyads", "双声", "G/B 弦三度双音导航", ExerciseCategory.Fretboard, 2, 0,
                ScaleId.Major, TuningId.Standard, 72, 8, 4, ExerciseTone.Clay, false,
                "把两个音，听成一个形状", ["双音", "三度", "指板定位"]),
            new("fingerprint-travis", "指纹", "Travis 交替低音 · C 大调", ExerciseCategory.Fingerstyle, 2, 0,
                ScaleId.Major, TuningId.Standard, 68, 8, 6, ExerciseTone.Ink, true,
                "让低音像钟摆一样稳定", ["Travis Picking", "交替低音", "指弹"]),
            new("glow-em7-arpeggio", "微光", "Em7 分解和弦律动", ExerciseCategory.Fingerstyle, 2, 4,
                ScaleId.Minor, TuningId.Standard, 70, 8, 5, ExerciseTone.Gold, false,
                "四个和弦，一条流动的河", ["分解和弦", "Em7", "指弹律动"]),
            new("valley-dadgad", "山谷回声", "DADGAD 泛音与留白", ExerciseCategory.Fingerstyle, 2, 2,
                ScaleId.Major, TuningId.Dadgad, 60, 8, 5, ExerciseTone.Forest, true,
                "在 DADGAD 里，留白也是旋律", ["DADGAD", "泛音", "留白", "特殊调弦"]),
            new("spider-chromatic", "蛛网", "半音阶爬格 · 1–2–3–4", ExerciseCategory.Technique, 2, 0,
                ScaleId.Chromatic, TuningId.Standard, 64, 6, 4, ExerciseTone.Ink, false,
                "四根手指，各自独立又彼此同步", ["半音阶", "爬格", "手指独立性"]),
            new("nightflight-a-blues", "夜航", "A 小调布鲁斯 · 12 小节", ExerciseCategory.Scale, 3, 9,
                ScaleId.Blues, TuningId.Standard, 78, 12, 5, ExerciseTone.Clay, true,
                "十二小节，一问一答", ["布鲁斯", "12 小节", "即兴", "A 小调"]),
        };

        var prototype = ExerciseLibrary.All.Take(9).ToArray();
        Assert.Equal(expected.Length, prototype.Length);
        for (var index = 0; index < expected.Length; index += 1)
        {
            var want = expected[index];
            var actual = prototype[index];
            Assert.Equal(want.Id, actual.Id);
            Assert.Equal(want.Title, actual.Title);
            Assert.Equal(want.Subtitle, actual.Subtitle);
            Assert.Equal(want.Category, actual.Category);
            Assert.Equal(want.Level, actual.Level);
            Assert.Equal(want.RootPc, actual.RootPc);
            Assert.Equal(want.ScaleId, actual.ScaleId);
            Assert.Equal(want.Tuning, actual.Tuning);
            Assert.Equal(want.Bpm, actual.Bpm);
            Assert.Equal(4, actual.BeatsPerBar);
            Assert.Equal(want.Bars, actual.Bars);
            Assert.Equal(want.DurationMin, actual.DurationMin);
            Assert.Equal(want.Tone, actual.Tone);
            Assert.Equal(want.Featured, actual.Featured);
            Assert.Equal(want.Focus, actual.Focus);
            Assert.Equal(want.Tags, actual.Tags);
            Assert.True(actual.Description.Length > 20, $"{actual.Id} description");
            Assert.Equal(3, actual.Goals.Length);
            Assert.Equal(3, actual.Tips.Length);
            Assert.Equal(3, actual.Steps.Length);
            Assert.All(actual.Goals, goal => Assert.False(string.IsNullOrWhiteSpace(goal)));
            Assert.All(actual.Tips, tip => Assert.False(string.IsNullOrWhiteSpace(tip)));
            Assert.All(actual.Steps, step => Assert.False(string.IsNullOrWhiteSpace(step)));
        }
    }

    [Fact]
    public void Featured_Exercises_Are_The_Three_Prototype_Highlights()
    {
        Assert.Equal(
            new[] { "fingerprint-travis", "valley-dadgad", "nightflight-a-blues" },
            ExerciseLibrary.Featured.Select(exercise => exercise.Id).ToArray());
        Assert.Equal(3, ExerciseLibrary.Featured.Count);
        Assert.All(ExerciseLibrary.Featured, exercise => Assert.True(exercise.Featured));
        Assert.Same(ExerciseLibrary.ById["fingerprint-travis"], ExerciseLibrary.Featured[0]);
    }

    [Fact]
    public void Preserves_Right_Hand_And_Left_Hand_Fingerings()
    {
        var fingerprint = Ex("fingerprint-travis");
        Assert.Equal(64, fingerprint.Notes.Count);
        Assert.All(fingerprint.Notes, item => Assert.NotNull(item.Right));
        Assert.Equal(16, fingerprint.Notes.Count(item => item.Right == RightHand.P));
        Assert.Equal(32, fingerprint.Notes.Count(item => item.Right == RightHand.M));
        Assert.Equal(16, fingerprint.Notes.Count(item => item.Right == RightHand.I));
        Assert.Equal(0, fingerprint.Notes.Count(item => item.Right == RightHand.A));

        var glow = Ex("glow-em7-arpeggio");
        Assert.Equal(64, glow.Notes.Count);
        Assert.All(glow.Notes, item => Assert.NotNull(item.Right));
        Assert.Equal(8, glow.Notes.Count(item => item.Right == RightHand.P));
        Assert.Equal(24, glow.Notes.Count(item => item.Right == RightHand.M));
        Assert.Equal(16, glow.Notes.Count(item => item.Right == RightHand.I));
        Assert.Equal(16, glow.Notes.Count(item => item.Right == RightHand.A));

        var spider = Ex("spider-chromatic");
        Assert.Equal(96, spider.Notes.Count);
        Assert.All(spider.Notes, item => Assert.InRange(item.Finger ?? 0, 1, 4));
        Assert.Equal(24, spider.Notes.Count(item => item.Finger == 1));
        Assert.Equal(24, spider.Notes.Count(item => item.Finger == 2));
        Assert.Equal(24, spider.Notes.Count(item => item.Finger == 3));
        Assert.Equal(24, spider.Notes.Count(item => item.Finger == 4));
        Assert.All(spider.Notes, item => Assert.Equal(0.25, item.Duration));

        // First note: low E string, 1st fret, index finger. Last note: same string and
        // fret with the index finger again, closing the final 4–3–2–1 pass.
        Assert.Equal(6, spider.Notes[0].String);
        Assert.Equal(1, spider.Notes[0].Fret);
        Assert.Equal(1, spider.Notes[0].Finger);
        Assert.Equal(0d, spider.Notes[0].Beat);
        Assert.Equal(6, spider.Notes[^1].String);
        Assert.Equal(1, spider.Notes[^1].Fret);
        Assert.Equal(1, spider.Notes[^1].Finger);
        Assert.Equal(23.75, spider.Notes[^1].Beat);

        // Only the Travis/arpeggio pieces carry right-hand fingers, the spider carries
        // left-hand fingers, and the DADGAD piece carries harmonics. Everything else is
        // plain notes with no fingering annotations.
        var plain = new[]
        {
            "morning-c-major", "dew-c-pentatonic", "pine-g-major-thirds", "trail-dyads", "nightflight-a-blues",
        };
        Assert.All(plain, id => Assert.All(Ex(id).Notes, item =>
        {
            Assert.Null(item.Finger);
            Assert.Null(item.Right);
            Assert.Equal(Technique.Normal, item.Technique);
        }));
        Assert.All(
            new[] { "fingerprint-travis", "glow-em7-arpeggio" }.Select(Ex),
            exercise => Assert.All(exercise.Notes, item =>
            {
                Assert.Null(item.Finger);
                Assert.NotNull(item.Right);
                Assert.Equal(Technique.Normal, item.Technique);
            }));
    }

    [Fact]
    public void GroupByBeat_Orders_Groups_And_Keeps_Input_Order()
    {
        Assert.Empty(ExerciseLibrary.GroupByBeat(Array.Empty<ExerciseNote>()));

        var unordered = new[]
        {
            new ExerciseNote { String = 1, Fret = 0, Beat = 2, Duration = 1 },
            new ExerciseNote { String = 2, Fret = 0, Beat = 0.5, Duration = 1 },
            new ExerciseNote { String = 3, Fret = 0, Beat = 2.0004, Duration = 1 },
            new ExerciseNote { String = 4, Fret = 0, Beat = 2.00049, Duration = 1 },
        };
        var grouped = ExerciseLibrary.GroupByBeat(unordered);
        Assert.Equal(2, grouped.Count);
        Assert.Single(grouped[0]);
        Assert.Same(unordered[1], grouped[0][0]);
        Assert.Equal(3, grouped[1].Count);
        Assert.Same(unordered[0], grouped[1][0]);
        Assert.Same(unordered[2], grouped[1][1]);
        Assert.Same(unordered[3], grouped[1][2]);

        // Every exercise round-trips through the grouping without losing a note.
        foreach (var exercise in ExerciseLibrary.All)
        {
            var groups = ExerciseLibrary.GroupByBeat(exercise.Notes);
            Assert.Equal(exercise.Notes.Count, groups.Sum(group => group.Count));
            for (var index = 1; index < groups.Count; index += 1)
            {
                Assert.True(
                    groups[index][0].Beat > groups[index - 1][0].Beat,
                    $"{exercise.Id} group {index} is not ordered after the previous group");
            }
        }
    }

    [Fact]
    public void Exposes_Display_Labels_For_Every_Category_And_Level()
    {
        Assert.Equal("音阶与模进", ExerciseLibrary.CategoryLabels[ExerciseCategory.Scale]);
        Assert.Equal("指板定位", ExerciseLibrary.CategoryLabels[ExerciseCategory.Fretboard]);
        Assert.Equal("指弹表达", ExerciseLibrary.CategoryLabels[ExerciseCategory.Fingerstyle]);
        Assert.Equal("技法专项", ExerciseLibrary.CategoryLabels[ExerciseCategory.Technique]);
        Assert.Equal(4, ExerciseLibrary.CategoryLabels.Count);

        Assert.Equal("入门", ExerciseLibrary.LevelLabels[1]);
        Assert.Equal("进阶", ExerciseLibrary.LevelLabels[2]);
        Assert.Equal("挑战", ExerciseLibrary.LevelLabels[3]);
        Assert.Equal(3, ExerciseLibrary.LevelLabels.Count);
    }
}
