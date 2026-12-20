using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Core.State;

namespace Fretloom.Core.Tests;

public sealed class AppStoreTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public AppStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "fretloom-store-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "state.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private AppStore NewStore() => new(_path);

    [Fact]
    public void Fresh_store_starts_with_defaults_and_creates_a_file_on_first_commit()
    {
        var store = NewStore();
        Assert.Equal("琴友", store.State.Profile.Name);
        Assert.Equal(20, store.State.Profile.DailyGoalMin);
        Assert.Equal(0.8, store.State.Settings.Volume, 6);
        Assert.Empty(store.State.Sessions);
        Assert.Equal(0, store.State.AtlasProgress.Rounds);
        Assert.Equal(0, store.State.EarProgress.Rounds);
        Assert.False(File.Exists(_path));

        store.UpdateProfile(name: "小窗");
        Assert.True(File.Exists(_path));
        Assert.Equal("小窗", NewStore().State.Profile.Name);
    }

    [Fact]
    public void RecordExercise_updates_progress_plan_and_sessions()
    {
        var store = NewStore();
        var changed = 0;
        store.Changed += () => changed += 1;

        var first = store.RecordExercise("dew-c-pentatonic", 180, 72, "follow");
        Assert.NotNull(first);
        Assert.Equal(SessionType.Exercise, first!.Type);
        Assert.Equal("dew-c-pentatonic", first.RefId);
        Assert.Equal(180, first.Seconds);
        Assert.Equal("72 BPM · 跟弹", first.Detail);
        Assert.Equal(1, store.State.ExerciseProgress["dew-c-pentatonic"].Completions);
        Assert.Equal(72, store.State.ExerciseProgress["dew-c-pentatonic"].BestBpm);
        Assert.True(store.State.PlanProgress["exercise:dew-c-pentatonic"]);
        Assert.Equal("dew-c-pentatonic", store.State.LastExerciseId);
        Assert.Single(store.State.Sessions);
        Assert.Equal(1, changed);

        // Faster run raises BestBpm but never lowers it.
        store.RecordExercise("dew-c-pentatonic", 120, 96, "follow");
        store.RecordExercise("dew-c-pentatonic", 120, 60, "follow");
        var progress = store.State.ExerciseProgress["dew-c-pentatonic"];
        Assert.Equal(3, progress.Completions);
        Assert.Equal(96, progress.BestBpm);
        Assert.Equal(3, store.State.Sessions.Count);
        Assert.Equal("dew-c-pentatonic", store.State.Sessions[0].RefId);
    }

    [Fact]
    public void RecordExercise_rejects_unknown_ids_and_does_not_emit()
    {
        var store = NewStore();
        var changed = 0;
        store.Changed += () => changed += 1;
        Assert.Null(store.RecordExercise("does-not-exist", 100, 70, "follow"));
        Assert.Empty(store.State.Sessions);
        Assert.Equal(0, changed);
    }

    [Fact]
    public void Recording_a_milestone_exercise_marks_the_matching_plan_item_done()
    {
        var store = NewStore();
        store.RecordExercise("morning-c-major", 200, 76, "follow");
        Assert.True(store.State.PlanProgress["exercise:morning-c-major"]);
        var item = PlanLibrary.Items.Single(entry => entry.Id == "internalize-morning");
        Assert.True(PlanLibrary.IsItemDone(item, store.State.PlanProgress));
    }

    [Fact]
    public void RecordAtlasRound_accumulates_stats_and_clamps_scores()
    {
        var store = NewStore();
        var notes = new Dictionary<string, NoteStat>
        {
            ["0"] = new() { Correct = 2, Wrong = 1 },
            ["4"] = new() { Correct = 1, Wrong = 0 },
        };
        var session = store.RecordAtlasRound(8, 10, 125, 5, "note", notes);
        Assert.Equal(SessionType.Atlas, session.Type);
        Assert.Equal(8, session.Score);
        Assert.Equal(0.8, session.Accuracy!.Value, 6);
        Assert.Equal("音名寻位 · 8/10", session.Detail);
        Assert.Equal(1, store.State.AtlasProgress.Rounds);
        Assert.Equal(10, store.State.AtlasProgress.TotalQuestions);
        Assert.Equal(8, store.State.AtlasProgress.TotalCorrect);
        Assert.Equal(8, store.State.AtlasProgress.BestScore);
        Assert.Equal(5, store.State.AtlasProgress.BestStreak);
        Assert.Equal(2, store.State.AtlasProgress.Notes["0"].Correct);
        Assert.Equal(1, store.State.AtlasProgress.Notes["0"].Wrong);
        Assert.True(store.State.PlanProgress["atlas:quiz"]);

        // Second, worse round keeps the best score and merges note stats.
        store.RecordAtlasRound(3, 10, 60, 2, "note", notes);
        Assert.Equal(2, store.State.AtlasProgress.Rounds);
        Assert.Equal(20, store.State.AtlasProgress.TotalQuestions);
        Assert.Equal(11, store.State.AtlasProgress.TotalCorrect);
        Assert.Equal(8, store.State.AtlasProgress.BestScore);
        Assert.Equal(5, store.State.AtlasProgress.BestStreak);
        Assert.Equal(4, store.State.AtlasProgress.Notes["0"].Correct);
        Assert.Equal(2, store.State.AtlasProgress.Notes["0"].Wrong);
    }

    [Fact]
    public void RecordAtlasRound_clamps_invalid_counts_and_handles_zero_questions()
    {
        var store = NewStore();
        store.RecordAtlasRound(15, 10, 30, 3, "degree");
        Assert.Equal(10, store.State.AtlasProgress.TotalCorrect);
        Assert.Equal(10, store.State.AtlasProgress.BestScore);
        Assert.Equal("级数寻位 · 10/10", store.State.Sessions[0].Detail);

        var empty = new AppStore(Path.Combine(_dir, "empty.json"));
        empty.RecordAtlasRound(0, 0, 10, 0, "note");
        Assert.Equal(0, empty.State.AtlasProgress.TotalQuestions);
        Assert.False(empty.State.PlanProgress.ContainsKey("atlas:quiz"));
        Assert.Equal(0, empty.State.Sessions[0].Accuracy);
        Assert.True(empty.State.Sessions[0].Seconds >= 8);
    }

    [Fact]
    public void RecordEarRound_updates_global_and_per_mode_stats()
    {
        var store = NewStore();
        var session = store.RecordEarRound("interval", 7, 10, 200, 0.1);
        Assert.Equal(SessionType.Ear, session.Type);
        Assert.Equal("ear-interval", session.RefId);
        Assert.Equal(0.7, session.Accuracy!.Value, 6);
        Assert.Equal("7/10 正确", session.Detail);
        Assert.Equal("耳力训练 · 音程听辨", session.Title);
        Assert.Equal(1, store.State.EarProgress.Rounds);
        Assert.Equal(10, store.State.EarProgress.TotalQuestions);
        Assert.Equal(7, store.State.EarProgress.TotalCorrect);
        Assert.Equal(0.7, store.State.EarProgress.BestAccuracy, 6);
        Assert.Equal(1, store.State.EarProgress.ByMode["interval"].Rounds);
        Assert.Equal(7, store.State.EarProgress.ByMode["interval"].Correct);
        Assert.True(store.State.PlanProgress["ear:round"]);

        store.RecordEarRound("note", 10, 10, 90, 0);
        Assert.Equal(2, store.State.EarProgress.Rounds);
        Assert.Equal(17, store.State.EarProgress.TotalCorrect);
        Assert.Equal(1.0, store.State.EarProgress.BestAccuracy, 6);
        Assert.Equal(1, store.State.EarProgress.ByMode["note"].Rounds);
        Assert.Equal(2, store.State.EarProgress.ByMode.Count);
        Assert.Equal("耳力训练 · 听音辨名", store.State.Sessions[0].Title);
    }

    [Fact]
    public void RecordRhythm_requires_at_least_five_seconds()
    {
        var store = NewStore();
        Assert.Null(store.RecordRhythm(4.9, 80));
        Assert.Empty(store.State.Sessions);
        Assert.Equal(0, store.State.RhythmProgress.Sessions);

        var session = store.RecordRhythm(600, 80);
        Assert.NotNull(session);
        Assert.Equal(SessionType.Rhythm, session!.Type);
        Assert.Equal(600, session.Seconds);
        Assert.Equal("节拍器练习 · 80 BPM", session.Detail);
        Assert.Equal(1, store.State.RhythmProgress.Sessions);
        Assert.Equal(80, store.State.RhythmProgress.BestBpm);

        store.RecordRhythm(30, 120);
        Assert.Equal(2, store.State.RhythmProgress.Sessions);
        Assert.Equal(120, store.State.RhythmProgress.BestBpm);
        store.RecordRhythm(30, 60);
        Assert.Equal(120, store.State.RhythmProgress.BestBpm);
    }

    [Fact]
    public void TogglePlanItem_checks_and_unchecks_and_clears_milestones()
    {
        var store = NewStore();
        store.TogglePlanItem("locate-map");
        Assert.True(store.State.PlanProgress["locate-map"]);
        store.TogglePlanItem("locate-map");
        Assert.False(store.State.PlanProgress.ContainsKey("locate-map"));

        // Manual tick of a milestone item.
        store.TogglePlanItem("locate-quiz");
        Assert.True(store.State.PlanProgress["locate-quiz"]);
        store.TogglePlanItem("locate-quiz");
        Assert.False(store.State.PlanProgress.ContainsKey("locate-quiz"));

        // Unchecking a milestone-backed item also clears the automatic milestone.
        store.RecordAtlasRound(6, 10, 60, 3, "note");
        Assert.True(store.State.PlanProgress["atlas:quiz"]);
        store.TogglePlanItem("locate-quiz");
        Assert.False(store.State.PlanProgress.ContainsKey("locate-quiz"));
        Assert.False(store.State.PlanProgress.ContainsKey("atlas:quiz"));
        Assert.False(PlanLibrary.IsItemDone(PlanLibrary.Items.Single(i => i.Id == "locate-quiz"), store.State.PlanProgress));

        // Unknown ids are ignored without emitting.
        var changed = 0;
        store.Changed += () => changed += 1;
        store.TogglePlanItem("no-such-item");
        Assert.Equal(0, changed);
    }

    [Fact]
    public void Profile_and_settings_updates_are_sanitized()
    {
        var store = NewStore();
        store.UpdateProfile(name: "  小窗  ", dailyGoalMin: 45);
        Assert.Equal("小窗", store.State.Profile.Name);
        Assert.Equal(45, store.State.Profile.DailyGoalMin);

        store.UpdateProfile(name: "   ");
        Assert.Equal("小窗", store.State.Profile.Name);
        store.UpdateProfile(name: new string('长', 50));
        Assert.Equal(20, store.State.Profile.Name.Length);
        store.UpdateProfile(dailyGoalMin: 999);
        Assert.Equal(120, store.State.Profile.DailyGoalMin);
        store.UpdateProfile(dailyGoalMin: 1);
        Assert.Equal(5, store.State.Profile.DailyGoalMin);

        store.UpdateSettings(volume: 2.5, defaultRootPc: 14, defaultScaleId: ScaleId.Dorian, defaultTuning: TuningId.Dadgad);
        Assert.Equal(1.0, store.State.Settings.Volume, 6);
        Assert.Equal(2, store.State.Settings.DefaultRootPc);
        Assert.Equal(ScaleId.Dorian, store.State.Settings.DefaultScaleId);
        Assert.Equal(TuningId.Dadgad, store.State.Settings.DefaultTuning);
        store.UpdateSettings(volume: -1, defaultRootPc: -1);
        Assert.Equal(0, store.State.Settings.Volume, 6);
        Assert.Equal(11, store.State.Settings.DefaultRootPc);
        // Omitted arguments stay unchanged.
        Assert.Equal(ScaleId.Dorian, store.State.Settings.DefaultScaleId);
    }

    [Fact]
    public void State_persists_across_instances()
    {
        var store = NewStore();
        store.UpdateProfile(name: "阿弦", dailyGoalMin: 30);
        store.UpdateSettings(volume: 0.35);
        store.RecordExercise("morning-c-major", 240, 76, "follow");
        store.RecordEarRound("note", 9, 10, 100, 0.9);
        store.TogglePlanItem("locate-map");

        var reopened = NewStore();
        Assert.Equal("阿弦", reopened.State.Profile.Name);
        Assert.Equal(30, reopened.State.Profile.DailyGoalMin);
        Assert.Equal(0.35, reopened.State.Settings.Volume, 6);
        Assert.Single(reopened.State.Sessions, s => s.Type == SessionType.Exercise);
        Assert.Equal(1, reopened.State.EarProgress.Rounds);
        Assert.Equal(1, reopened.State.ExerciseProgress["morning-c-major"].Completions);
        Assert.True(reopened.State.PlanProgress["locate-map"]);
        Assert.True(reopened.State.PlanProgress["exercise:morning-c-major"]);
    }

    [Fact]
    public void Corrupt_state_file_falls_back_to_defaults_instead_of_crashing()
    {
        File.WriteAllText(_path, "{ this is not json");
        var store = NewStore();
        Assert.Equal("琴友", store.State.Profile.Name);
        Assert.Empty(store.State.Sessions);

        // A JSON document of the wrong shape also falls back safely.
        File.WriteAllText(_path, "[1,2,3]");
        var second = NewStore();
        Assert.Equal(20, second.State.Profile.DailyGoalMin);
    }

    [Fact]
    public void Export_import_round_trip_restores_everything_and_rejects_bad_input()
    {
        var source = NewStore();
        source.UpdateProfile(name: "备份用户", dailyGoalMin: 45);
        source.UpdateSettings(volume: 0.4, defaultRootPc: 7, defaultScaleId: ScaleId.Minor, defaultTuning: TuningId.DropD);
        source.RecordExercise("fingerprint-travis", 320, 68, "follow");
        source.RecordAtlasRound(7, 10, 90, 4, "note");
        source.RecordEarRound("degree", 6, 10, 80, 0.6);
        source.RecordRhythm(120, 88);
        source.TogglePlanItem("locate-map");
        var exported = source.ExportState();

        var target = new AppStore(Path.Combine(_dir, "target.json"));
        var (ok, error) = target.ImportState(exported);
        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal("备份用户", target.State.Profile.Name);
        Assert.Equal(45, target.State.Profile.DailyGoalMin);
        Assert.Equal(0.4, target.State.Settings.Volume, 6);
        Assert.Equal(7, target.State.Settings.DefaultRootPc);
        Assert.Equal(ScaleId.Minor, target.State.Settings.DefaultScaleId);
        Assert.Equal(TuningId.DropD, target.State.Settings.DefaultTuning);
        Assert.Equal(4, target.State.Sessions.Count);
        Assert.Equal(7, target.State.AtlasProgress.BestScore);
        Assert.Equal(1, target.State.EarProgress.Rounds);
        Assert.Equal(1, target.State.RhythmProgress.Sessions);
        Assert.True(target.State.PlanProgress["locate-map"]);
        Assert.True(target.State.PlanProgress["exercise:fingerprint-travis"]);
        Assert.Equal("fingerprint-travis", target.State.LastExerciseId);

        // A failed import leaves existing data untouched.
        var (badOk, badError) = target.ImportState("{\"hello\":1}");
        Assert.False(badOk);
        Assert.NotNull(badError);
        Assert.Equal("备份用户", target.State.Profile.Name);
        Assert.Equal(4, target.State.Sessions.Count);

        var (garbageOk, garbageError) = target.ImportState("not json at all");
        Assert.False(garbageOk);
        Assert.NotNull(garbageError);
        Assert.Equal("备份用户", target.State.Profile.Name);
    }

    [Fact]
    public void Import_normalizes_out_of_range_values()
    {
        var store = NewStore();
        var json = """
        {
          "profile": { "name": "   ", "dailyGoalMin": 999 },
          "settings": { "volume": 9, "defaultRootPc": 30 },
          "sessions": []
        }
        """;
        var (ok, _) = store.ImportState(json);
        Assert.True(ok);
        Assert.Equal("琴友", store.State.Profile.Name);
        Assert.Equal(120, store.State.Profile.DailyGoalMin);
        Assert.Equal(1.0, store.State.Settings.Volume, 6);
        Assert.Equal(6, store.State.Settings.DefaultRootPc);
    }

    [Fact]
    public void ResetState_clears_progress_and_writes_defaults()
    {
        var store = NewStore();
        store.UpdateProfile(name: "临时", dailyGoalMin: 45);
        store.RecordExercise("morning-c-major", 200, 80, "follow");
        store.RecordAtlasRound(5, 10, 60, 2, "note");
        store.TogglePlanItem("locate-map");
        store.UpdateSettings(volume: 0.2);

        var changed = 0;
        store.Changed += () => changed += 1;
        store.ResetState();
        Assert.Equal(1, changed);
        Assert.Equal("琴友", store.State.Profile.Name);
        Assert.Equal(20, store.State.Profile.DailyGoalMin);
        Assert.Equal(0.8, store.State.Settings.Volume, 6);
        Assert.Empty(store.State.Sessions);
        Assert.Empty(store.State.ExerciseProgress);
        Assert.Empty(store.State.PlanProgress);
        Assert.Equal(0, store.State.AtlasProgress.Rounds);
        Assert.Equal(0, store.State.EarProgress.Rounds);
        Assert.Equal(0, store.State.RhythmProgress.Sessions);
        Assert.Null(store.State.LastExerciseId);
        // Persisted too.
        Assert.Equal("琴友", NewStore().State.Profile.Name);
    }

    [Fact]
    public void RecordCagedRound_accumulates_progress_and_session()
    {
        var store = NewStore();
        var session = store.RecordCagedRound(4, 5, 42, 3, "shape");
        Assert.Equal(SessionType.Caged, session.Type);
        Assert.Equal("caged-shape", session.RefId);
        Assert.Equal("CAGED 记忆 · 认形状", session.Title);
        Assert.Equal("4/5 正确", session.Detail);
        Assert.Equal(0.8, session.Accuracy!.Value, 6);
        Assert.Equal(1, store.State.CagedProgress.Rounds);
        Assert.Equal(5, store.State.CagedProgress.TotalQuestions);
        Assert.Equal(4, store.State.CagedProgress.TotalCorrect);
        Assert.Equal(4, store.State.CagedProgress.BestScore);
        Assert.Equal(3, store.State.CagedProgress.BestStreak);

        store.RecordCagedRound(5, 5, 30, 5, "position");
        Assert.Equal(2, store.State.CagedProgress.Rounds);
        Assert.Equal(10, store.State.CagedProgress.TotalQuestions);
        Assert.Equal(9, store.State.CagedProgress.TotalCorrect);
        Assert.Equal(5, store.State.CagedProgress.BestScore);
        Assert.Equal(5, store.State.CagedProgress.BestStreak);
        Assert.Equal("CAGED 记忆 · 记位置", store.State.Sessions[0].Title);
        Assert.Equal("caged-position", store.State.Sessions[0].RefId);
        // Clamping and best-score retention.
        store.RecordCagedRound(99, 5, 30, 1, "shape");
        Assert.Equal(14, store.State.CagedProgress.TotalCorrect);
        Assert.Equal(5, store.State.CagedProgress.BestScore);
        Assert.Equal(5, store.State.CagedProgress.BestStreak);
    }

    [Fact]
    public void RecordTransposeRound_accumulates_progress_and_session()
    {
        var store = NewStore();
        var session = store.RecordTransposeRound(3, 4, 55, 2);
        Assert.Equal(SessionType.Transpose, session.Type);
        Assert.Equal("transpose", session.RefId);
        Assert.Equal("转调练习", session.Title);
        Assert.Equal("3/4 正确", session.Detail);
        Assert.Equal(0.75, session.Accuracy!.Value, 6);
        Assert.Equal(1, store.State.TransposeProgress.Rounds);
        Assert.Equal(4, store.State.TransposeProgress.TotalQuestions);
        Assert.Equal(3, store.State.TransposeProgress.TotalCorrect);
        Assert.Equal(2, store.State.TransposeProgress.BestStreak);
        store.RecordTransposeRound(4, 4, 40, 4);
        Assert.Equal(2, store.State.TransposeProgress.Rounds);
        Assert.Equal(7, store.State.TransposeProgress.TotalCorrect);
        Assert.Equal(4, store.State.TransposeProgress.BestStreak);
        // New progress survives a reload.
        var reopened = NewStore();
        Assert.Equal(2, reopened.State.TransposeProgress.Rounds);
        Assert.Equal(7, reopened.State.TransposeProgress.TotalCorrect);
    }

    [Fact]
    public void Session_history_is_capped_and_newest_first()
    {
        var store = NewStore();
        for (var i = 0; i < 810; i += 1)
        {
            store.RecordRhythm(10, 60 + (i % 30));
        }
        Assert.Equal(800, store.State.Sessions.Count);
        Assert.Equal(810, store.State.RhythmProgress.Sessions);
        // Newest sessions are kept.
        Assert.Contains("89 BPM", store.State.Sessions[0].Detail);
        Assert.Contains("70 BPM", store.State.Sessions[^1].Detail);
    }
}
