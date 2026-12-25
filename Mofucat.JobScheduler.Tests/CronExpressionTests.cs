namespace Mofucat.JobScheduler.Tests;

using Mofucat.JobScheduler.Tests.Mock;

public sealed class CronExpressionTests
{
    [Theory]
    [InlineData("*/5 * * * * *")]
    [InlineData("0 0 1 1 *")]
    public void ParseWhenExpressionIsValidThenStoresOriginalExpression(string value)
    {
        var expression = CronExpression.Parse(value);

        Assert.Equal(value, expression.Expression);
    }

    [Fact]
    public void ParseWhenExpressionHasInvalidFieldCountThenThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => CronExpression.Parse("* * * *"));
    }

    [Fact]
    public void ParseWhenExpressionHasOutOfRangeValueThenThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => CronExpression.Parse("60 * * * * *"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("* * * * * * *")]
    [InlineData("*/0 * * * *")]
    [InlineData("*/a * * * *")]
    [InlineData("a * * * *")]
    [InlineData("1a * * * *")]
    [InlineData("5- * * * *")]
    [InlineData("-5 * * * *")]
    [InlineData("1-2-3 * * * *")]
    [InlineData("1/2/3 * * * *")]
    [InlineData("5, * * * *")]
    [InlineData(",5 * * * *")]
    [InlineData("5,,6 * * * *")]
    [InlineData("*-5 * * * *")]
    [InlineData("5-3 * * * *")]
    [InlineData("1,5-3 * * * *")]
    [InlineData("5-60 * * * *")]
    [InlineData("100 * * * *")]
    [InlineData("*/2147483648 * * * *")]
    [InlineData("*/4772185890 * * * *")]
    [InlineData("99999999999 * * * *")]
    [InlineData("18446744073709551616 * * * *")]
    [InlineData("JAN * * * *")]
    [InlineData("MON * * * *")]
    [InlineData("0 0 0 * *")]
    [InlineData("0 0 00 * *")]
    [InlineData("0 0 * 0 *")]
    [InlineData("0 0 1 JANUARY *")]
    [InlineData("0 0 * * MO")]
    [InlineData("0 0 * * SAT-SUN")]
    [InlineData("0 0 1 */JAN *")]
    [InlineData("0 0 1 JAN1 *")]
    [InlineData("@")]
    [InlineData("@reboot")]
    [InlineData("@Daily")]
    [InlineData("@daily 1")]
    [InlineData("@every_minute")]
    public void ParseWhenFieldIsInvalidThenThrowsFormatException(string value)
    {
        Assert.Throws<FormatException>(() => CronExpression.Parse(value));
    }

    [Theory]
    [InlineData("a b c d", "Cron expression must have 5 or 6 fields. expression=[a b c d]")]
    [InlineData("  @reboot  ", "Unsupported macro. expression=[  @reboot  ]")]
    [InlineData("60 24 32 13 8", "min=[0], max=[59], name=[minute], field=[60]")]
    [InlineData("0  24  32  13  8", "min=[0], max=[23], name=[hour], field=[24]")]
    [InlineData("0 5-3 * * *", "min=[0], max=[23], name=[hour], field=[5-3]")]
    [InlineData("0 0 0 0 8", "min=[1], max=[31], name=[day-of-month], field=[0]")]
    [InlineData("0 0 32 13 8", "min=[1], max=[31], name=[day-of-month], field=[32]")]
    [InlineData("0 0 1 0 8", "min=[1], max=[12], name=[month], field=[0]")]
    [InlineData("0 0 1 13 8", "min=[1], max=[12], name=[month], field=[13]")]
    [InlineData("0 0 1 1 8", "min=[0], max=[7], name=[day-of-week], field=[8]")]
    [InlineData("a 60 * * * *", "Invalid field. name=[second], field=[a]")]
    [InlineData("0 5- * * 8", "Invalid field. name=[hour], field=[5-]")]
    [InlineData("  0  5-  *  *  8  ", "Invalid field. name=[hour], field=[5-]")]
    [InlineData("0 0 1 DEC-JANUARY *", "Invalid field. name=[month], field=[DEC-JANUARY]")]
    public void ParseWhenExpressionIsInvalidThenMessageDescribesFirstError(string value, string expected)
    {
        var exception = Assert.Throws<FormatException>(() => CronExpression.Parse(value));

        Assert.EndsWith(expected, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("  0 3 * * 1-5  ")]
    [InlineData("0  3   *  *  1-5")]
    [InlineData("\t0\t3\t*\t*\t1-5\t")]
    [InlineData("0\u30003\u3000*\u3000*\u30001-5")]
    [InlineData("0\r\n3\v*\f*\n1-5")]
    [InlineData("0\u00853\u00A0*\u2003*\u20281-5")]
    public void ParseWhenFieldsAreSeparatedByWhiteSpaceThenMatchesSameExpression(string value)
    {
        AssertSameOccurrences(CronExpression.Parse("0 3 * * 1-5"), CronExpression.Parse(value));
    }

    [Fact]
    public void TryParseWhenCharacterIsBetweenFieldsThenOnlyWhiteSpaceSeparates()
    {
        var characters = Enumerable.Range(Char.MinValue, Char.MaxValue + 1).Select(static x => (char)x).ToArray();

        var separators = characters.Where(static x => CronExpression.TryParse($"0 0 1 1{x}1", out _));

        Assert.Equal(characters.Where(Char.IsWhiteSpace), separators);
    }

    [Theory]
    [InlineData("0 9 * * MON-FRI", "0 9 * * 1-5")]
    [InlineData("0 9 * * mon,Wed,FRI", "0 9 * * 1,3,5")]
    [InlineData("0 0 * * SUN", "0 0 * * 0")]
    [InlineData("0 0 * * SAT", "0 0 * * 6")]
    [InlineData("0 0 1 JAN,jul *", "0 0 1 1,7 *")]
    [InlineData("0 0 1 jan-3 *", "0 0 1 1-3 *")]
    [InlineData("0 0 1 JAN-DEC/3 *", "0 0 1 1-12/3 *")]
    public void ParseWhenNamesAreUsedThenMatchesNumericExpression(string value, string numeric)
    {
        AssertSameOccurrences(CronExpression.Parse(numeric), CronExpression.Parse(value));
    }

    [Theory]
    [InlineData("@yearly", "0 0 1 1 *")]
    [InlineData("@annually", "0 0 1 1 *")]
    [InlineData("@monthly", "0 0 1 * *")]
    [InlineData("@weekly", "0 0 * * 0")]
    [InlineData("@daily", "0 0 * * *")]
    [InlineData("@midnight", "0 0 * * *")]
    [InlineData("@hourly", "0 * * * *")]
    [InlineData("  @daily  ", "0 0 * * *")]
    public void ParseWhenMacroIsUsedThenMatchesEquivalentExpression(string value, string equivalent)
    {
        var expression = CronExpression.Parse(value);

        Assert.Equal(value, expression.Expression);
        AssertSameOccurrences(CronExpression.Parse(equivalent), expression);
    }

    [Fact]
    public void ParseWhenMacroIsUsedAgainThenReturnsSameInstance()
    {
        Assert.Same(CronExpression.Parse("@daily"), CronExpression.Parse("@daily"));
    }

    [Theory]
    [InlineData("@hourly", "0 * * * *")]
    [InlineData("@daily", "0 0 * * *")]
    public void GetOccurrencesWithTimeZoneWhenMacroIsUsedThenHandlesRepeatedTimeLikeEquivalentExpression(string value, string equivalent)
    {
        var from = new DateTimeOffset(2026, 10, 31, 0, 0, 0, TimeSpan.FromHours(-4));
        var to = from.AddDays(3);

        Assert.Equal(
            CronExpression.Parse(equivalent).GetOccurrences(from, to, TestTimeZones.Eastern),
            CronExpression.Parse(value).GetOccurrences(from, to, TestTimeZones.Eastern));
    }

    [Theory]
    [InlineData("*/5 * * * *")]
    [InlineData("0 9 * * MON-FRI")]
    [InlineData("@daily")]
    public void TryParseWhenExpressionIsValidThenReturnsExpression(string value)
    {
        Assert.True(CronExpression.TryParse(value, out var expression));
        Assert.Equal(value, expression.Expression);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("* * * *")]
    [InlineData("60 * * * *")]
    [InlineData("0 0 * * MO")]
    [InlineData("@reboot")]
    public void TryParseWhenExpressionIsInvalidThenReturnsFalse(string? value)
    {
        Assert.False(CronExpression.TryParse(value, out var expression));
        Assert.Null(expression);
    }

    [Fact]
    public void GetOccurrencesWhenRangeIsGivenThenIncludesFromAndExcludesTo()
    {
        var expression = CronExpression.Parse("*/15 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset[] expected = [from, from.AddMinutes(15), from.AddMinutes(30), from.AddMinutes(45)];

        var occurrences = expression.GetOccurrences(from, from.AddHours(1));

        Assert.Equal(expected, occurrences);
    }

    [Fact]
    public void GetOccurrencesWhenFromIsAfterToThenReturnsEmpty()
    {
        var expression = CronExpression.Parse("*/15 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 0, 0, TimeSpan.Zero);

        Assert.Empty(expression.GetOccurrences(from, from.AddHours(-1)));
    }

    [Fact]
    public void GetOccurrencesWithTimeZoneWhenTimeIsRepeatedThenReturnsBothPasses()
    {
        var expression = CronExpression.Parse("*/30 * * * *");
        var from = DateTimeOffset.Parse("2026-11-01T00:45:00-04:00", CultureInfo.InvariantCulture);
        var to = DateTimeOffset.Parse("2026-11-01T02:00:00-05:00", CultureInfo.InvariantCulture);
        string[] expected = ["2026-11-01T01:00:00-04:00", "2026-11-01T01:30:00-04:00", "2026-11-01T01:00:00-05:00", "2026-11-01T01:30:00-05:00"];

        var occurrences = expression.GetOccurrences(from, to, TestTimeZones.Eastern)
            .Select(static occurrence => occurrence.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));

        Assert.Equal(expected, occurrences);
    }

    [Fact]
    public void GetOccurrencesWithTimeZoneWhenRangeStartsAtSecondPassThenIncludesSecondPass()
    {
        var expression = CronExpression.Parse("*/30 * * * *");
        var from = DateTimeOffset.Parse("2019-12-31T21:00:00+08:00", CultureInfo.InvariantCulture);
        var to = DateTimeOffset.Parse("2019-12-31T22:30:00+08:00", CultureInfo.InvariantCulture);
        string[] expected = ["2019-12-31T21:00:00+08:00", "2019-12-31T21:30:00+08:00", "2019-12-31T22:00:00+08:00"];

        var occurrences = expression.GetOccurrences(from, to, TestTimeZones.StandardTimeBackward)
            .Select(static occurrence => occurrence.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));

        Assert.Equal(expected, occurrences);
    }

    [Fact]
    public void GetOccurrencesWithTimeZoneWhenTimeZoneIsNullThenThrowsArgumentNullException()
    {
        var expression = CronExpression.Parse("*/15 * * * *");

        Assert.Throws<ArgumentNullException>(() => expression.GetOccurrences(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1), null!));
    }

    [Theory]
    [InlineData("1-5/2 * * * *", "2026-04-26T10:03:30+00:00", "2026-04-26T10:05:00+00:00")]
    [InlineData("5/20 * * * *", "2026-04-26T10:06:00+00:00", "2026-04-26T10:25:00+00:00")]
    [InlineData("0010 * * * *", "2026-04-26T10:00:00+00:00", "2026-04-26T10:10:00+00:00")]
    [InlineData("0 0 * * */2", "2026-04-26T00:00:00+00:00", "2026-04-28T00:00:00+00:00")]
    public void GetNextOccurrenceWhenFieldUsesStepOrLeadingZeroThenReturnsMatchingTime(string value, string from, string expected)
    {
        var next = CronExpression.Parse(value).GetNextOccurrence(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenStepIsCombinedWithListThenMatchesEveryTerm()
    {
        var expression = CronExpression.Parse("*/20,5 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 1, 30, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 5, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingRangeThenMatchesOnlyRange()
    {
        var expression = CronExpression.Parse("10-12 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 12, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 11, 10, 0, TimeSpan.Zero), next);
    }

    [Theory]
    [InlineData(0, 59, 1)]
    [InlineData(1, 58, 2)]
    [InlineData(0, 59, 7)]
    [InlineData(10, 40, 7)]
    [InlineData(5, 59, 20)]
    [InlineData(28, 59, 31)]
    [InlineData(0, 59, 59)]
    [InlineData(0, 59, 64)]
    [InlineData(3, 59, Int32.MaxValue)]
    public void GetOccurrencesWhenStepIsUsedThenMatchesEveryStepInRange(int first, int last, int step)
    {
        var from = new DateTimeOffset(2026, 4, 26, 10, 0, 0, TimeSpan.Zero);
        var expected = Enumerable.Range(first, last - first + 1).Where(x => ((x - first) % step) == 0).Select(x => from.AddMinutes(x));

        var occurrences = CronExpression.Parse($"{first}-{last}/{step} * * * *").GetOccurrences(from, from.AddHours(1));

        Assert.Equal(expected, occurrences);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(59)]
    [InlineData(100)]
    public void GetOccurrencesWhenStepFollowsWildcardThenMatchesFullRange(int step)
    {
        var from = new DateTimeOffset(2026, 4, 26, 10, 0, 0, TimeSpan.Zero);
        var expected = CronExpression.Parse($"0-59/{step} * * * *").GetOccurrences(from, from.AddHours(1));

        var occurrences = CronExpression.Parse($"*/{step} * * * *").GetOccurrences(from, from.AddHours(1));

        Assert.Equal(expected, occurrences);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsThenReturnsNextMinute()
    {
        var expression = CronExpression.Parse("*/15 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 30, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 15, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndCurrentTimeHasSubMinutePartThenSkipsPastMinute()
    {
        var expression = CronExpression.Parse("*/1 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 30, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 8, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsThenReturnsNextSecond()
    {
        var expression = CronExpression.Parse("*/10 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 7, 10, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndTimeMatchesExactlyThenReturnsStrictlyLaterSecond()
    {
        var expression = CronExpression.Parse("*/1 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 2, 43, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 2, 43, 1, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndTimeHasFractionThenReturnsStrictlyLaterSecond()
    {
        var expression = CronExpression.Parse("*/1 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 2, 43, 0, 1, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 2, 43, 1, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenDayOfMonthAndDayOfWeekRestrictedThenMatchesEither()
    {
        var expression = CronExpression.Parse("0 12 15 * 1");
        var from = new DateTimeOffset(2026, 4, 13, 12, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 15, 12, 0, 0, TimeSpan.Zero), next);
    }

    [Theory]
    [InlineData("0 0 1,15 * 5", "2026-05-01T00:00:00+00:00", "2026-05-08T00:00:00+00:00")]
    [InlineData("0 0 1,15 * 5", "2026-05-29T00:00:00+00:00", "2026-06-01T00:00:00+00:00")]
    [InlineData("0 0 1 * 5", "2026-05-01T00:00:00+00:00", "2026-05-08T00:00:00+00:00")]
    [InlineData("0 0 1-31/2 * 1", "2026-04-27T00:00:00+00:00", "2026-04-29T00:00:00+00:00")]
    [InlineData("0 0 10,* * 1", "2026-04-27T00:00:00+00:00", "2026-04-28T00:00:00+00:00")]
    [InlineData("0 0 31 2 1", "2026-02-01T00:00:00+00:00", "2026-02-02T00:00:00+00:00")]
    [InlineData("0 0 0 1,15 * 5", "2026-05-01T00:00:00+00:00", "2026-05-08T00:00:00+00:00")]
    public void GetNextOccurrenceWhenDayFieldsDoNotStartWithWildcardThenMatchesEither(string value, string from, string expected)
    {
        var next = CronExpression.Parse(value).GetNextOccurrence(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), next);
    }

    [Theory]
    [InlineData("0 0 */1 * 1", "2026-04-27T00:00:00+00:00", "2026-05-04T00:00:00+00:00")]
    [InlineData("0 0 */2 * 1", "2026-04-27T00:00:00+00:00", "2026-05-11T00:00:00+00:00")]
    [InlineData("0 0 15 * */2", "2026-04-26T00:00:00+00:00", "2026-08-15T00:00:00+00:00")]
    [InlineData("0 0 *,10 * 1", "2026-04-27T00:00:00+00:00", "2026-05-04T00:00:00+00:00")]
    [InlineData("0 0 */100,1-7 * MON", "2026-05-04T00:00:00+00:00", "2026-06-01T00:00:00+00:00")]
    [InlineData("0 0 1-7 * */7", "2026-05-03T00:00:00+00:00", "2026-06-07T00:00:00+00:00")]
    [InlineData("5 */30 9 */2 * 1", "2026-04-28T10:15:30+00:00", "2026-05-11T09:00:05+00:00")]
    [InlineData("5 * * */2 * 1", "2026-04-28T10:15:30+00:00", "2026-05-11T00:00:05+00:00")]
    public void GetNextOccurrenceWhenDayFieldStartsWithWildcardThenMatchesBoth(string value, string from, string expected)
    {
        var next = CronExpression.Parse(value).GetNextOccurrence(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), next);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void GetOccurrencesWhenDaysAreRestrictedThenMatchesCalendar(int dayOfWeek)
    {
        var from = new DateTimeOffset(2028, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var to = from.AddYears(1);
        var days = Enumerable.Range(0, 366).Select(x => from.AddDays(x)).ToArray();

        Assert.Equal(days.Where(x => (int)x.DayOfWeek == dayOfWeek), CronExpression.Parse($"0 0 * * {dayOfWeek}").GetOccurrences(from, to));
        Assert.Equal(days.Where(x => ((x.Day % 2) == 1) && ((int)x.DayOfWeek == dayOfWeek)), CronExpression.Parse($"0 0 */2 * {dayOfWeek}").GetOccurrences(from, to));
        Assert.Equal(days.Where(x => (x.Day == 1) || (x.Day == 15) || ((int)x.DayOfWeek == dayOfWeek)), CronExpression.Parse($"0 0 1,15 * {dayOfWeek}").GetOccurrences(from, to));
    }

    [Theory]
    [InlineData("0 0 29 * *", "1,3,4,5,6,7,8,9,10,11,12")]
    [InlineData("0 0 30 * *", "1,3,4,5,6,7,8,9,10,11,12")]
    [InlineData("0 0 31 * *", "1,3,5,7,8,10,12")]
    [InlineData("0 0 0 31 * *", "1,3,5,7,8,10,12")]
    public void GetOccurrencesWhenDayIsNotInEveryMonthThenSkipsShortMonths(string value, string expected)
    {
        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var occurrences = CronExpression.Parse(value).GetOccurrences(from, from.AddYears(1));

        Assert.Equal(expected, String.Join(',', occurrences.Select(static x => x.Month)));
    }

    [Theory]
    [InlineData("0 0 29 2 *", "2096-03-01T00:00:00+00:00", "2104-02-29T00:00:00+00:00")]
    [InlineData("0 0 0 29 2 *", "2096-03-01T00:00:00+00:00", "2104-02-29T00:00:00+00:00")]
    [InlineData("0 0 29 2 */7", "2026-04-26T00:00:00+00:00", "2032-02-29T00:00:00+00:00")]
    [InlineData("0 0 29 2 */7", "2088-02-29T00:00:00+00:00", "2128-02-29T00:00:00+00:00")]
    public void GetNextOccurrenceWhenMatchIsYearsAwayThenReturnsMatch(string value, string from, string expected)
    {
        var next = CronExpression.Parse(value).GetNextOccurrence(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), next);
    }

    [Theory]
    [InlineData("0 0 31 2 *")]
    [InlineData("0 0 30,31 FEB *")]
    [InlineData("0 0 31 4,6,9,11 *")]
    [InlineData("0 0 31 2 */1")]
    [InlineData("0 0 0 31 2 *")]
    public void GetNextOccurrenceWhenDateDoesNotExistThenReturnsNull(string value)
    {
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        Assert.True(CronExpression.TryParse(value, out var expression));
        Assert.Null(expression.GetNextOccurrence(from));
        Assert.Null(expression.GetNextOccurrence(from, TestTimeZones.Tokyo));
        Assert.Null(expression.GetNextOccurrence(from, TestTimeZones.Eastern));
        Assert.Empty(expression.GetOccurrences(from, DateTimeOffset.MaxValue));
    }

    [Theory]
    [InlineData("* * * * *", "9999-12-31T23:59:00+00:00")]
    [InlineData("0 0 1 1 *", "9999-06-01T00:00:00+00:00")]
    [InlineData("0 0 31 12 *", "9999-12-31T00:00:00+00:00")]
    [InlineData("* * * * * *", "9999-12-31T23:59:59+00:00")]
    public void GetNextOccurrenceWhenCalendarEndsThenReturnsNull(string value, string from)
    {
        var next = CronExpression.Parse(value).GetNextOccurrence(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture));

        Assert.Null(next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAtEndOfMinuteThenAdvancesToNextMinute()
    {
        var expression = CronExpression.Parse("*/15 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 14, 59, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 15, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsThenPreservesOffset()
    {
        var expression = CronExpression.Parse("0 9 * * *");
        var from = new DateTimeOffset(2026, 4, 26, 8, 10, 0, TimeSpan.FromHours(9));

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 9, 0, 0, TimeSpan.FromHours(9)), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndCurrentTimeMatchesThenReturnsNextMatchingMinute()
    {
        var expression = CronExpression.Parse("*/1 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 8, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndTimeMatchesExactlyThenReturnsStrictlyLaterMinute()
    {
        var expression = CronExpression.Parse("*/1 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 2, 43, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 2, 44, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndTimeHasFractionThenReturnsStrictlyLaterMinute()
    {
        var expression = CronExpression.Parse("*/1 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 2, 43, 0, 1, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 2, 44, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndCurrentTimeMatchesAtHourBoundaryThenReturnsNextMatchingHour()
    {
        var expression = CronExpression.Parse("0 */1 * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 11, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndCurrentTimeMatchesAtDayBoundaryThenReturnsNextMatchingDay()
    {
        var expression = CronExpression.Parse("0 0 * * *");
        var from = new DateTimeOffset(2026, 4, 26, 0, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 27, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndCurrentTimeMatchesAtMonthBoundaryThenReturnsNextMatchingMonth()
    {
        var expression = CronExpression.Parse("0 0 1 * *");
        var from = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingFiveFieldsAndCurrentTimeMatchesAtYearBoundaryThenReturnsNextMatchingYear()
    {
        var expression = CronExpression.Parse("0 0 1 1 *");
        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAcrossMinuteBoundaryThenReturnsNextMatchingSecond()
    {
        var expression = CronExpression.Parse("*/10 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 59, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 8, 0, TimeSpan.Zero), next);
    }

    [Theory]
    [InlineData("1 20 14 * * *", "2026-11-18T14:19:31+09:00", "2026-11-18T14:20:01+09:00")]
    [InlineData("0 20 14 * * *", "2026-11-18T14:19:31+09:00", "2026-11-18T14:20:00+09:00")]
    [InlineData("1 20 * * * *", "2026-11-18T14:19:31+09:00", "2026-11-18T14:20:01+09:00")]
    [InlineData("1 20,40 * * * *", "2026-11-18T14:20:31+09:00", "2026-11-18T14:40:01+09:00")]
    [InlineData("1 0 15 * * *", "2026-11-18T14:59:31+09:00", "2026-11-18T15:00:01+09:00")]
    public void GetNextOccurrenceWhenUsingSixFieldsAndMinuteAdvancesThenStartsFromFirstSecond(string value, string from, string expected)
    {
        var next = CronExpression.Parse(value).GetNextOccurrence(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndCurrentTimeMatchesThenReturnsNextMatchingSecond()
    {
        var expression = CronExpression.Parse("*/1 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 7, 6, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndCurrentTimeMatchesAtMinuteBoundaryThenReturnsNextMatchingMinute()
    {
        var expression = CronExpression.Parse("0 */1 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 8, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndCurrentTimeMatchesAtHourBoundaryThenReturnsNextMatchingHour()
    {
        var expression = CronExpression.Parse("0 0 */1 * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 11, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndCurrentTimeMatchesAtDayBoundaryThenReturnsNextMatchingDay()
    {
        var expression = CronExpression.Parse("0 0 0 * * *");
        var from = new DateTimeOffset(2026, 4, 26, 0, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 27, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndCurrentTimeMatchesAtMonthBoundaryThenReturnsNextMatchingMonth()
    {
        var expression = CronExpression.Parse("0 0 0 1 * *");
        var from = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenUsingSixFieldsAndCurrentTimeMatchesAtYearBoundaryThenReturnsNextMatchingYear()
    {
        var expression = CronExpression.Parse("0 0 0 1 1 *");
        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void ParseWhenExpressionContainsExtraSpacesThenParsesSuccessfully()
    {
        var expression = CronExpression.Parse("  */10   *   *   *   *   * ");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 7, 10, TimeSpan.Zero), next);
    }

    [Fact]
    public void ParseWhenSecondStepExceedsRangeThenMatchesOnlyStartWithoutHanging()
    {
        var expression = CronExpression.Parse("58/2147483647 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 7, 58, TimeSpan.Zero), next);
    }

    [Fact]
    public void ParseWhenSecondWildcardStepExceedsRangeThenMatchesOnlyMinimumWithoutHanging()
    {
        var expression = CronExpression.Parse("*/2147483647 * * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 8, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void ParseWhenMinuteStepExceedsRangeThenMatchesOnlyStartWithoutHanging()
    {
        var expression = CronExpression.Parse("59/2147483647 * * * *");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 30, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 59, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void ParseWhenExpressionUsesTabAndNewlineSeparatorsThenParsesSuccessfully()
    {
        var expression = CronExpression.Parse("*/10\t*\t*\r\n* *\t*");
        var from = new DateTimeOffset(2026, 4, 26, 10, 7, 5, TimeSpan.Zero);

        var next = expression.GetNextOccurrence(from);

        Assert.Equal(new DateTimeOffset(2026, 4, 26, 10, 7, 10, TimeSpan.Zero), next);
    }

    [Fact]
    public void GetNextOccurrenceWhenDayOfWeekIsSevenThenTreatedAsSunday()
    {
        var expressionSeven = CronExpression.Parse("0 12 * * 7");
        var expressionZero = CronExpression.Parse("0 12 * * 0");
        var from = new DateTimeOffset(2026, 4, 13, 12, 0, 0, TimeSpan.Zero);

        var nextSeven = expressionSeven.GetNextOccurrence(from);
        var nextZero = expressionZero.GetNextOccurrence(from);

        Assert.Equal(nextZero, nextSeven);
        Assert.Equal(new DateTimeOffset(2026, 4, 19, 12, 0, 0, TimeSpan.Zero), nextSeven);
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneThenReturnsLocalTimeOfTimeZone()
    {
        AssertOccurrences(
            TestTimeZones.Tokyo,
            "0 3 * * *",
            "2026-11-17T17:00:00+00:00",
            "2026-11-18T03:00:00+09:00",
            "2026-11-19T03:00:00+09:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenUsingSixFieldsAndMinuteAdvancesThenStartsFromFirstSecond()
    {
        AssertOccurrences(
            TestTimeZones.Tokyo,
            "1 20 14 * * *",
            "2026-11-18T05:19:31+00:00",
            "2026-11-18T14:20:01+09:00",
            "2026-11-19T14:20:01+09:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenUsingSixFieldsAndMinuteAdvancesInDaylightSavingTimeZoneThenStartsFromFirstSecond()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "1 20 14 * * *",
            "2026-11-18T19:19:31+00:00",
            "2026-11-18T14:20:01-05:00",
            "2026-11-19T14:20:01-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenDaylightSavingTimeStartsThenKeepsLocalTime()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "0 3 * * *",
            "2026-03-07T03:00:00-05:00",
            "2026-03-08T03:00:00-04:00",
            "2026-03-09T03:00:00-04:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenDaylightSavingTimeEndsThenKeepsLocalTime()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "0 3 * * *",
            "2026-10-31T03:00:00-04:00",
            "2026-11-01T03:00:00-05:00",
            "2026-11-02T03:00:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenTimeIsSkippedThenOccursWhenClockJumps()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "30 2 * * *",
            "2026-03-07T03:00:00-05:00",
            "2026-03-08T03:00:00-04:00",
            "2026-03-09T02:30:00-04:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenFixedTimesAreSkippedThenOccursOnceWhenClockJumps()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "0,30 2 * * *",
            "2026-03-08T01:50:00-05:00",
            "2026-03-08T03:00:00-04:00",
            "2026-03-09T02:00:00-04:00");
    }

    [Theory]
    [InlineData("30 * * * *", "2026-03-08T01:30:00-05:00", "2026-03-08T03:30:00-04:00")]
    [InlineData("*/15 2 * * *", "2026-03-08T01:50:00-05:00", "2026-03-09T02:00:00-04:00")]
    [InlineData("* * * * *", "2026-03-08T01:59:00-05:00", "2026-03-08T03:00:00-04:00")]
    public void GetNextOccurrenceWithTimeZoneWhenWildcardTimeIsSkippedThenDoesNotOccurInSkippedTime(string expression, string from, string expected)
    {
        AssertOccurrences(TestTimeZones.Eastern, expression, from, expected);
    }

    [Theory]
    [InlineData("30 1 * * *")]
    [InlineData("0 30 1 * * *")]
    public void GetNextOccurrenceWithTimeZoneWhenFixedTimeIsRepeatedThenOccursOnlyInFirstPass(string expression)
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            expression,
            "2026-11-01T00:00:00-04:00",
            "2026-11-01T01:30:00-04:00",
            "2026-11-02T01:30:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenListTimeIsRepeatedThenOccursOnlyInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "0,30 1 * * *",
            "2026-11-01T00:00:00-04:00",
            "2026-11-01T01:00:00-04:00",
            "2026-11-01T01:30:00-04:00",
            "2026-11-02T01:00:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenMinuteStepIsRepeatedThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "*/30 * * * *",
            "2026-11-01T00:45:00-04:00",
            "2026-11-01T01:00:00-04:00",
            "2026-11-01T01:30:00-04:00",
            "2026-11-01T01:00:00-05:00",
            "2026-11-01T01:30:00-05:00",
            "2026-11-01T02:00:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenHourWildcardIsRepeatedThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "30 * * * *",
            "2026-11-01T00:45:00-04:00",
            "2026-11-01T01:30:00-04:00",
            "2026-11-01T01:30:00-05:00",
            "2026-11-01T02:30:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenMinuteWildcardWithSecondsIsRepeatedThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "0 */30 1 * * *",
            "2026-11-01T00:59:00-04:00",
            "2026-11-01T01:00:00-04:00",
            "2026-11-01T01:30:00-04:00",
            "2026-11-01T01:00:00-05:00",
            "2026-11-01T01:30:00-05:00",
            "2026-11-02T01:00:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenWildcardTimeIsRepeatedBeforeUnmatchedMonthsThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.Troll,
            "*/30 1 25 4-10 *",
            "2026-10-25T01:00:00+02:00",
            "2026-10-25T01:30:00+02:00",
            "2026-10-25T01:00:00+00:00",
            "2026-10-25T01:30:00+00:00",
            "2027-04-25T01:00:00+02:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenHourRangeIsRepeatedThenOccursOnlyInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "0 1-2 * * *",
            "2026-11-01T00:30:00-04:00",
            "2026-11-01T01:00:00-04:00",
            "2026-11-01T02:00:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenSecondStepIsRepeatedThenOccursOnlyInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "*/30 30 1 * * *",
            "2026-11-01T01:29:59-04:00",
            "2026-11-01T01:30:00-04:00",
            "2026-11-01T01:30:30-04:00",
            "2026-11-02T01:30:00-05:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenRepeatedTimeIsReachedFromStandardTimeThenOccursInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.Eastern,
            "30 1 1 11 *",
            "2026-01-15T00:00:00-05:00",
            "2026-11-01T01:30:00-04:00",
            "2027-11-01T01:30:00-04:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenDaylightSavingTimeIsDisabledThenUsesBaseOffset()
    {
        AssertOccurrences(
            TestTimeZones.EasternWithoutDaylightSavingTime,
            "0 3 * * *",
            "2026-07-01T00:00:00-05:00",
            "2026-07-01T03:00:00-05:00",
            "2026-07-02T03:00:00-05:00");
    }

    [Theory]
    [InlineData("30 1 * * *", "2026-11-02T01:30:00-05:00")]
    [InlineData("*/30 * * * *", "2026-11-01T01:30:00-05:00")]
    public void GetNextOccurrenceWithTimeZoneWhenStartingInSecondPassThenDoesNotReturnToFirstPass(string expression, string expected)
    {
        AssertOccurrences(TestTimeZones.Eastern, expression, "2026-11-01T01:15:00-05:00", expected);
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenDaylightSavingTimeSpansNewYearThenKeepsLocalTime()
    {
        AssertOccurrences(
            TestTimeZones.Sydney,
            "0 0 1 1,5,9 *",
            "2026-09-01T00:00:00+10:00",
            "2027-01-01T00:00:00+11:00",
            "2027-05-01T00:00:00+10:00",
            "2027-09-01T00:00:00+10:00",
            "2028-01-01T00:00:00+11:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenTimeIsSkippedInSouthernHemisphereThenOccursWhenClockJumps()
    {
        AssertOccurrences(
            TestTimeZones.Sydney,
            "30 2 * * *",
            "2026-10-03T03:00:00+10:00",
            "2026-10-04T03:00:00+11:00",
            "2026-10-05T02:30:00+11:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenFixedTimeIsRepeatedInSouthernHemisphereThenOccursOnlyInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.Sydney,
            "30 2 * * *",
            "2026-04-04T03:00:00+11:00",
            "2026-04-05T02:30:00+11:00",
            "2026-04-06T02:30:00+10:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenMinuteStepIsRepeatedInSouthernHemisphereThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.Sydney,
            "*/30 * * * *",
            "2026-04-05T01:45:00+11:00",
            "2026-04-05T02:00:00+11:00",
            "2026-04-05T02:30:00+11:00",
            "2026-04-05T02:00:00+10:00",
            "2026-04-05T02:30:00+10:00",
            "2026-04-05T03:00:00+10:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenHalfHourIsSkippedThenOccursWhenClockJumps()
    {
        AssertOccurrences(
            TestTimeZones.LordHowe,
            "15,45 2 * * *",
            "2026-10-03T03:00:00+10:30",
            "2026-10-04T02:30:00+11:00",
            "2026-10-04T02:45:00+11:00",
            "2026-10-05T02:15:00+11:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenMinuteStepIsSkippedForHalfHourThenDoesNotOccurInSkippedTime()
    {
        AssertOccurrences(
            TestTimeZones.LordHowe,
            "*/15 * * * *",
            "2026-10-04T01:30:00+10:30",
            "2026-10-04T01:45:00+10:30",
            "2026-10-04T02:30:00+11:00",
            "2026-10-04T02:45:00+11:00",
            "2026-10-04T03:00:00+11:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenFixedTimeIsRepeatedForHalfHourThenOccursOnlyInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.LordHowe,
            "15,45 1 * * *",
            "2026-04-05T00:00:00+11:00",
            "2026-04-05T01:15:00+11:00",
            "2026-04-05T01:45:00+11:00",
            "2026-04-06T01:15:00+10:30");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenMinuteStepIsRepeatedForHalfHourThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.LordHowe,
            "*/15 * * * *",
            "2026-04-05T01:15:00+11:00",
            "2026-04-05T01:30:00+11:00",
            "2026-04-05T01:45:00+11:00",
            "2026-04-05T01:30:00+10:30",
            "2026-04-05T01:45:00+10:30",
            "2026-04-05T02:00:00+10:30");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenStartingInLongSecondPassThenFixedTimeDoesNotOccurAgain()
    {
        AssertOccurrences(
            TestTimeZones.Troll,
            "45 2 * * *",
            "2026-10-25T01:15:00+00:00",
            "2026-10-26T02:45:00+00:00");
    }

    [Theory]
    [InlineData("0 0 * * *", "2019-12-31T00:00:00+08:00", "2020-01-02T00:00:00+11:00")]
    [InlineData("30 0 * * *", "2019-12-31T00:30:00+08:00", "2020-01-02T00:30:00+11:00")]
    public void GetNextOccurrenceWithTimeZoneWhenTimeIsSkippedByStandardTimeChangeThenOccursWhenClockJumps(string expression, string from, string following)
    {
        AssertOccurrences(TestTimeZones.StandardTimeForward, expression, from, "2020-01-01T03:00:00+11:00", following);
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenMinuteStepIsSkippedByStandardTimeChangeThenDoesNotOccurInSkippedTime()
    {
        AssertOccurrences(
            TestTimeZones.StandardTimeForward,
            "*/30 * * * *",
            "2019-12-31T23:00:00+08:00",
            "2019-12-31T23:30:00+08:00",
            "2020-01-01T03:00:00+11:00",
            "2020-01-01T03:30:00+11:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenFixedTimeIsRepeatedByStandardTimeChangeThenOccursOnlyInFirstPass()
    {
        AssertOccurrences(
            TestTimeZones.StandardTimeBackward,
            "30 23 * * *",
            "2019-12-31T00:00:00+11:00",
            "2019-12-31T23:30:00+11:00",
            "2020-01-01T23:30:00+08:00");
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenHourWildcardIsRepeatedByStandardTimeChangeThenOccursInBothPasses()
    {
        AssertOccurrences(
            TestTimeZones.StandardTimeBackward,
            "0 * * * *",
            "2019-12-31T22:30:00+11:00",
            "2019-12-31T23:00:00+11:00",
            "2019-12-31T21:00:00+08:00",
            "2019-12-31T22:00:00+08:00",
            "2019-12-31T23:00:00+08:00",
            "2020-01-01T00:00:00+08:00");
    }

    [Theory]
    [InlineData("* * * * *", true)]
    [InlineData("15 * * * *", true)]
    [InlineData("*/20 * * * *", true)]
    [InlineData("*/20 0-2,21 * * *", true)]
    [InlineData("0 0 * * *", false)]
    [InlineData("30 1 * * *", false)]
    [InlineData("15,45 2 * * *", false)]
    [InlineData("10,50 0-3,23 * * *", false)]
    public void GetOccurrencesWithTimeZoneWhenClockIsChangedThenMatchesSearchByMinute(string expression, bool occursInBothPasses)
    {
        (TimeZoneInfo TimeZone, string Date)[] changes =
        [
            (TestTimeZones.Eastern, "2026-03-07T00:00:00+00:00"),
            (TestTimeZones.Eastern, "2026-10-31T00:00:00+00:00"),
            (TestTimeZones.Sydney, "2026-04-04T00:00:00+00:00"),
            (TestTimeZones.Sydney, "2026-10-03T00:00:00+00:00"),
            (TestTimeZones.LordHowe, "2026-04-04T00:00:00+00:00"),
            (TestTimeZones.LordHowe, "2026-10-03T00:00:00+00:00"),
            (TestTimeZones.Troll, "2026-03-28T00:00:00+00:00"),
            (TestTimeZones.Troll, "2026-10-24T00:00:00+00:00"),
            (TestTimeZones.StandardTimeForward, "2019-12-31T00:00:00+00:00"),
            (TestTimeZones.StandardTimeBackward, "2019-12-31T00:00:00+00:00"),
            (TestTimeZones.DateLineMoved, "2019-12-31T00:00:00+00:00")
        ];

        var cron = CronExpression.Parse(expression);
        foreach (var (timeZone, date) in changes)
        {
            var changedAt = FindClockChange(DateTimeOffset.Parse(date, CultureInfo.InvariantCulture), timeZone);
            var to = changedAt.AddDays(4);
            var occurrences = SearchOccurrencesByMinute(cron, changedAt.AddDays(-1), to, timeZone, occursInBothPasses);
            for (var minutes = -240; minutes <= 0; minutes++)
            {
                var from = changedAt.AddMinutes(minutes);
                var expected = occurrences.Where(x => x >= from).Take(3);
                var actual = cron.GetOccurrences(from, to, timeZone).Take(3);
                Assert.Equal(
                    $"{timeZone.Id} {from:O}: {String.Join(", ", expected.Select(static x => x.ToString("O", CultureInfo.InvariantCulture)))}",
                    $"{timeZone.Id} {from:O}: {String.Join(", ", actual.Select(static x => x.ToString("O", CultureInfo.InvariantCulture)))}");
            }
        }
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenStartingFromMinValueThenReturnsLaterTime()
    {
        var expression = CronExpression.Parse("* * * * *");

        var next = expression.GetNextOccurrence(DateTimeOffset.MinValue, TestTimeZones.Eastern);

        Assert.True(next > DateTimeOffset.MinValue);
    }

    [Fact]
    public void GetNextOccurrenceWithTimeZoneWhenTimeZoneIsNullThenThrowsArgumentNullException()
    {
        var expression = CronExpression.Parse("0 3 * * *");

        Assert.Throws<ArgumentNullException>(() => expression.GetNextOccurrence(DateTimeOffset.UnixEpoch, null!));
    }

    private static DateTimeOffset FindClockChange(DateTimeOffset from, TimeZoneInfo timeZone)
    {
        var offset = timeZone.GetUtcOffset(from);
        while (timeZone.GetUtcOffset(from) == offset)
        {
            from = from.AddMinutes(1);
        }

        return from;
    }

    private static List<DateTimeOffset> SearchOccurrencesByMinute(CronExpression expression, DateTimeOffset from, DateTimeOffset to, TimeZoneInfo timeZone, bool occursInBothPasses)
    {
        var occurrences = new List<DateTimeOffset>();
        var latest = TimeZoneInfo.ConvertTime(from, timeZone).DateTime;
        for (var time = from.AddMinutes(1); time < to; time = time.AddMinutes(1))
        {
            var local = TimeZoneInfo.ConvertTime(time, timeZone);
            var start = occursInBothPasses ? local.DateTime.AddMinutes(-1) : latest;
            if (expression.GetNextOccurrence(new DateTimeOffset(start, TimeSpan.Zero))?.DateTime <= local.DateTime)
            {
                occurrences.Add(local);
            }

            if (local.DateTime > latest)
            {
                latest = local.DateTime;
            }
        }

        return occurrences;
    }

    private static void AssertSameOccurrences(CronExpression expected, CronExpression actual)
    {
        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var to = from.AddYears(2);

        Assert.Equal(expected.GetOccurrences(from, to), actual.GetOccurrences(from, to));
    }

    private static void AssertOccurrences(TimeZoneInfo timeZone, string expression, string from, params string[] expected)
    {
        var cron = CronExpression.Parse(expression);
        var current = DateTimeOffset.Parse(from, CultureInfo.InvariantCulture);
        var actual = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var next = cron.GetNextOccurrence(current, timeZone);
            Assert.NotNull(next);
            current = next.Value;
            actual.Add(current.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
        }

        Assert.Equal(expected, actual);
    }
}
