using Fretloom.Core;

namespace Fretloom.Core.Data;

/// <summary>
/// The chord atlas migrated from the Fretloom prototype (<c>src/data/chords.ts</c>):
/// 21 common chords (open, barre, seventh and colour voicings) plus the five
/// movable CAGED shapes for C major, ordered up the neck.
/// </summary>
public static class ChordLibrary
{
    /// <summary>Muted string marker used by <see cref="ChordDef.Frets"/> and CAGED shapes.</summary>
    private const int X = -1;

    /// <summary>All 21 chords in the prototype's display order.</summary>
    public static IReadOnlyList<ChordDef> All { get; } =
    [
        new ChordDef
        {
            Id = "c",
            Name = "C",
            FullName = "C 大三和弦",
            RootPc = 0,
            Frets = [X, 3, 2, 0, 1, 0],
            Fingers = [0, 3, 2, 0, 1, 0],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "最熟悉的开放把位，也是 CAGED 的起点。根音在 5 弦 3 品与 2 弦 1 品。",
            Tip = "指尖立起来，别碰到 1 弦空弦；先同时拨响 5–1 弦，再逐根听。",
            Tags = ["CAGED · C 型", "开放把位"],
        },
        new ChordDef
        {
            Id = "g",
            Name = "G",
            FullName = "G 大三和弦",
            RootPc = 7,
            Frets = [3, 2, 0, 0, 0, 3],
            Fingers = [2, 1, 0, 0, 0, 3],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "六根弦全部发声的开放和弦。3 弦、2 弦、1 弦的空弦构成明亮的高音。",
            Tip = "按 6 弦 3 品时手腕略微前送，不要用指腹压住 5 弦。",
            Tags = ["开放把位", "全弦发声"],
        },
        new ChordDef
        {
            Id = "d",
            Name = "D",
            FullName = "D 大三和弦",
            RootPc = 2,
            Frets = [X, X, 0, 2, 3, 2],
            Fingers = [0, 0, 0, 1, 3, 2],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "只弹下面四根弦，像一个收紧的小三角。4 弦空弦是根音 D。",
            Tip = "右手从 4 弦开始拨或扫，避免碰到 6、5 弦。",
            Tags = ["开放把位", "四弦"],
        },
        new ChordDef
        {
            Id = "a",
            Name = "A",
            FullName = "A 大三和弦",
            RootPc = 9,
            Frets = [X, 0, 2, 2, 2, 0],
            Fingers = [0, 0, 1, 2, 3, 0],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "三根手指挤在 2 品，空弦 A 与高音 e 像两侧的护栏。",
            Tip = "如果三根手指太挤，可以先用小横按（食指压 4、3、2 弦 2 品）。",
            Tags = ["开放把位", "小横按替代"],
        },
        new ChordDef
        {
            Id = "e",
            Name = "E",
            FullName = "E 大三和弦",
            RootPc = 4,
            Frets = [0, 2, 2, 1, 0, 0],
            Fingers = [0, 2, 3, 1, 0, 0],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "六弦全响的开放和弦，也是 E 型横按和弦的“母版”。",
            Tip = "食指按 3 弦 1 品时稍微侧躺，给 2 弦 2 品留出空间。",
            Tags = ["CAGED · E 型", "开放把位"],
        },
        new ChordDef
        {
            Id = "f",
            Name = "F",
            FullName = "F 大三和弦（大横按）",
            RootPc = 5,
            Frets = [1, 3, 3, 2, 1, 1],
            Fingers = [1, 3, 4, 2, 1, 1],
            Barre = new ChordBarre(1, 6, 1),
            Category = ChordCategory.Barre,
            Level = 2,
            Description = "横按的入门关。食指横压 1 品，其余三指搭出 E 型骨架。",
            Tip = "食指靠近品丝、略向外侧滚，用指骨侧面而不是指腹发力。",
            Tags = ["CAGED · E 型", "大横按"],
        },
        new ChordDef
        {
            Id = "am",
            Name = "Am",
            FullName = "A 小三和弦",
            RootPc = 9,
            Frets = [X, 0, 2, 2, 1, 0],
            Fingers = [0, 0, 2, 3, 1, 0],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "把 A 大三和弦的 2 弦 2 品降半音到 1 品，色彩立刻变暗。",
            Tip = "对比 A 与 Am 的 2 弦音：C♯ 与 C，只用移动一根手指。",
            Tags = ["开放把位", "大/小调对比"],
        },
        new ChordDef
        {
            Id = "em",
            Name = "Em",
            FullName = "E 小三和弦",
            RootPc = 4,
            Frets = [0, 2, 2, 0, 0, 0],
            Fingers = [0, 2, 3, 0, 0, 0],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "只用两根手指的开放小和弦，空弦共振非常丰满。",
            Tip = "把 Em 的 3 弦 2 品放开，就变成 E5；试试听两种色彩的差别。",
            Tags = ["开放把位", "两根手指"],
        },
        new ChordDef
        {
            Id = "dm",
            Name = "Dm",
            FullName = "D 小三和弦",
            RootPc = 2,
            Frets = [X, X, 0, 2, 3, 1],
            Fingers = [0, 0, 0, 2, 3, 1],
            Category = ChordCategory.Open,
            Level = 1,
            Description = "D 大三和弦的 1 弦 2 品降到 1 品，得到 D 小三和弦。",
            Tip = "食指按 1 弦 1 品时不要碰到 2 弦 3 品，否则 D 会消失。",
            Tags = ["开放把位", "四弦"],
        },
        new ChordDef
        {
            Id = "bm",
            Name = "Bm",
            FullName = "B 小三和弦（A 型横按）",
            RootPc = 11,
            Frets = [X, 2, 4, 4, 3, 2],
            Fingers = [0, 1, 3, 4, 2, 1],
            Barre = new ChordBarre(2, 5, 1),
            Category = ChordCategory.Barre,
            Level = 2,
            Description = "A 型小和弦横按：食指在 2 品压住 5–1 弦，其余手指补出 Am 的形状。",
            Tip = "先只按食指横按，确认 5 根弦都能响，再加另外三根手指。",
            Tags = ["CAGED · A 型", "横按"],
        },
        new ChordDef
        {
            Id = "cmaj7",
            Name = "Cmaj7",
            FullName = "C 大七和弦",
            RootPc = 0,
            Frets = [X, 3, 2, 0, 0, 0],
            Fingers = [0, 3, 2, 0, 0, 0],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "把 C 和弦的 2 弦 1 品放开，B 音带来一层柔和的“未完成感”。",
            Tip = "与 C 交替弹奏，专注听 2 弦上 C 与 B 的差别。",
            Tags = ["开放把位", "大七和弦"],
        },
        new ChordDef
        {
            Id = "fmaj7",
            Name = "Fmaj7",
            FullName = "F 大七和弦",
            RootPc = 5,
            Frets = [X, X, 3, 2, 1, 0],
            Fingers = [0, 0, 3, 2, 1, 0],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "不用横按的 F 大七：4 弦 3 品、3 弦 2 品、2 弦 1 品，加上 1 弦空弦。",
            Tip = "这是指弹里非常常用的“柔软的 F”，适合接在 C 或 Em 后面。",
            Tags = ["开放把位", "指弹常用"],
        },
        new ChordDef
        {
            Id = "g7",
            Name = "G7",
            FullName = "G 属七和弦",
            RootPc = 7,
            Frets = [3, 2, 0, 0, 0, 1],
            Fingers = [2, 1, 0, 0, 0, 3],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "在 G 和弦上把 1 弦 3 品换成 1 品，F 音带来回到 C 的拉力。",
            Tip = "听 G → G7 → C 的解决，感受导音 F → E 的走向。",
            Tags = ["属七", "解决到 C"],
        },
        new ChordDef
        {
            Id = "d7",
            Name = "D7",
            FullName = "D 属七和弦",
            RootPc = 2,
            Frets = [X, X, 0, 2, 1, 2],
            Fingers = [0, 0, 0, 2, 1, 3],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "D 和弦的 2 弦 3 品降到 1 品，C 音让它产生向前走的动力。",
            Tip = "在 G 大调里，D7 常常是回到 G 之前的最后一站。",
            Tags = ["开放把位", "属七"],
        },
        new ChordDef
        {
            Id = "a7",
            Name = "A7",
            FullName = "A 属七和弦",
            RootPc = 9,
            Frets = [X, 0, 2, 0, 2, 0],
            Fingers = [0, 0, 2, 0, 3, 0],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "只按两根手指的属七和弦，是 12 小节布鲁斯的 I 级与 V 级常客。",
            Tip = "把 3 弦空弦 G 与 2 弦 2 品 C♯ 同时听，这就是属七的张力。",
            Tags = ["布鲁斯", "开放把位"],
        },
        new ChordDef
        {
            Id = "am7",
            Name = "Am7",
            FullName = "A 小七和弦",
            RootPc = 9,
            Frets = [X, 0, 2, 0, 1, 0],
            Fingers = [0, 0, 2, 0, 1, 0],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "Am 的 3 弦 2 品放开成空弦 G，少了一点忧郁，多了一点松弛。",
            Tip = "Am7 → D7 → G 是民谣里很顺耳的一条进行，试着用分解和弦弹。",
            Tags = ["开放把位", "指弹常用"],
        },
        new ChordDef
        {
            Id = "em7",
            Name = "Em7",
            FullName = "E 小七和弦",
            RootPc = 4,
            Frets = [0, 2, 0, 0, 0, 0],
            Fingers = [0, 2, 0, 0, 0, 0],
            Category = ChordCategory.Seventh,
            Level = 1,
            Description = "只需一根手指的 Em7，空弦音像一面很宽的和声背景。",
            Tip = "搭配《微光》练习：先按住 Em7，再按 p–m–i–a 的顺序逐个拨响。",
            Tags = ["开放把位", "指弹常用"],
        },
        new ChordDef
        {
            Id = "dm7",
            Name = "Dm7",
            FullName = "D 小七和弦",
            RootPc = 2,
            Frets = [X, X, 0, 2, 1, 1],
            Fingers = [0, 0, 0, 2, 1, 1],
            Barre = new ChordBarre(1, 2, 1),
            Category = ChordCategory.Seventh,
            Level = 2,
            Description = "用食指小横按 1 弦与 2 弦的 1 品，加上 3 弦 2 品。",
            Tip = "食指只负责最上面两根弦，别把 4 弦空弦碰闷。",
            Tags = ["小横按", "指弹常用"],
        },
        new ChordDef
        {
            Id = "dsus4",
            Name = "Dsus4",
            FullName = "D 挂四和弦",
            RootPc = 2,
            Frets = [X, X, 0, 2, 3, 3],
            Fingers = [0, 0, 0, 1, 2, 3],
            Category = ChordCategory.Color,
            Level = 1,
            Description = "把 D 的 1 弦 2 品升到 3 品，F♯ 变成 G，制造悬而未决的期待。",
            Tip = "Dsus4 → D 的解决只需移动 1 弦一根手指，是指弹里最常用的“呼吸”。",
            Tags = ["挂留", "Dsus4 → D"],
        },
        new ChordDef
        {
            Id = "asus2",
            Name = "Asus2",
            FullName = "A 挂二和弦",
            RootPc = 9,
            Frets = [X, 0, 2, 2, 0, 0],
            Fingers = [0, 0, 1, 2, 0, 0],
            Category = ChordCategory.Color,
            Level = 1,
            Description = "用 B 音替代 A 和弦的三音 C♯，音响变得通透、开放。",
            Tip = "Asus2 与 Em7 只差低音，适合写一段有空间感的分解和弦。",
            Tags = ["挂留", "空弦色彩"],
        },
        new ChordDef
        {
            Id = "cadd9",
            Name = "Cadd9",
            FullName = "C 加九和弦",
            RootPc = 0,
            Frets = [X, 3, 2, 0, 3, 0],
            Fingers = [0, 3, 2, 0, 4, 0],
            Category = ChordCategory.Color,
            Level = 2,
            Description = "在 C 和弦上加入 2 弦 3 品的 D 音，像给画面加了一层空气感。",
            Tip = "用无名指或小指按 2 弦 3 品；从 C 换到 Cadd9 时其他手指保持不动。",
            Tags = ["指弹常用", "加九"],
        },
    ];

    /// <summary>Chord lookup by id (for example <c>cmaj7</c>); ids are case-sensitive.</summary>
    public static IReadOnlyDictionary<string, ChordDef> ById { get; } =
        All.ToDictionary(chord => chord.Id, StringComparer.Ordinal);

    /// <summary>Chinese display labels for the four chord categories.</summary>
    public static IReadOnlyDictionary<ChordCategory, string> CategoryLabels { get; } =
        new Dictionary<ChordCategory, string>
        {
            [ChordCategory.Open] = "开放和弦",
            [ChordCategory.Barre] = "横按进阶",
            [ChordCategory.Seventh] = "七和弦",
            [ChordCategory.Color] = "色彩和弦",
        };

    /// <summary>The five CAGED shapes for C major, ordered up the neck.</summary>
    public static IReadOnlyList<CagedShape> CagedCMajor { get; } =
    [
        new CagedShape(
            "caged-c",
            "C 型",
            "0–3 品",
            [X, 3, 2, 0, 1, 0],
            [0, 3, 2, 0, 1, 0],
            null),
        new CagedShape(
            "caged-a",
            "A 型",
            "3–5 品",
            [X, 3, 5, 5, 5, 3],
            [0, 1, 2, 3, 4, 1],
            new ChordBarre(3, 5, 1)),
        new CagedShape(
            "caged-g",
            "G 型",
            "5–8 品",
            [8, 7, 5, 5, 5, 8],
            [3, 2, 1, 1, 1, 4],
            new ChordBarre(5, 4, 2)),
        new CagedShape(
            "caged-e",
            "E 型",
            "8–10 品",
            [8, 10, 10, 9, 8, 8],
            [1, 3, 4, 2, 1, 1],
            new ChordBarre(8, 6, 1)),
        new CagedShape(
            "caged-d",
            "D 型",
            "10–13 品",
            [X, X, 10, 12, 13, 12],
            [0, 0, 1, 3, 4, 2],
            null),
    ];

    /// <summary>
    /// Absolute fret -> base fret for a four-fret chord diagram, mirroring the
    /// prototype rule: shapes with an open string or staying inside frets 1–4
    /// start at fret 1; otherwise the lowest fretted position becomes the base.
    /// </summary>
    public static int ChordBaseFret(int[] frets)
    {
        var positive = frets.Where(fret => fret > 0).ToArray();
        if (positive.Length == 0) return 1;
        if (frets.Contains(0) || positive.Max() <= 4) return 1;
        return positive.Min();
    }
}
