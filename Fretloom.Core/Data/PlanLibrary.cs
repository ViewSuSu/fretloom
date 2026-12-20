using Fretloom.Core;

namespace Fretloom.Core.Data;

/// <summary>
/// The four-stage practice path migrated from the Fretloom prototype
/// (<c>src/data/plan.ts</c>): 4 stages, 12 items, with the same milestone keys
/// that activities record when they are completed.
/// </summary>
public static class PlanLibrary
{
    /// <summary>All four stages in order: 定位 → 内化 → 表达 → 自由.</summary>
    public static IReadOnlyList<PlanStage> Stages { get; } =
    [
        new PlanStage(
            "locate",
            "01",
            "定位",
            "指板不再是盲区",
            "先把音名与位置连起来，让每一次落指都有依据。",
            "amber",
            [
                new PlanItem(
                    "locate-map",
                    "在指板地图上找到 5 个 C",
                    "切到“音名”模式，从 6 弦到 1 弦逐个点按，听一听每个 C 的音区。",
                    "指板地图 · 约 3 分钟",
                    "/atlas",
                    PlanItemKind.Explore),
                new PlanItem(
                    "locate-quiz",
                    "完成一轮寻音挑战",
                    "10 道题，不限时。答错也没关系，记住位置比分数重要。",
                    "寻音挑战 · 约 2 分钟",
                    "/atlas?mode=quiz",
                    PlanItemKind.Quiz,
                    "atlas:quiz"),
                new PlanItem(
                    "locate-dew",
                    "跟练《晨露》开放把位五声",
                    "用 C 大调五声音阶，把刚找到的音串成一条旋律。",
                    "练习曲 · 72 BPM · 约 3 分钟",
                    "/practice/dew-c-pentatonic",
                    PlanItemKind.Exercise,
                    "exercise:dew-c-pentatonic"),
            ]),
        new PlanStage(
            "internalize",
            "02",
            "内化",
            "把音阶弹成语言",
            "从“知道音在哪”走到“不用想就能弹出来”。",
            "sage",
            [
                new PlanItem(
                    "internalize-atlas",
                    "对比 C 大调与 A 小调的形状",
                    "在指板地图切换两个音阶，观察哪些音不同，再听一遍它们的色彩。",
                    "指板地图 · 约 3 分钟",
                    "/atlas?root=0&scale=major",
                    PlanItemKind.Explore),
                new PlanItem(
                    "internalize-morning",
                    "跟练《晨光》C 大调双八度",
                    "从 C3 到 C5 再回来。先慢速，再跟示范，最后跟节拍器。",
                    "练习曲 · 76 BPM · 约 4 分钟",
                    "/practice/morning-c-major",
                    PlanItemKind.Exercise,
                    "exercise:morning-c-major"),
                new PlanItem(
                    "internalize-pine",
                    "跟练《松风》G 大调三度模进",
                    "跳过相邻音，用三度模进训练换把时的手指记忆。",
                    "练习曲 · 86 BPM · 约 5 分钟",
                    "/practice/pine-g-major-thirds",
                    PlanItemKind.Exercise,
                    "exercise:pine-g-major-thirds"),
            ]),
        new PlanStage(
            "express",
            "03",
            "表达",
            "指弹的纹理与呼吸",
            "让低音、内声部与旋律各司其职，把练习变成音乐。",
            "clay",
            [
                new PlanItem(
                    "express-travis",
                    "跟练《指纹》Travis 交替低音",
                    "拇指像钟摆一样交替，食指与中指织出内声部。",
                    "练习曲 · 68 BPM · 约 6 分钟",
                    "/practice/fingerprint-travis",
                    PlanItemKind.Exercise,
                    "exercise:fingerprint-travis"),
                new PlanItem(
                    "express-em7",
                    "跟练《微光》Em7 分解和弦",
                    "在 Em7–Cmaj7–G–D 的流动里，练习 p–m–i–a 的右手顺序。",
                    "练习曲 · 70 BPM · 约 5 分钟",
                    "/practice/glow-em7-arpeggio",
                    PlanItemKind.Exercise,
                    "exercise:glow-em7-arpeggio"),
                new PlanItem(
                    "express-ear",
                    "完成一轮耳力训练",
                    "选一个模式完成 10 题。让耳朵先认出音程，再让手指去验证。",
                    "耳力训练 · 约 4 分钟",
                    "/ear",
                    PlanItemKind.Ear,
                    "ear:round"),
            ]),
        new PlanStage(
            "free",
            "04",
            "自由",
            "即兴与个人风格",
            "带着一张熟悉的地图，去弹没有写下来的句子。",
            "forest",
            [
                new PlanItem(
                    "free-blues",
                    "跟练《夜航》12 小节布鲁斯",
                    "跟着 A7–D7–E7 的 12 小节，用 A 小调布鲁斯音阶说一句话。",
                    "练习曲 · 78 BPM · 约 5 分钟",
                    "/practice/nightflight-a-blues",
                    PlanItemKind.Exercise,
                    "exercise:nightflight-a-blues"),
                new PlanItem(
                    "free-dadgad",
                    "在《山谷回声》里练习泛音与留白",
                    "先调成 DADGAD，让空弦与 12 品泛音自然延音。",
                    "练习曲 · 60 BPM · 约 5 分钟",
                    "/practice/valley-dadgad",
                    PlanItemKind.Exercise,
                    "exercise:valley-dadgad"),
                new PlanItem(
                    "free-improv",
                    "用 A 小调布鲁斯音阶即兴 2 分钟",
                    "打开指板地图，把 A 布鲁斯音阶当作调色盘，只弹你听见的句子。",
                    "自由练习 · 约 2 分钟",
                    "/atlas?root=9&scale=blues",
                    PlanItemKind.Practice),
            ]),
    ];

    /// <summary>All 12 plan items flattened in stage order.</summary>
    public static IReadOnlyList<PlanItem> Items { get; } =
        Stages.SelectMany(stage => stage.Items).ToArray();

    /// <summary>
    /// An item counts as done when its own id is checked in <paramref name="progress"/>,
    /// or when an activity has recorded its <see cref="PlanItem.Milestone"/> key.
    /// </summary>
    public static bool IsItemDone(PlanItem item, IReadOnlyDictionary<string, bool> progress)
    {
        if (progress.TryGetValue(item.Id, out var done) && done) return true;
        return item.Milestone is not null
            && progress.TryGetValue(item.Milestone, out var milestoneDone)
            && milestoneDone;
    }
}
