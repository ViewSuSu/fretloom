using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Core.Tests;

public class PlanLibraryTests
{
    private static readonly string[] ExpectedItemIds =
    [
        "locate-map", "locate-quiz", "locate-dew",
        "internalize-atlas", "internalize-morning", "internalize-pine",
        "express-travis", "express-em7", "express-ear",
        "free-blues", "free-dadgad", "free-improv",
    ];

    /// <summary>Id, index, title, subtitle, description, tone and the ordered item ids of each stage.</summary>
    public static TheoryData<string, string, string, string, string, string, string[]> ExpectedStages => new()
    {
        { "locate", "01", "定位", "指板不再是盲区", "先把音名与位置连起来，让每一次落指都有依据。", "amber", ["locate-map", "locate-quiz", "locate-dew"] },
        { "internalize", "02", "内化", "把音阶弹成语言", "从“知道音在哪”走到“不用想就能弹出来”。", "sage", ["internalize-atlas", "internalize-morning", "internalize-pine"] },
        { "express", "03", "表达", "指弹的纹理与呼吸", "让低音、内声部与旋律各司其职，把练习变成音乐。", "clay", ["express-travis", "express-em7", "express-ear"] },
        { "free", "04", "自由", "即兴与个人风格", "带着一张熟悉的地图，去弹没有写下来的句子。", "forest", ["free-blues", "free-dadgad", "free-improv"] },
    };

    /// <summary>Id, title, description, meta, route, kind and milestone (empty string = no milestone).</summary>
    public static TheoryData<string, string, string, string, string, PlanItemKind, string> ExpectedItems => new()
    {
        { "locate-map", "在指板地图上找到 5 个 C", "切到“音名”模式，从 6 弦到 1 弦逐个点按，听一听每个 C 的音区。", "指板地图 · 约 3 分钟", "/atlas", PlanItemKind.Explore, "" },
        { "locate-quiz", "完成一轮寻音挑战", "10 道题，不限时。答错也没关系，记住位置比分数重要。", "寻音挑战 · 约 2 分钟", "/atlas?mode=quiz", PlanItemKind.Quiz, "atlas:quiz" },
        { "locate-dew", "跟练《晨露》开放把位五声", "用 C 大调五声音阶，把刚找到的音串成一条旋律。", "练习曲 · 72 BPM · 约 3 分钟", "/practice/dew-c-pentatonic", PlanItemKind.Exercise, "exercise:dew-c-pentatonic" },
        { "internalize-atlas", "对比 C 大调与 A 小调的形状", "在指板地图切换两个音阶，观察哪些音不同，再听一遍它们的色彩。", "指板地图 · 约 3 分钟", "/atlas?root=0&scale=major", PlanItemKind.Explore, "" },
        { "internalize-morning", "跟练《晨光》C 大调双八度", "从 C3 到 C5 再回来。先慢速，再跟示范，最后跟节拍器。", "练习曲 · 76 BPM · 约 4 分钟", "/practice/morning-c-major", PlanItemKind.Exercise, "exercise:morning-c-major" },
        { "internalize-pine", "跟练《松风》G 大调三度模进", "跳过相邻音，用三度模进训练换把时的手指记忆。", "练习曲 · 86 BPM · 约 5 分钟", "/practice/pine-g-major-thirds", PlanItemKind.Exercise, "exercise:pine-g-major-thirds" },
        { "express-travis", "跟练《指纹》Travis 交替低音", "拇指像钟摆一样交替，食指与中指织出内声部。", "练习曲 · 68 BPM · 约 6 分钟", "/practice/fingerprint-travis", PlanItemKind.Exercise, "exercise:fingerprint-travis" },
        { "express-em7", "跟练《微光》Em7 分解和弦", "在 Em7–Cmaj7–G–D 的流动里，练习 p–m–i–a 的右手顺序。", "练习曲 · 70 BPM · 约 5 分钟", "/practice/glow-em7-arpeggio", PlanItemKind.Exercise, "exercise:glow-em7-arpeggio" },
        { "express-ear", "完成一轮耳力训练", "选一个模式完成 10 题。让耳朵先认出音程，再让手指去验证。", "耳力训练 · 约 4 分钟", "/ear", PlanItemKind.Ear, "ear:round" },
        { "free-blues", "跟练《夜航》12 小节布鲁斯", "跟着 A7–D7–E7 的 12 小节，用 A 小调布鲁斯音阶说一句话。", "练习曲 · 78 BPM · 约 5 分钟", "/practice/nightflight-a-blues", PlanItemKind.Exercise, "exercise:nightflight-a-blues" },
        { "free-dadgad", "在《山谷回声》里练习泛音与留白", "先调成 DADGAD，让空弦与 12 品泛音自然延音。", "练习曲 · 60 BPM · 约 5 分钟", "/practice/valley-dadgad", PlanItemKind.Exercise, "exercise:valley-dadgad" },
        { "free-improv", "用 A 小调布鲁斯音阶即兴 2 分钟", "打开指板地图，把 A 布鲁斯音阶当作调色盘，只弹你听见的句子。", "自由练习 · 约 2 分钟", "/atlas?root=9&scale=blues", PlanItemKind.Practice, "" },
    };

    private static PlanItem GetItem(string id) => PlanLibrary.Items.Single(item => item.Id == id);

    [Fact]
    public void Stages_HasFourStages_InPrototypeOrder()
    {
        Assert.Equal(4, PlanLibrary.Stages.Count);
        Assert.Equal(["locate", "internalize", "express", "free"], PlanLibrary.Stages.Select(stage => stage.Id).ToArray());
        Assert.Equal(["01", "02", "03", "04"], PlanLibrary.Stages.Select(stage => stage.Index).ToArray());
        Assert.Equal(["定位", "内化", "表达", "自由"], PlanLibrary.Stages.Select(stage => stage.Title).ToArray());
        Assert.Equal(["amber", "sage", "clay", "forest"], PlanLibrary.Stages.Select(stage => stage.Tone).ToArray());
        Assert.Equal([3, 3, 3, 3], PlanLibrary.Stages.Select(stage => stage.Items.Count).ToArray());
    }

    [Theory]
    [MemberData(nameof(ExpectedStages))]
    public void Stages_MatchExpectedCopyAndItemIds(
        string id,
        string index,
        string title,
        string subtitle,
        string description,
        string tone,
        string[] itemIds)
    {
        var stage = PlanLibrary.Stages.Single(candidate => candidate.Id == id);
        Assert.Equal(index, stage.Index);
        Assert.Equal(title, stage.Title);
        Assert.Equal(subtitle, stage.Subtitle);
        Assert.Equal(description, stage.Description);
        Assert.Equal(tone, stage.Tone);
        Assert.Equal(itemIds, stage.Items.Select(item => item.Id).ToArray());
    }

    [Fact]
    public void Items_FlattensAllStageItems_InOrder()
    {
        Assert.Equal(12, PlanLibrary.Items.Count);
        Assert.Equal(ExpectedItemIds, PlanLibrary.Items.Select(item => item.Id).ToArray());

        var flattened = PlanLibrary.Stages.SelectMany(stage => stage.Items).ToArray();
        Assert.Equal(12, flattened.Length);
        for (var position = 0; position < flattened.Length; position += 1)
        {
            Assert.Same(flattened[position], PlanLibrary.Items[position]);
        }
    }

    [Theory]
    [MemberData(nameof(ExpectedItems))]
    public void EveryItem_HasExpectedCopyRouteKindAndMilestone(
        string id,
        string title,
        string description,
        string meta,
        string route,
        PlanItemKind kind,
        string milestone)
    {
        var item = GetItem(id);
        Assert.Equal(title, item.Title);
        Assert.Equal(description, item.Description);
        Assert.Equal(meta, item.Meta);
        Assert.Equal(route, item.Route);
        Assert.Equal(kind, item.Kind);
        Assert.Equal(string.IsNullOrEmpty(milestone) ? null : milestone, item.Milestone);
    }

    [Fact]
    public void EveryItem_HasValidFields_AndUniqueIdsAndMilestones()
    {
        Assert.Equal(12, PlanLibrary.Items.Select(item => item.Id).Distinct().Count());

        foreach (var item in PlanLibrary.Items)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.False(string.IsNullOrWhiteSpace(item.Description));
            Assert.False(string.IsNullOrWhiteSpace(item.Meta));
            Assert.StartsWith("/", item.Route);
            Assert.True(Enum.IsDefined(item.Kind), $"{item.Id}: unknown kind {item.Kind}");
            if (item.Milestone is not null)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Milestone));
                Assert.True(
                    item.Milestone.StartsWith("atlas:", StringComparison.Ordinal)
                        || item.Milestone.StartsWith("exercise:", StringComparison.Ordinal)
                        || item.Milestone.StartsWith("ear:", StringComparison.Ordinal),
                    $"{item.Id}: unexpected milestone key {item.Milestone}");
            }
        }

        var milestones = PlanLibrary.Items
            .Where(item => item.Milestone is not null)
            .Select(item => item.Milestone!)
            .ToArray();
        Assert.Equal(9, milestones.Length);
        Assert.Equal(milestones.Length, milestones.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void KindDistribution_MatchesPrototype()
    {
        Assert.Equal(2, PlanLibrary.Items.Count(item => item.Kind == PlanItemKind.Explore));
        Assert.Equal(1, PlanLibrary.Items.Count(item => item.Kind == PlanItemKind.Quiz));
        Assert.Equal(7, PlanLibrary.Items.Count(item => item.Kind == PlanItemKind.Exercise));
        Assert.Equal(1, PlanLibrary.Items.Count(item => item.Kind == PlanItemKind.Ear));
        Assert.Equal(1, PlanLibrary.Items.Count(item => item.Kind == PlanItemKind.Practice));
        Assert.Equal(12, PlanLibrary.Items.Count);
    }

    [Fact]
    public void Milestones_MatchTheActivityKeysRecordedByTheApp()
    {
        var milestones = PlanLibrary.Items
            .Where(item => item.Milestone is not null)
            .ToDictionary(item => item.Id, item => item.Milestone!);

        Assert.Equal(9, milestones.Count);
        Assert.Equal("atlas:quiz", milestones["locate-quiz"]);
        Assert.Equal("exercise:dew-c-pentatonic", milestones["locate-dew"]);
        Assert.Equal("exercise:morning-c-major", milestones["internalize-morning"]);
        Assert.Equal("exercise:pine-g-major-thirds", milestones["internalize-pine"]);
        Assert.Equal("exercise:fingerprint-travis", milestones["express-travis"]);
        Assert.Equal("exercise:glow-em7-arpeggio", milestones["express-em7"]);
        Assert.Equal("ear:round", milestones["express-ear"]);
        Assert.Equal("exercise:nightflight-a-blues", milestones["free-blues"]);
        Assert.Equal("exercise:valley-dadgad", milestones["free-dadgad"]);

        Assert.Equal(["locate-map", "internalize-atlas", "free-improv"], PlanLibrary.Items.Where(item => item.Milestone is null).Select(item => item.Id).ToArray());
    }

    [Fact]
    public void IsItemDone_WithEmptyProgress_IsFalseForEveryItem()
    {
        var progress = new Dictionary<string, bool>();
        Assert.All(PlanLibrary.Items, item => Assert.False(PlanLibrary.IsItemDone(item, progress), $"{item.Id} should start incomplete"));
    }

    [Fact]
    public void IsItemDone_WithOwnIdChecked_IsTrueForThatItemOnly()
    {
        foreach (var item in PlanLibrary.Items)
        {
            var progress = new Dictionary<string, bool> { [item.Id] = true };
            Assert.True(PlanLibrary.IsItemDone(item, progress), $"{item.Id} should be done via its own id");
            Assert.All(
                PlanLibrary.Items.Where(other => other.Id != item.Id),
                other => Assert.False(PlanLibrary.IsItemDone(other, progress), $"{other.Id} should not be done by {item.Id}"));
        }
    }

    [Fact]
    public void IsItemDone_WithMilestoneChecked_AutoCompletesOnlyTheMatchingItem()
    {
        var milestoneItems = PlanLibrary.Items.Where(item => item.Milestone is not null).ToArray();
        Assert.Equal(9, milestoneItems.Length);

        foreach (var item in milestoneItems)
        {
            var progress = new Dictionary<string, bool> { [item.Milestone!] = true };
            Assert.True(PlanLibrary.IsItemDone(item, progress), $"{item.Id} should auto-complete from {item.Milestone}");
            Assert.All(
                PlanLibrary.Items.Where(other => other.Id != item.Id),
                other => Assert.False(PlanLibrary.IsItemDone(other, progress), $"{other.Id} should not be done by {item.Milestone}"));
        }
    }

    [Fact]
    public void IsItemDone_RequiresTheStoredValueToBeTrue()
    {
        foreach (var item in PlanLibrary.Items)
        {
            Assert.False(PlanLibrary.IsItemDone(item, new Dictionary<string, bool> { [item.Id] = false }));
            if (item.Milestone is null) continue;

            Assert.False(PlanLibrary.IsItemDone(item, new Dictionary<string, bool> { [item.Milestone] = false }));
            Assert.False(PlanLibrary.IsItemDone(item, new Dictionary<string, bool> { [item.Id] = false, [item.Milestone] = false }));
            Assert.True(PlanLibrary.IsItemDone(item, new Dictionary<string, bool> { [item.Id] = false, [item.Milestone] = true }));
            Assert.True(PlanLibrary.IsItemDone(item, new Dictionary<string, bool> { [item.Id] = true, [item.Milestone] = false }));
        }
    }

    [Fact]
    public void IsItemDone_IgnoresUnrelatedKeys_AndIsCaseSensitive()
    {
        var progress = new Dictionary<string, bool>
        {
            ["atlas:quiz"] = false,
            ["exercise:glow-em7-arpeggio"] = true,
            ["ear:round"] = false,
            ["LOCATE-MAP"] = true,
            ["EXERCISE:MORNING-C-MAJOR"] = true,
            ["some:other"] = true,
        };

        Assert.False(PlanLibrary.IsItemDone(GetItem("locate-map"), progress));
        Assert.False(PlanLibrary.IsItemDone(GetItem("locate-quiz"), progress));
        Assert.False(PlanLibrary.IsItemDone(GetItem("express-ear"), progress));
        Assert.False(PlanLibrary.IsItemDone(GetItem("internalize-morning"), progress));
        Assert.True(PlanLibrary.IsItemDone(GetItem("express-em7"), progress));
    }

    [Fact]
    public void IsItemDone_ForItemsWithoutMilestone_OnlyChecksOwnId()
    {
        var withoutMilestone = PlanLibrary.Items.Where(item => item.Milestone is null).ToArray();
        Assert.Equal(["locate-map", "internalize-atlas", "free-improv"], withoutMilestone.Select(item => item.Id).ToArray());

        var progress = new Dictionary<string, bool>
        {
            ["atlas:quiz"] = true,
            ["ear:round"] = true,
            ["exercise:dew-c-pentatonic"] = true,
            ["free-improv"] = false,
        };
        Assert.All(withoutMilestone, item => Assert.False(PlanLibrary.IsItemDone(item, progress)));

        progress["locate-map"] = true;
        progress["free-improv"] = true;
        Assert.True(PlanLibrary.IsItemDone(GetItem("locate-map"), progress));
        Assert.True(PlanLibrary.IsItemDone(GetItem("free-improv"), progress));
        Assert.False(PlanLibrary.IsItemDone(GetItem("internalize-atlas"), progress));
    }

    [Fact]
    public void AutoMilestones_CompleteOnlyTheirOwnItems()
    {
        var progress = new Dictionary<string, bool>
        {
            ["atlas:quiz"] = true,
            ["exercise:glow-em7-arpeggio"] = true,
            ["ear:round"] = true,
            ["free-improv"] = true,
        };

        Assert.Equal(
            ["locate-quiz", "express-em7", "express-ear", "free-improv"],
            PlanLibrary.Items.Where(item => PlanLibrary.IsItemDone(item, progress)).Select(item => item.Id).ToArray());
    }

    [Fact]
    public void IsItemDone_WorksWithReadOnlyProgressDictionaries()
    {
        IReadOnlyDictionary<string, bool> progress = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            ["exercise:fingerprint-travis"] = true,
            ["internalize-pine"] = true,
        };

        Assert.True(PlanLibrary.IsItemDone(GetItem("express-travis"), progress));
        Assert.True(PlanLibrary.IsItemDone(GetItem("internalize-pine"), progress));
        Assert.False(PlanLibrary.IsItemDone(GetItem("locate-map"), progress));
        Assert.False(PlanLibrary.IsItemDone(GetItem("free-blues"), progress));
    }
}
