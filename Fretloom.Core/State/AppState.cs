using System.Text.Json;
using System.Text.Json.Serialization;
using Fretloom.Core.Data;

namespace Fretloom.Core.State;

public enum SessionType
{
    Exercise,
    Atlas,
    Ear,
    Rhythm,
    Caged,
    Transpose,
    Chord,
    Plan,
}

public sealed class PracticeSession
{
    public string Id { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public SessionType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? RefId { get; set; }
    public double Seconds { get; set; }
    public int? Score { get; set; }
    public double? Accuracy { get; set; }
    public string? Detail { get; set; }
}

public sealed class ExerciseProgress
{
    public int Completions { get; set; }
    public int BestBpm { get; set; }
    public string LastPracticedAt { get; set; } = string.Empty;
    public double? LastAccuracy { get; set; }
}

public sealed class NoteStat
{
    public int Correct { get; set; }
    public int Wrong { get; set; }
}

public sealed class AtlasProgress
{
    public int Rounds { get; set; }
    public int TotalQuestions { get; set; }
    public int TotalCorrect { get; set; }
    public int BestScore { get; set; }
    public int BestStreak { get; set; }
    public Dictionary<string, NoteStat> Notes { get; set; } = new();
}

public sealed class EarModeStat
{
    public int Rounds { get; set; }
    public int Correct { get; set; }
    public int Total { get; set; }
}

public sealed class EarProgress
{
    public int Rounds { get; set; }
    public int TotalQuestions { get; set; }
    public int TotalCorrect { get; set; }
    public double BestAccuracy { get; set; }
    public Dictionary<string, EarModeStat> ByMode { get; set; } = new();
}

public sealed class Profile
{
    public string Name { get; set; } = "琴友";
    public int DailyGoalMin { get; set; } = 20;
    public string CreatedAt { get; set; } = string.Empty;
}

public sealed class AppSettings
{
    public double Volume { get; set; } = 0.8;
    public int DefaultRootPc { get; set; }
    public ScaleId DefaultScaleId { get; set; } = ScaleId.Major;
    public TuningId DefaultTuning { get; set; } = TuningId.Standard;
}

public sealed class RhythmProgress
{
    public int Sessions { get; set; }
    public int BestBpm { get; set; }
}

public sealed class CagedProgress
{
    public int Rounds { get; set; }
    public int TotalQuestions { get; set; }
    public int TotalCorrect { get; set; }
    public int BestScore { get; set; }
    public int BestStreak { get; set; }
}

public sealed class TransposeProgress
{
    public int Rounds { get; set; }
    public int TotalQuestions { get; set; }
    public int TotalCorrect { get; set; }
    public int BestStreak { get; set; }
}

public sealed class AppState
{
    public int Version { get; set; } = 1;
    public Profile Profile { get; set; } = new();
    public AppSettings Settings { get; set; } = new();
    public List<PracticeSession> Sessions { get; set; } = new();
    public Dictionary<string, ExerciseProgress> ExerciseProgress { get; set; } = new();
    public AtlasProgress AtlasProgress { get; set; } = new();
    public EarProgress EarProgress { get; set; } = new();
    public Dictionary<string, bool> PlanProgress { get; set; } = new();
    public RhythmProgress RhythmProgress { get; set; } = new();
    public CagedProgress CagedProgress { get; set; } = new();
    public TransposeProgress TransposeProgress { get; set; } = new();
    public string? LastExerciseId { get; set; }

    public static AppState CreateInitial() => new()
    {
        Profile = new Profile { CreatedAt = DateTime.Now.ToString("O") },
    };
}

/// <summary>
/// Local-first state with JSON persistence and the same activity rules as the design prototype.
/// All mutation methods clone, commit, persist and notify listeners.
/// </summary>
public sealed class AppStore
{
    private const int MaxSessions = 800;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string? _storagePath;
    public AppState State { get; private set; }

    public event Action? Changed;

    public AppStore(string? storagePath = null)
    {
        _storagePath = storagePath ?? DefaultStoragePath();
        State = Load();
    }

    public static string DefaultStoragePath()
    {
        try
        {
            var overridePath = Environment.GetEnvironmentVariable("FRETLOOM_STATE_PATH");
            if (!string.IsNullOrWhiteSpace(overridePath)) return overridePath;
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Fretloom");
            return Path.Combine(folder, "state.json");
        }
        catch
        {
            return Path.Combine(Path.GetTempPath(), "fretloom-state.json");
        }
    }

    private AppState Load()
    {
        try
        {
            if (_storagePath is not null && File.Exists(_storagePath))
            {
                var json = File.ReadAllText(_storagePath);
                var loaded = JsonSerializer.Deserialize<AppState>(json, JsonOptions);
                if (loaded is not null)
                {
                    Normalize(loaded);
                    return loaded;
                }
            }
        }
        catch
        {
            // Corrupt or unreadable state should never prevent the app from opening.
        }
        return AppState.CreateInitial();
    }

    private static void Normalize(AppState state)
    {
        state.Profile ??= new Profile();
        state.Settings ??= new AppSettings();
        state.Sessions ??= new List<PracticeSession>();
        state.ExerciseProgress ??= new Dictionary<string, ExerciseProgress>();
        state.AtlasProgress ??= new AtlasProgress();
        state.AtlasProgress.Notes ??= new Dictionary<string, NoteStat>();
        state.EarProgress ??= new EarProgress();
        state.EarProgress.ByMode ??= new Dictionary<string, EarModeStat>();
        state.PlanProgress ??= new Dictionary<string, bool>();
        state.RhythmProgress ??= new RhythmProgress();
        state.CagedProgress ??= new CagedProgress();
        state.TransposeProgress ??= new TransposeProgress();
        state.Profile.DailyGoalMin = Math.Clamp(state.Profile.DailyGoalMin, 5, 120);
        state.Profile.Name = string.IsNullOrWhiteSpace(state.Profile.Name) ? "琴友" : state.Profile.Name.Trim();
        state.Settings.Volume = Math.Clamp(state.Settings.Volume, 0, 1);
        state.Settings.DefaultRootPc = ((state.Settings.DefaultRootPc % 12) + 12) % 12;
    }

    private void Save()
    {
        try
        {
            if (_storagePath is null) return;
            var folder = Path.GetDirectoryName(_storagePath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(_storagePath, JsonSerializer.Serialize(State, JsonOptions));
        }
        catch
        {
            // Keep the in-memory session alive if storage is read-only (e.g. browser).
        }
    }

    private void Commit(AppState next)
    {
        State = next;
        Save();
        Changed?.Invoke();
    }

    private static AppState Clone(AppState state) =>
        JsonSerializer.Deserialize<AppState>(JsonSerializer.Serialize(state, JsonOptions), JsonOptions)
        ?? AppState.CreateInitial();

    private static string NewId(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private static PracticeSession AddSession(
        AppState draft,
        SessionType type,
        string title,
        double seconds,
        string? refId = null,
        int? score = null,
        double? accuracy = null,
        string? detail = null)
    {
        var now = DateTime.Now;
        var session = new PracticeSession
        {
            Id = NewId("session"),
            Date = DateHelpers.ToDateKey(now),
            CreatedAt = now.ToString("O"),
            Type = type,
            Title = title,
            RefId = refId,
            Seconds = Math.Max(1, Math.Round(seconds)),
            Score = score,
            Accuracy = accuracy,
            Detail = detail,
        };
        draft.Sessions.Insert(0, session);
        if (draft.Sessions.Count > MaxSessions) draft.Sessions.RemoveRange(MaxSessions, draft.Sessions.Count - MaxSessions);
        return session;
    }

    public PracticeSession? RecordExercise(string exerciseId, double seconds, int bpm, string mode, bool completed = true)
    {
        var exercise = ExerciseLibrary.Get(exerciseId);
        if (exercise is null) return null;
        var draft = Clone(State);
        draft.ExerciseProgress.TryGetValue(exerciseId, out var previous);
        draft.ExerciseProgress[exerciseId] = new ExerciseProgress
        {
            Completions = (previous?.Completions ?? 0) + 1,
            BestBpm = Math.Max(previous?.BestBpm ?? 0, bpm),
            LastPracticedAt = DateTime.Now.ToString("O"),
            LastAccuracy = previous?.LastAccuracy,
        };
        draft.LastExerciseId = exerciseId;
        if (completed) draft.PlanProgress[$"exercise:{exerciseId}"] = true;
        var session = AddSession(
            draft,
            SessionType.Exercise,
            $"{exercise.Title} · {exercise.Subtitle}",
            seconds,
            exerciseId,
            detail: $"{bpm} BPM · {(mode == "follow" ? "跟弹" : "听示范")}");
        Commit(draft);
        return session;
    }

    public PracticeSession RecordAtlasRound(
        int correct,
        int total,
        double seconds,
        int bestStreak,
        string mode,
        IReadOnlyDictionary<string, NoteStat>? notes = null)
    {
        var draft = Clone(State);
        total = Math.Max(0, total);
        correct = Math.Clamp(correct, 0, total);
        draft.AtlasProgress.Rounds += 1;
        draft.AtlasProgress.TotalQuestions += total;
        draft.AtlasProgress.TotalCorrect += correct;
        draft.AtlasProgress.BestScore = Math.Max(draft.AtlasProgress.BestScore, correct);
        draft.AtlasProgress.BestStreak = Math.Max(draft.AtlasProgress.BestStreak, bestStreak);
        if (notes is not null)
        {
            foreach (var (pc, stats) in notes)
            {
                if (!draft.AtlasProgress.Notes.TryGetValue(pc, out var existing))
                {
                    existing = new NoteStat();
                    draft.AtlasProgress.Notes[pc] = existing;
                }
                existing.Correct += stats.Correct;
                existing.Wrong += stats.Wrong;
            }
        }
        if (total > 0) draft.PlanProgress["atlas:quiz"] = true;
        var session = AddSession(
            draft,
            SessionType.Atlas,
            "寻音挑战",
            Math.Max(8, seconds),
            "atlas-quiz",
            correct,
            total > 0 ? (double)correct / total : 0,
            $"{(mode == "degree" ? "级数寻位" : "音名寻位")} · {correct}/{total}");
        Commit(draft);
        return session;
    }

    public PracticeSession RecordEarRound(string mode, int correct, int total, double seconds, double accuracy)
    {
        var titles = new Dictionary<string, string>
        {
            ["interval"] = "音程听辨",
            ["note"] = "听音辨名",
            ["degree"] = "音阶度数",
        };
        var title = titles.TryGetValue(mode, out var value) ? value : mode;
        var draft = Clone(State);
        total = Math.Max(0, total);
        correct = Math.Clamp(correct, 0, total);
        accuracy = total > 0 ? (double)correct / total : 0;
        draft.EarProgress.Rounds += 1;
        draft.EarProgress.TotalQuestions += total;
        draft.EarProgress.TotalCorrect += correct;
        draft.EarProgress.BestAccuracy = Math.Max(draft.EarProgress.BestAccuracy, accuracy);
        if (!draft.EarProgress.ByMode.TryGetValue(mode, out var previous))
        {
            previous = new EarModeStat();
            draft.EarProgress.ByMode[mode] = previous;
        }
        previous.Rounds += 1;
        previous.Correct += correct;
        previous.Total += total;
        if (total > 0) draft.PlanProgress["ear:round"] = true;
        var session = AddSession(
            draft,
            SessionType.Ear,
            $"耳力训练 · {title}",
            Math.Max(8, seconds),
            $"ear-{mode}",
            correct,
            accuracy,
            $"{correct}/{total} 正确");
        Commit(draft);
        return session;
    }

    public PracticeSession RecordCagedRound(int correct, int total, double seconds, int bestStreak, string mode)
    {
        var draft = Clone(State);
        total = Math.Max(0, total);
        correct = Math.Clamp(correct, 0, total);
        draft.CagedProgress.Rounds += 1;
        draft.CagedProgress.TotalQuestions += total;
        draft.CagedProgress.TotalCorrect += correct;
        draft.CagedProgress.BestScore = Math.Max(draft.CagedProgress.BestScore, correct);
        draft.CagedProgress.BestStreak = Math.Max(draft.CagedProgress.BestStreak, bestStreak);
        var title = mode == "position" ? "CAGED 记忆 · 记位置" : "CAGED 记忆 · 认形状";
        var session = AddSession(
            draft,
            SessionType.Caged,
            title,
            Math.Max(8, seconds),
            $"caged-{mode}",
            correct,
            total > 0 ? (double)correct / total : 0,
            $"{correct}/{total} 正确");
        Commit(draft);
        return session;
    }

    public PracticeSession RecordTransposeRound(int correct, int total, double seconds, int bestStreak)
    {
        var draft = Clone(State);
        total = Math.Max(0, total);
        correct = Math.Clamp(correct, 0, total);
        draft.TransposeProgress.Rounds += 1;
        draft.TransposeProgress.TotalQuestions += total;
        draft.TransposeProgress.TotalCorrect += correct;
        draft.TransposeProgress.BestStreak = Math.Max(draft.TransposeProgress.BestStreak, bestStreak);
        var session = AddSession(
            draft,
            SessionType.Transpose,
            "转调练习",
            Math.Max(8, seconds),
            "transpose",
            correct,
            total > 0 ? (double)correct / total : 0,
            $"{correct}/{total} 正确");
        Commit(draft);
        return session;
    }

    public PracticeSession? RecordRhythm(double seconds, int bpm)
    {
        if (seconds < 5) return null;
        var draft = Clone(State);
        draft.RhythmProgress.Sessions += 1;
        draft.RhythmProgress.BestBpm = Math.Max(draft.RhythmProgress.BestBpm, bpm);
        var session = AddSession(
            draft,
            SessionType.Rhythm,
            $"节奏工坊 · {bpm} BPM",
            seconds,
            "metronome",
            detail: $"节拍器练习 · {bpm} BPM");
        Commit(draft);
        return session;
    }

    public void TogglePlanItem(string itemId)
    {
        var item = PlanLibrary.Items.FirstOrDefault(entry => entry.Id == itemId);
        if (item is null) return;
        var draft = Clone(State);
        var done = PlanLibrary.IsItemDone(item, draft.PlanProgress);
        if (done)
        {
            draft.PlanProgress.Remove(item.Id);
            if (item.Milestone is not null) draft.PlanProgress.Remove(item.Milestone);
        }
        else
        {
            draft.PlanProgress[item.Id] = true;
        }
        Commit(draft);
    }

    public void UpdateProfile(string? name = null, int? dailyGoalMin = null)
    {
        var draft = Clone(State);
        if (name is not null)
        {
            var trimmed = name.Trim();
            if (trimmed.Length > 20) trimmed = trimmed[..20];
            if (trimmed.Length > 0) draft.Profile.Name = trimmed;
        }
        if (dailyGoalMin is { } goal) draft.Profile.DailyGoalMin = Math.Clamp(goal, 5, 120);
        Commit(draft);
    }

    public void UpdateSettings(
        double? volume = null,
        int? defaultRootPc = null,
        ScaleId? defaultScaleId = null,
        TuningId? defaultTuning = null)
    {
        var draft = Clone(State);
        if (volume is { } v) draft.Settings.Volume = Math.Clamp(v, 0, 1);
        if (defaultRootPc is { } root) draft.Settings.DefaultRootPc = ((root % 12) + 12) % 12;
        if (defaultScaleId is { } scale) draft.Settings.DefaultScaleId = scale;
        if (defaultTuning is { } tuning) draft.Settings.DefaultTuning = tuning;
        Commit(draft);
    }

    public void SetLastExercise(string exerciseId)
    {
        if (State.LastExerciseId == exerciseId) return;
        var draft = Clone(State);
        draft.LastExerciseId = exerciseId;
        Commit(draft);
    }

    public string ExportState() => JsonSerializer.Serialize(State, JsonOptions);

    public (bool Ok, string? Error) ImportState(string json)
    {
        try
        {
            // Reject arbitrary JSON that merely happens to deserialize into an empty
            // AppState: an exported backup always carries a "sessions" array.
            using (var document = JsonDocument.Parse(json))
            {
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    return (false, "文件格式不正确：没有找到 Fretloom 的练习记录。");
                var looksLikeBackup = document.RootElement.EnumerateObject().Any(property =>
                    property.Name.Equals("sessions", StringComparison.OrdinalIgnoreCase)
                    || property.Name.Equals("profile", StringComparison.OrdinalIgnoreCase));
                if (!looksLikeBackup)
                    return (false, "文件格式不正确：没有找到 Fretloom 的练习记录。");
            }
            var parsed = JsonSerializer.Deserialize<AppState>(json, JsonOptions);
            if (parsed is null || parsed.Sessions is null)
                return (false, "文件格式不正确：没有找到 Fretloom 的练习记录。");
            Normalize(parsed);
            Commit(parsed);
            return (true, null);
        }
        catch
        {
            return (false, "无法读取这个文件，请确认它是 Fretloom 导出的 JSON 备份。");
        }
    }

    public void ResetState() => Commit(AppState.CreateInitial());

    public void NotifyChanged() => Changed?.Invoke();
}
