namespace Mofucat.JobScheduler.Tests.Mock;

public static class TestTimeZones
{
    public static TimeZoneInfo Tokyo { get; } = TimeZoneInfo.CreateCustomTimeZone("Test/Tokyo", TimeSpan.FromHours(9), "Test/Tokyo", "Test/Tokyo");

    public static TimeZoneInfo Eastern { get; } = CreateEastern(false);

    public static TimeZoneInfo EasternWithoutDaylightSavingTime { get; } = CreateEastern(true);

    public static TimeZoneInfo Sydney { get; } = Create("Test/Sydney", TimeSpan.FromHours(10), TimeSpan.FromHours(1), CreateTransition(10, 1, 2), CreateTransition(4, 1, 3), false);

    public static TimeZoneInfo LordHowe { get; } = Create("Test/LordHowe", new TimeSpan(10, 30, 0), TimeSpan.FromMinutes(30), CreateTransition(10, 1, 2), CreateTransition(4, 1, 2), false);

    public static TimeZoneInfo Troll { get; } = Create("Test/Troll", TimeSpan.Zero, TimeSpan.FromHours(2), CreateTransition(3, 5, 1), CreateTransition(10, 5, 3), false);

    public static TimeZoneInfo StandardTimeForward { get; } = CreateStandardTimeChange("Test/StandardTimeForward", TimeSpan.FromHours(8), TimeSpan.FromHours(3));

    public static TimeZoneInfo StandardTimeBackward { get; } = CreateStandardTimeChange("Test/StandardTimeBackward", TimeSpan.FromHours(11), TimeSpan.FromHours(-3));

    public static TimeZoneInfo DateLineMoved { get; } = CreateStandardTimeChange("Test/DateLineMoved", TimeSpan.FromHours(-10), TimeSpan.FromHours(24));

    private static TimeZoneInfo CreateEastern(bool disableDaylightSavingTime) =>
        Create("Test/Eastern", TimeSpan.FromHours(-5), TimeSpan.FromHours(1), CreateTransition(3, 2, 2), CreateTransition(11, 1, 2), disableDaylightSavingTime);

    private static TimeZoneInfo Create(string id, TimeSpan baseUtcOffset, TimeSpan daylightDelta, TimeZoneInfo.TransitionTime start, TimeZoneInfo.TransitionTime end, bool disableDaylightSavingTime)
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, daylightDelta, start, end);
        return TimeZoneInfo.CreateCustomTimeZone(id, baseUtcOffset, id, $"{id} Standard", $"{id} Daylight", [rule], disableDaylightSavingTime);
    }

    private static TimeZoneInfo CreateStandardTimeChange(string id, TimeSpan baseUtcOffset, TimeSpan baseUtcOffsetDelta)
    {
        var date = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var start = TimeZoneInfo.TransitionTime.CreateFixedDateRule(DateTime.MinValue, 1, 1);
        var end = TimeZoneInfo.TransitionTime.CreateFixedDateRule(DateTime.MinValue.AddMilliseconds(1), 1, 1);
        var before = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, date.AddDays(-1), TimeSpan.Zero, start, end, TimeSpan.Zero);
        var after = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(date, DateTime.MaxValue.Date, TimeSpan.Zero, start, end, baseUtcOffsetDelta);
        return TimeZoneInfo.CreateCustomTimeZone(id, baseUtcOffset, id, id, id, [before, after]);
    }

    private static TimeZoneInfo.TransitionTime CreateTransition(int month, int week, int hour) =>
        TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, hour, 0, 0, DateTimeKind.Unspecified), month, week, DayOfWeek.Sunday);
}
