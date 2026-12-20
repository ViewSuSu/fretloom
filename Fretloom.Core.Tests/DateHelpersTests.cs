using Fretloom.Core;
using Fretloom.Core.State;

namespace Fretloom.Core.Tests;

public class DateHelpersTests
{
    private static PracticeSession Session(string date, double seconds = 300) => new()
    {
        Date = date,
        Seconds = seconds,
        Title = "test",
    };

    [Fact]
    public void Date_keys_round_trip_and_bad_keys_fall_back_to_today()
    {
        var date = new DateTime(2026, 12, 20, 15, 30, 0);
        Assert.Equal("2026-12-20", DateHelpers.ToDateKey(date));
        Assert.Equal(new DateTime(2026, 12, 20), DateHelpers.FromDateKey("2026-12-20"));
        Assert.Equal(DateTime.Today, DateHelpers.FromDateKey("not-a-date"));
        Assert.Equal(DateTime.Today, DateHelpers.FromDateKey(""));
    }

    [Fact]
    public void Weekday_labels_are_chinese()
    {
        // 2026-12-20 is a Sunday.
        Assert.Equal("周日", DateHelpers.WeekdayLabel(new DateTime(2026, 12, 20)));
        Assert.Equal("周一", DateHelpers.WeekdayLabel(new DateTime(2026, 12, 21)));
        Assert.Equal("周六", DateHelpers.WeekdayLabel(new DateTime(2026, 12, 26)));
    }

    [Fact]
    public void LastNDays_is_chronological_and_ends_with_today()
    {
        var now = new DateTime(2026, 12, 20, 9, 0, 0);
        var days = DateHelpers.LastNDays(7, now);
        Assert.Equal(7, days.Count);
        Assert.Equal("2026-12-14", days[0].Key);
        Assert.Equal("2026-12-20", days[6].Key);
        Assert.Equal("周日", days[6].Weekday);
        Assert.True(days[6].IsToday);
        Assert.All(days.Take(6), day => Assert.False(day.IsToday));
        Assert.Equal(14, days[0].DayOfMonth);
        Assert.Equal(20, days[6].DayOfMonth);
        Assert.Equal("周二", days[1].Weekday);
        Assert.Equal("周日", days[6].Weekday);
        // One day of history.
        var single = DateHelpers.LastNDays(1, now);
        Assert.Single(single);
        Assert.True(single[0].IsToday);
    }

    [Fact]
    public void SecondsByDate_sums_sessions_and_ignores_negative_values()
    {
        var sessions = new[]
        {
            Session("2026-12-19", 120),
            Session("2026-12-19", 180),
            Session("2026-12-20", 60),
            Session("2026-12-20", -50),
        };
        var map = DateHelpers.SecondsByDate(sessions);
        Assert.Equal(300, map["2026-12-19"]);
        Assert.Equal(60, map["2026-12-20"]);
        Assert.Equal(2, map.Count);
        Assert.Equal(300, DateHelpers.TotalSecondsOn(sessions, "2026-12-19"));
        Assert.Equal(0, DateHelpers.TotalSecondsOn(sessions, "2026-01-01"));
        Assert.Equal(360, DateHelpers.TotalSeconds(sessions));
    }

    [Fact]
    public void Streak_counts_today_and_yesterday_and_survives_a_missing_today()
    {
        var now = new DateTime(2026, 12, 20);
        var sessions = new[]
        {
            Session("2026-12-20"), Session("2026-12-19"), Session("2026-12-18"),
            Session("2026-12-16"),
        };
        Assert.Equal(3, DateHelpers.CalculateStreak(sessions, now));
        // If today has no practice yet, yesterday's run still counts.
        Assert.Equal(2, DateHelpers.CalculateStreak(sessions.Where(s => s.Date != "2026-12-20"), now));
        // A gap of one full day breaks the streak.
        Assert.Equal(0, DateHelpers.CalculateStreak(sessions.Where(s => s.Date == "2026-12-18"), now));
        Assert.Equal(0, DateHelpers.CalculateStreak(Array.Empty<PracticeSession>(), now));
    }

    [Fact]
    public void Streak_ignores_zero_second_sessions()
    {
        var now = new DateTime(2026, 12, 20);
        var sessions = new[]
        {
            Session("2026-12-20", 0), Session("2026-12-19", 120),
        };
        Assert.Equal(1, DateHelpers.CalculateStreak(sessions, now));
        Assert.Equal(0, DateHelpers.CalculateStreak([Session("2026-12-20", 0)], now));
    }

    [Fact]
    public void Best_streak_finds_the_longest_run()
    {
        var sessions = new[]
        {
            Session("2026-12-01"), Session("2026-12-02"), Session("2026-12-03"), Session("2026-12-04"),
            Session("2026-12-08"), Session("2026-12-09"),
            Session("2026-12-20"),
        };
        Assert.Equal(4, DateHelpers.CalculateBestStreak(sessions));
        Assert.Equal(1, DateHelpers.CalculateBestStreak([Session("2026-12-20")]));
        Assert.Equal(0, DateHelpers.CalculateBestStreak(Array.Empty<PracticeSession>()));
        // Duplicate dates on the same day must not inflate the streak.
        var duplicates = new[] { Session("2026-12-01"), Session("2026-12-01"), Session("2026-12-02") };
        Assert.Equal(2, DateHelpers.CalculateBestStreak(duplicates));
    }

    [Fact]
    public void Minutes_and_friendly_labels()
    {
        Assert.Equal("0", DateHelpers.MinutesLabel(0));
        Assert.Equal("1", DateHelpers.MinutesLabel(1));
        Assert.Equal("1", DateHelpers.MinutesLabel(20));
        Assert.Equal("1", DateHelpers.MinutesLabel(30));
        Assert.Equal("2", DateHelpers.MinutesLabel(90));
        Assert.Equal("10", DateHelpers.MinutesLabel(600));
        Assert.Equal("12 月 20 日 · 周日", DateHelpers.FriendlyDate(new DateTime(2026, 12, 20)));
    }

    [Theory]
    [InlineData(0, "夜深了")]
    [InlineData(4, "夜深了")]
    [InlineData(5, "早上好")]
    [InlineData(10, "早上好")]
    [InlineData(11, "中午好")]
    [InlineData(12, "中午好")]
    [InlineData(13, "下午好")]
    [InlineData(17, "下午好")]
    [InlineData(18, "晚上好")]
    [InlineData(23, "晚上好")]
    public void Greeting_depends_on_hour(int hour, string expected)
    {
        Assert.Equal(expected, DateHelpers.GreetingForHour(hour));
    }
}
