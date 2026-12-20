using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Core.Tests;

public class ChordLibraryTests
{
    private static readonly string[] ExpectedIds =
    [
        "c", "g", "d", "a", "e", "f", "am", "em", "dm", "bm",
        "cmaj7", "fmaj7", "g7", "d7", "a7", "am7", "em7", "dm7",
        "dsus4", "asus2", "cadd9",
    ];

    /// <summary>Sorted pitch classes each chord must sound in standard tuning.</summary>
    public static TheoryData<string, int, int[]> ExpectedPitches => new()
    {
        { "c", 0, [0, 4, 7] },
        { "g", 7, [2, 7, 11] },
        { "d", 2, [2, 6, 9] },
        { "a", 9, [1, 4, 9] },
        { "e", 4, [4, 8, 11] },
        { "f", 5, [0, 5, 9] },
        { "am", 9, [0, 4, 9] },
        { "em", 4, [4, 7, 11] },
        { "dm", 2, [2, 5, 9] },
        { "bm", 11, [2, 6, 11] },
        { "cmaj7", 0, [0, 4, 7, 11] },
        { "fmaj7", 5, [0, 4, 5, 9] },
        { "g7", 7, [2, 5, 7, 11] },
        { "d7", 2, [0, 2, 6, 9] },
        { "a7", 9, [1, 4, 7, 9] },
        { "am7", 9, [0, 4, 7, 9] },
        { "em7", 4, [2, 4, 7, 11] },
        { "dm7", 2, [0, 2, 5, 9] },
        { "dsus4", 2, [2, 7, 9] },
        { "asus2", 9, [4, 9, 11] },
        { "cadd9", 0, [0, 2, 4, 7] },
    };

    /// <summary>Name, full name, category, level and barre (0/0/0 = no barre).</summary>
    public static TheoryData<string, string, string, ChordCategory, int, int, int, int> ExpectedMetadata => new()
    {
        { "c", "C", "C 大三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "g", "G", "G 大三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "d", "D", "D 大三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "a", "A", "A 大三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "e", "E", "E 大三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "f", "F", "F 大三和弦（大横按）", ChordCategory.Barre, 2, 1, 6, 1 },
        { "am", "Am", "A 小三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "em", "Em", "E 小三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "dm", "Dm", "D 小三和弦", ChordCategory.Open, 1, 0, 0, 0 },
        { "bm", "Bm", "B 小三和弦（A 型横按）", ChordCategory.Barre, 2, 2, 5, 1 },
        { "cmaj7", "Cmaj7", "C 大七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "fmaj7", "Fmaj7", "F 大七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "g7", "G7", "G 属七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "d7", "D7", "D 属七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "a7", "A7", "A 属七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "am7", "Am7", "A 小七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "em7", "Em7", "E 小七和弦", ChordCategory.Seventh, 1, 0, 0, 0 },
        { "dm7", "Dm7", "D 小七和弦", ChordCategory.Seventh, 2, 1, 2, 1 },
        { "dsus4", "Dsus4", "D 挂四和弦", ChordCategory.Color, 1, 0, 0, 0 },
        { "asus2", "Asus2", "A 挂二和弦", ChordCategory.Color, 1, 0, 0, 0 },
        { "cadd9", "Cadd9", "C 加九和弦", ChordCategory.Color, 2, 0, 0, 0 },
    };

    /// <summary>Frets and left-hand fingers, low E -> high e, straight from the prototype.</summary>
    public static TheoryData<string, int[], int[]> ExpectedFingerings => new()
    {
        { "c", [-1, 3, 2, 0, 1, 0], [0, 3, 2, 0, 1, 0] },
        { "g", [3, 2, 0, 0, 0, 3], [2, 1, 0, 0, 0, 3] },
        { "d", [-1, -1, 0, 2, 3, 2], [0, 0, 0, 1, 3, 2] },
        { "a", [-1, 0, 2, 2, 2, 0], [0, 0, 1, 2, 3, 0] },
        { "e", [0, 2, 2, 1, 0, 0], [0, 2, 3, 1, 0, 0] },
        { "f", [1, 3, 3, 2, 1, 1], [1, 3, 4, 2, 1, 1] },
        { "am", [-1, 0, 2, 2, 1, 0], [0, 0, 2, 3, 1, 0] },
        { "em", [0, 2, 2, 0, 0, 0], [0, 2, 3, 0, 0, 0] },
        { "dm", [-1, -1, 0, 2, 3, 1], [0, 0, 0, 2, 3, 1] },
        { "bm", [-1, 2, 4, 4, 3, 2], [0, 1, 3, 4, 2, 1] },
        { "cmaj7", [-1, 3, 2, 0, 0, 0], [0, 3, 2, 0, 0, 0] },
        { "fmaj7", [-1, -1, 3, 2, 1, 0], [0, 0, 3, 2, 1, 0] },
        { "g7", [3, 2, 0, 0, 0, 1], [2, 1, 0, 0, 0, 3] },
        { "d7", [-1, -1, 0, 2, 1, 2], [0, 0, 0, 2, 1, 3] },
        { "a7", [-1, 0, 2, 0, 2, 0], [0, 0, 2, 0, 3, 0] },
        { "am7", [-1, 0, 2, 0, 1, 0], [0, 0, 2, 0, 1, 0] },
        { "em7", [0, 2, 0, 0, 0, 0], [0, 2, 0, 0, 0, 0] },
        { "dm7", [-1, -1, 0, 2, 1, 1], [0, 0, 0, 2, 1, 1] },
        { "dsus4", [-1, -1, 0, 2, 3, 3], [0, 0, 0, 1, 2, 3] },
        { "asus2", [-1, 0, 2, 2, 0, 0], [0, 0, 1, 2, 0, 0] },
        { "cadd9", [-1, 3, 2, 0, 3, 0], [0, 3, 2, 0, 4, 0] },
    };

    /// <summary>Description, tip and tags preserved verbatim from the prototype.</summary>
    public static TheoryData<string, string, string, string[]> ExpectedCopy => new()
    {
        { "c", "最熟悉的开放把位，也是 CAGED 的起点。根音在 5 弦 3 品与 2 弦 1 品。", "指尖立起来，别碰到 1 弦空弦；先同时拨响 5–1 弦，再逐根听。", ["CAGED · C 型", "开放把位"] },
        { "g", "六根弦全部发声的开放和弦。3 弦、2 弦、1 弦的空弦构成明亮的高音。", "按 6 弦 3 品时手腕略微前送，不要用指腹压住 5 弦。", ["开放把位", "全弦发声"] },
        { "d", "只弹下面四根弦，像一个收紧的小三角。4 弦空弦是根音 D。", "右手从 4 弦开始拨或扫，避免碰到 6、5 弦。", ["开放把位", "四弦"] },
        { "a", "三根手指挤在 2 品，空弦 A 与高音 e 像两侧的护栏。", "如果三根手指太挤，可以先用小横按（食指压 4、3、2 弦 2 品）。", ["开放把位", "小横按替代"] },
        { "e", "六弦全响的开放和弦，也是 E 型横按和弦的“母版”。", "食指按 3 弦 1 品时稍微侧躺，给 2 弦 2 品留出空间。", ["CAGED · E 型", "开放把位"] },
        { "f", "横按的入门关。食指横压 1 品，其余三指搭出 E 型骨架。", "食指靠近品丝、略向外侧滚，用指骨侧面而不是指腹发力。", ["CAGED · E 型", "大横按"] },
        { "am", "把 A 大三和弦的 2 弦 2 品降半音到 1 品，色彩立刻变暗。", "对比 A 与 Am 的 2 弦音：C♯ 与 C，只用移动一根手指。", ["开放把位", "大/小调对比"] },
        { "em", "只用两根手指的开放小和弦，空弦共振非常丰满。", "把 Em 的 3 弦 2 品放开，就变成 E5；试试听两种色彩的差别。", ["开放把位", "两根手指"] },
        { "dm", "D 大三和弦的 1 弦 2 品降到 1 品，得到 D 小三和弦。", "食指按 1 弦 1 品时不要碰到 2 弦 3 品，否则 D 会消失。", ["开放把位", "四弦"] },
        { "bm", "A 型小和弦横按：食指在 2 品压住 5–1 弦，其余手指补出 Am 的形状。", "先只按食指横按，确认 5 根弦都能响，再加另外三根手指。", ["CAGED · A 型", "横按"] },
        { "cmaj7", "把 C 和弦的 2 弦 1 品放开，B 音带来一层柔和的“未完成感”。", "与 C 交替弹奏，专注听 2 弦上 C 与 B 的差别。", ["开放把位", "大七和弦"] },
        { "fmaj7", "不用横按的 F 大七：4 弦 3 品、3 弦 2 品、2 弦 1 品，加上 1 弦空弦。", "这是指弹里非常常用的“柔软的 F”，适合接在 C 或 Em 后面。", ["开放把位", "指弹常用"] },
        { "g7", "在 G 和弦上把 1 弦 3 品换成 1 品，F 音带来回到 C 的拉力。", "听 G → G7 → C 的解决，感受导音 F → E 的走向。", ["属七", "解决到 C"] },
        { "d7", "D 和弦的 2 弦 3 品降到 1 品，C 音让它产生向前走的动力。", "在 G 大调里，D7 常常是回到 G 之前的最后一站。", ["开放把位", "属七"] },
        { "a7", "只按两根手指的属七和弦，是 12 小节布鲁斯的 I 级与 V 级常客。", "把 3 弦空弦 G 与 2 弦 2 品 C♯ 同时听，这就是属七的张力。", ["布鲁斯", "开放把位"] },
        { "am7", "Am 的 3 弦 2 品放开成空弦 G，少了一点忧郁，多了一点松弛。", "Am7 → D7 → G 是民谣里很顺耳的一条进行，试着用分解和弦弹。", ["开放把位", "指弹常用"] },
        { "em7", "只需一根手指的 Em7，空弦音像一面很宽的和声背景。", "搭配《微光》练习：先按住 Em7，再按 p–m–i–a 的顺序逐个拨响。", ["开放把位", "指弹常用"] },
        { "dm7", "用食指小横按 1 弦与 2 弦的 1 品，加上 3 弦 2 品。", "食指只负责最上面两根弦，别把 4 弦空弦碰闷。", ["小横按", "指弹常用"] },
        { "dsus4", "把 D 的 1 弦 2 品升到 3 品，F♯ 变成 G，制造悬而未决的期待。", "Dsus4 → D 的解决只需移动 1 弦一根手指，是指弹里最常用的“呼吸”。", ["挂留", "Dsus4 → D"] },
        { "asus2", "用 B 音替代 A 和弦的三音 C♯，音响变得通透、开放。", "Asus2 与 Em7 只差低音，适合写一段有空间感的分解和弦。", ["挂留", "空弦色彩"] },
        { "cadd9", "在 C 和弦上加入 2 弦 3 品的 D 音，像给画面加了一层空气感。", "用无名指或小指按 2 弦 3 品；从 C 换到 Cadd9 时其他手指保持不动。", ["指弹常用", "加九"] },
    };

    /// <summary>Id, shape name, position, frets, fingers and barre (0/0/0 = no barre).</summary>
    public static TheoryData<string, string, string, int[], int[], int, int, int> ExpectedCaged => new()
    {
        { "caged-c", "C 型", "0–3 品", [-1, 3, 2, 0, 1, 0], [0, 3, 2, 0, 1, 0], 0, 0, 0 },
        { "caged-a", "A 型", "3–5 品", [-1, 3, 5, 5, 5, 3], [0, 1, 2, 3, 4, 1], 3, 5, 1 },
        { "caged-g", "G 型", "5–8 品", [8, 7, 5, 5, 5, 8], [3, 2, 1, 1, 1, 4], 5, 4, 2 },
        { "caged-e", "E 型", "8–10 品", [8, 10, 10, 9, 8, 8], [1, 3, 4, 2, 1, 1], 8, 6, 1 },
        { "caged-d", "D 型", "10–13 品", [-1, -1, 10, 12, 13, 12], [0, 0, 1, 3, 4, 2], 0, 0, 0 },
    };

    private static List<(int String, int Pc)> SoundingNotes(int[] frets)
    {
        var notes = new List<(int String, int Pc)>();
        for (var index = 0; index < frets.Length; index += 1)
        {
            var fret = frets[index];
            if (fret < 0) continue;
            var stringNumber = 6 - index;
            notes.Add((stringNumber, MusicTheory.PcAt(stringNumber, fret, TuningId.Standard)));
        }
        return notes;
    }

    private static int[] DistinctSortedPcs(IEnumerable<(int String, int Pc)> notes) =>
        notes.Select(note => note.Pc).Distinct().OrderBy(pc => pc).ToArray();

    [Fact]
    public void All_HasTwentyOneChords_InPrototypeOrder()
    {
        Assert.Equal(21, ChordLibrary.All.Count);
        Assert.Equal(ExpectedIds, ChordLibrary.All.Select(chord => chord.Id).ToArray());
        Assert.Equal(21, ChordLibrary.All.Select(chord => chord.Id).Distinct().Count());
        Assert.Equal(21, ChordLibrary.All.Select(chord => chord.FullName).Distinct().Count());
    }

    [Fact]
    public void ById_IndexesEveryChord_AndIsCaseSensitive()
    {
        Assert.Equal(ChordLibrary.All.Count, ChordLibrary.ById.Count);
        foreach (var chord in ChordLibrary.All)
        {
            Assert.True(ChordLibrary.ById.TryGetValue(chord.Id, out var found), $"missing id {chord.Id}");
            Assert.Same(chord, found);
        }

        Assert.False(ChordLibrary.ById.ContainsKey("not-a-chord"));
        Assert.False(ChordLibrary.ById.ContainsKey("C"));
        Assert.False(ChordLibrary.ById.ContainsKey("CMAJ7"));
    }

    [Fact]
    public void EveryChord_HasSixStrings_AndValidFingerings()
    {
        foreach (var chord in ChordLibrary.All)
        {
            Assert.Equal(6, chord.Frets.Length);
            Assert.Equal(6, chord.Fingers.Length);
            Assert.InRange(chord.RootPc, 0, 11);
            Assert.InRange(chord.Level, 1, 3);
            Assert.Contains(chord.Frets, fret => fret >= 0);
            Assert.NotEmpty(chord.Tags);
            Assert.All(chord.Tags, tag => Assert.False(string.IsNullOrWhiteSpace(tag)));

            for (var index = 0; index < 6; index += 1)
            {
                var fret = chord.Frets[index];
                var finger = chord.Fingers[index];
                var stringNumber = 6 - index;
                Assert.True(fret >= -1, $"{chord.Id}: string {stringNumber} has invalid fret {fret}");
                Assert.InRange(finger, 0, 4);
                if (fret > 0)
                {
                    Assert.True(finger > 0, $"{chord.Id}: fretted string {stringNumber} must use a finger");
                }
                else
                {
                    Assert.Equal(0, finger);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(ExpectedFingerings))]
    public void EveryChord_HasExpectedFretsAndFingers(string id, int[] frets, int[] fingers)
    {
        var chord = ChordLibrary.ById[id];
        Assert.Equal(frets, chord.Frets);
        Assert.Equal(fingers, chord.Fingers);
    }

    [Theory]
    [MemberData(nameof(ExpectedPitches))]
    public void EveryChord_SoundsExpectedPitchClasses_AndContainsItsRoot(string id, int rootPc, int[] expectedPcs)
    {
        var chord = ChordLibrary.ById[id];
        Assert.Equal(rootPc, chord.RootPc);

        var sounding = SoundingNotes(chord.Frets);
        Assert.NotEmpty(sounding);
        Assert.Equal(expectedPcs, DistinctSortedPcs(sounding));
        Assert.Contains(sounding, note => note.Pc == rootPc);
        Assert.Equal(rootPc, sounding[0].Pc);
    }

    [Fact]
    public void EveryChord_HasItsRootInTheBass()
    {
        foreach (var chord in ChordLibrary.All)
        {
            var sounding = SoundingNotes(chord.Frets);
            Assert.Equal(chord.RootPc, sounding[0].Pc);
        }
    }

    [Theory]
    [MemberData(nameof(ExpectedMetadata))]
    public void EveryChord_HasExpectedMetadata(
        string id,
        string name,
        string fullName,
        ChordCategory category,
        int level,
        int barreFret,
        int barreFrom,
        int barreTo)
    {
        var chord = ChordLibrary.ById[id];
        Assert.Equal(name, chord.Name);
        Assert.Equal(fullName, chord.FullName);
        Assert.Equal(category, chord.Category);
        Assert.Equal(level, chord.Level);

        ChordBarre? expectedBarre = barreFret == 0 ? null : new ChordBarre(barreFret, barreFrom, barreTo);
        Assert.Equal(expectedBarre, chord.Barre);
    }

    [Theory]
    [MemberData(nameof(ExpectedCopy))]
    public void EveryChord_PreservesPrototypeCopy(string id, string description, string tip, string[] tags)
    {
        var chord = ChordLibrary.ById[id];
        Assert.Equal(description, chord.Description);
        Assert.Equal(tip, chord.Tip);
        Assert.Equal(tags, chord.Tags);
    }

    [Fact]
    public void BarreChords_HaveConsistentBarreFingerings()
    {
        var barreChords = ChordLibrary.All.Where(chord => chord.Barre is not null).ToArray();
        Assert.Equal(["f", "bm", "dm7"], barreChords.Select(chord => chord.Id).ToArray());

        foreach (var chord in barreChords)
        {
            var barre = chord.Barre!;
            Assert.InRange(barre.Fret, 1, 4);
            Assert.InRange(barre.From, 1, 6);
            Assert.InRange(barre.To, 1, 6);
            Assert.True(barre.From > barre.To, $"{chord.Id}: a barre runs from a lower string number to a higher one");
            Assert.Equal(barre.Fret, chord.Frets[6 - barre.From]);
            Assert.Equal(barre.Fret, chord.Frets[6 - barre.To]);
            Assert.Equal(1, chord.Fingers[6 - barre.From]);
            Assert.Equal(1, chord.Fingers[6 - barre.To]);
        }
    }

    [Fact]
    public void CategoriesLevelsAndLabels_MatchPrototype()
    {
        Assert.Equal(8, ChordLibrary.All.Count(chord => chord.Category == ChordCategory.Open));
        Assert.Equal(2, ChordLibrary.All.Count(chord => chord.Category == ChordCategory.Barre));
        Assert.Equal(8, ChordLibrary.All.Count(chord => chord.Category == ChordCategory.Seventh));
        Assert.Equal(3, ChordLibrary.All.Count(chord => chord.Category == ChordCategory.Color));

        Assert.Equal(17, ChordLibrary.All.Count(chord => chord.Level == 1));
        Assert.Equal(4, ChordLibrary.All.Count(chord => chord.Level == 2));
        Assert.Equal(0, ChordLibrary.All.Count(chord => chord.Level == 3));

        Assert.Equal(4, ChordLibrary.CategoryLabels.Count);
        Assert.Equal("开放和弦", ChordLibrary.CategoryLabels[ChordCategory.Open]);
        Assert.Equal("横按进阶", ChordLibrary.CategoryLabels[ChordCategory.Barre]);
        Assert.Equal("七和弦", ChordLibrary.CategoryLabels[ChordCategory.Seventh]);
        Assert.Equal("色彩和弦", ChordLibrary.CategoryLabels[ChordCategory.Color]);
        Assert.All(Enum.GetValues<ChordCategory>(), category => Assert.True(ChordLibrary.CategoryLabels.ContainsKey(category)));
    }

    [Theory]
    [InlineData(new[] { -1, 3, 2, 0, 1, 0 }, 1)] // C: open string present
    [InlineData(new[] { -1, 0, 2, 2, 2, 0 }, 1)] // A: open string present
    [InlineData(new[] { 1, 3, 3, 2, 1, 1 }, 1)] // F: highest fret 3 <= 4
    [InlineData(new[] { -1, 2, 4, 4, 3, 2 }, 1)] // Bm: highest fret 4 <= 4, so base is 1
    [InlineData(new[] { -1, 3, 5, 5, 5, 3 }, 3)] // CAGED A
    [InlineData(new[] { 8, 7, 5, 5, 5, 8 }, 5)] // CAGED G
    [InlineData(new[] { 8, 10, 10, 9, 8, 8 }, 8)] // CAGED E
    [InlineData(new[] { -1, -1, 10, 12, 13, 12 }, 10)] // CAGED D
    [InlineData(new[] { 0, 5, 7, 7, 6, 5 }, 1)] // an open string always wins
    [InlineData(new[] { -1, -1, -1, -1, -1, -1 }, 1)] // nothing fretted
    [InlineData(new[] { 5, -1, -1, -1, -1, -1 }, 5)] // a single high fret
    [InlineData(new[] { 2, 5, -1, -1, -1, -1 }, 2)] // lowest positive fret becomes the base
    public void ChordBaseFret_MatchesPrototypeRule(int[] frets, int expected)
    {
        Assert.Equal(expected, ChordLibrary.ChordBaseFret(frets));
    }

    [Fact]
    public void ChordBaseFret_HandlesEmptyInput_AndEveryLibraryChordStartsAtFretOne()
    {
        Assert.Equal(1, ChordLibrary.ChordBaseFret([]));
        Assert.All(ChordLibrary.All, chord => Assert.Equal(1, ChordLibrary.ChordBaseFret(chord.Frets)));
    }

    [Fact]
    public void CagedCMajor_HasFiveShapes_OrderedUpTheNeck()
    {
        Assert.Equal(5, ChordLibrary.CagedCMajor.Count);
        Assert.Equal(
            ["caged-c", "caged-a", "caged-g", "caged-e", "caged-d"],
            ChordLibrary.CagedCMajor.Select(shape => shape.Id).ToArray());
        Assert.Equal(
            ["C 型", "A 型", "G 型", "E 型", "D 型"],
            ChordLibrary.CagedCMajor.Select(shape => shape.Shape).ToArray());
        Assert.Equal(
            ["0–3 品", "3–5 品", "5–8 品", "8–10 品", "10–13 品"],
            ChordLibrary.CagedCMajor.Select(shape => shape.Position).ToArray());
        Assert.Equal(
            [1, 3, 5, 8, 10],
            ChordLibrary.CagedCMajor.Select(shape => ChordLibrary.ChordBaseFret(shape.Frets)).ToArray());
    }

    [Theory]
    [MemberData(nameof(ExpectedCaged))]
    public void CagedShapes_MatchExpectedFingerings(
        string id,
        string shape,
        string position,
        int[] frets,
        int[] fingers,
        int barreFret,
        int barreFrom,
        int barreTo)
    {
        var actual = ChordLibrary.CagedCMajor.Single(item => item.Id == id);
        Assert.Equal(shape, actual.Shape);
        Assert.Equal(position, actual.Position);
        Assert.Equal(frets, actual.Frets);
        Assert.Equal(fingers, actual.Fingers);

        ChordBarre? expectedBarre = barreFret == 0 ? null : new ChordBarre(barreFret, barreFrom, barreTo);
        Assert.Equal(expectedBarre, actual.Barre);
        Assert.Equal(6, actual.Frets.Length);
        Assert.Equal(6, actual.Fingers.Length);
    }

    [Fact]
    public void CagedShapes_AreValidCMajorShapes_WithTheRootInTheBass()
    {
        var cMajor = new[] { 0, 4, 7 };

        foreach (var shape in ChordLibrary.CagedCMajor)
        {
            Assert.Equal(6, shape.Frets.Length);
            Assert.Equal(6, shape.Fingers.Length);

            for (var index = 0; index < 6; index += 1)
            {
                var fret = shape.Frets[index];
                var finger = shape.Fingers[index];
                Assert.True(fret >= -1, $"{shape.Id}: invalid fret {fret}");
                Assert.InRange(finger, 0, 4);
                if (fret > 0)
                {
                    Assert.True(finger > 0, $"{shape.Id}: fretted string {6 - index} must use a finger");
                }
                else
                {
                    Assert.Equal(0, finger);
                }
            }

            var sounding = SoundingNotes(shape.Frets);
            Assert.NotEmpty(sounding);
            Assert.Equal(cMajor, DistinctSortedPcs(sounding));
            Assert.Contains(sounding, note => note.Pc == 0);
            Assert.Equal(0, sounding[0].Pc);
        }
    }

    [Fact]
    public void CagedShapes_WithBarre_HaveConsistentBarreFingerings()
    {
        var withBarre = ChordLibrary.CagedCMajor.Where(shape => shape.Barre is not null).ToArray();
        Assert.Equal(["caged-a", "caged-g", "caged-e"], withBarre.Select(shape => shape.Id).ToArray());

        foreach (var shape in withBarre)
        {
            var barre = shape.Barre!;
            Assert.True(barre.From > barre.To, $"{shape.Id}: a barre runs from a lower string number to a higher one");
            Assert.Equal(barre.Fret, shape.Frets[6 - barre.From]);
            Assert.Equal(barre.Fret, shape.Frets[6 - barre.To]);
            Assert.Equal(1, shape.Fingers[6 - barre.From]);
            Assert.Equal(1, shape.Fingers[6 - barre.To]);
        }
    }

    [Fact]
    public void CagedCMajor_FirstShape_IsTheOpenCChord()
    {
        var cChord = ChordLibrary.ById["c"];
        var cShape = ChordLibrary.CagedCMajor[0];

        Assert.Equal("caged-c", cShape.Id);
        Assert.Equal("C 型", cShape.Shape);
        Assert.Equal("0–3 品", cShape.Position);
        Assert.Equal(cChord.Frets, cShape.Frets);
        Assert.Equal(cChord.Fingers, cShape.Fingers);
        Assert.Null(cShape.Barre);
        Assert.Equal(cChord.Barre, cShape.Barre);
    }

    [Fact]
    public void CagedShapes_AreMovable_TransposingUpTwoFretsGivesDMajor()
    {
        var dMajor = new[] { 2, 6, 9 };

        foreach (var shape in ChordLibrary.CagedCMajor)
        {
            var shifted = shape.Frets.Select(fret => fret < 0 ? -1 : fret + 2).ToArray();
            Assert.Equal(dMajor, DistinctSortedPcs(SoundingNotes(shifted)));
        }
    }
}
