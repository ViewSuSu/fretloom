using System.Globalization;
using Fretloom.Core.State;

namespace Fretloom.Core;

public sealed record DayBucket(string Key, DateTime Date, string Weekday, int DayOfMonth, bool IsToday);

public static class DateHelpers
{
    private static readonly string[] WeekdayShort = ["日", "一", "二", "三", "四", "五", "六"];

    public static string ToDateKey(DateTime? date = null)
    {
        var value = date ?? DateTime.Now;
        return $"{value:yyyy-MM-dd}";
    }

    public static DateTime FromDateKey(string key)
    {
        return DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : DateTime.Today;
    }

    public static DateTime AddDays(DateTime date, int amount) => date.Date.AddDays(amount);

    public static string WeekdayLabel(DateTime date) => $"周{WeekdayShort[(int)date.DayOfWeek]}";

    public static List<DayBucket> LastNDays(int count, DateTime? now = null)
    {
        var current = now ?? DateTime.Now;
        var todayKey = ToDateKey(current);
        var days = new List<DayBucket>();
        for (var offset = count - 1; offset >= 0; offset -= 1)
        {
            var date = AddDays(current, -offset);
            var key = ToDateKey(date);
            days.Add(new DayBucket(key, date, WeekdayLabel(date), date.Day, key == todayKey));
        }
        return days;
    }

    public static Dictionary<string, double> SecondsByDate(IEnumerable<PracticeSession> sessions)
    {
        var map = new Dictionary<string, double>();
        foreach (var session in sessions)
        {
            map.TryGetValue(session.Date, out var current);
            map[session.Date] = current + Math.Max(0, session.Seconds);
        }
        return map;
    }

    public static double TotalSecondsOn(IEnumerable<PracticeSession> sessions, string dateKey) =>
        sessions.Where(session => session.Date == dateKey).Sum(session => Math.Max(0, session.Seconds));

    public static double TotalSeconds(IEnumerable<PracticeSession> sessions) =>
        sessions.Sum(session => Math.Max(0, session.Seconds));

    public static int CalculateStreak(IEnumerable<PracticeSession> sessions, DateTime? now = null)
    {
        var active = sessions
            .Where(session => session.Seconds > 0)
            .Select(session => session.Date)
            .ToHashSet();
        if (active.Count == 0) return 0;
        var cursor = (now ?? DateTime.Now).Date;
        if (!active.Contains(ToDateKey(cursor)))
        {
            cursor = cursor.AddDays(-1);
            if (!active.Contains(ToDateKey(cursor))) return 0;
        }
        var streak = 0;
        while (active.Contains(ToDateKey(cursor)))
        {
            streak += 1;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }

    public static int CalculateBestStreak(IEnumerable<PracticeSession> sessions)
    {
        var activeDates = sessions
            .Where(session => session.Seconds > 0)
            .Select(session => session.Date)
            .Distinct()
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToList();
        if (activeDates.Count == 0) return 0;
        var best = 1;
        var current = 1;
        for (var index = 1; index < activeDates.Count; index += 1)
        {
            var diff = (FromDateKey(activeDates[index]) - FromDateKey(activeDates[index - 1])).TotalDays;
            if (Math.Abs(diff - 1) < 0.01)
            {
                current += 1;
                best = Math.Max(best, current);
            }
            else if (diff > 1.5)
            {
                current = 1;
            }
        }
        return best;
    }

    public static string MinutesLabel(double seconds)
    {
        if (seconds <= 0) return "0";
        return Math.Max(1, Math.Round(seconds / 60)).ToString(CultureInfo.InvariantCulture);
    }

    public static string GreetingForHour(int hour)
    {
        if (hour < 5) return "夜深了";
        if (hour < 11) return "早上好";
        if (hour < 13) return "中午好";
        if (hour < 18) return "下午好";
        return "晚上好";
    }

    public static string FriendlyDate(DateTime? date = null)
    {
        var value = date ?? DateTime.Now;
        return $"{value.Month} 月 {value.Day} 日 · {WeekdayLabel(value)}";
    }
}
