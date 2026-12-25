namespace Mofucat.JobScheduler;

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

public sealed class CronExpression
{
    // day-of-month is restricted by a non-wildcard value
    private const byte DayOfMonthRestricted = 0x1;
    // day-of-week is restricted by a non-wildcard value
    private const byte DayOfWeekRestricted = 0x2;
    private const byte TimeWildcard = 0x4;
    private const byte DayWildcard = 0x8;

    private const int EndYear = 10000;

    private const long MinTransitionInterval = 6 * TimeSpan.TicksPerDay;
    private const long MinReturnInterval = 31 * TimeSpan.TicksPerDay;

    private const ulong Days1To29 = (1UL << 30) - 1;
    private const ulong MonthsWithDay30 = 0b1_1111_1111_1010;
    private const ulong MonthsWithDay31 = 0b1_0101_1010_1010;
    private const ulong WeeklyRepeat = 0x8_1020_4081;

    private const uint AllHours = 0xFF_FFFF;
    private const uint AllDaysOfMonth = 0xFFFF_FFFE;
    private const ushort AllMonths = 0x1FFE;
    private const byte AllDaysOfWeek = 0x7F;

    private const ulong OutOfRange = 1UL << 63;

    private static CronExpression? yearly;
    private static CronExpression? annually;
    private static CronExpression? monthly;
    private static CronExpression? weekly;
    private static CronExpression? daily;
    private static CronExpression? midnight;
    private static CronExpression? hourly;

    // Days per month table
    private static ReadOnlySpan<byte> DaysInMonthTable => [0, 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
    // Helper table used by the day-of-week calculation
    private static ReadOnlySpan<byte> DayOfWeekTable => [0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4];

    // Includes seconds
    private readonly bool includesSeconds;

    // Bitmasks for matching candidates
    private readonly ulong secondsMask;
    private readonly ulong minutesMask;
    private readonly uint hoursMask;
    private readonly uint daysOfMonthMask;
    private readonly ushort monthsMask;
    private readonly byte daysOfWeekMask;

    // Flags
    private readonly byte flags;

    public string Expression { get; }

    //--------------------------------------------------------------------------------
    // Constructor
    //--------------------------------------------------------------------------------

    private CronExpression(
        string expression,
        bool includesSeconds,
        ulong secondsMask,
        ulong minutesMask,
        uint hoursMask,
        uint daysOfMonthMask,
        ushort monthsMask,
        byte daysOfWeekMask,
        byte flags)
    {
        Expression = expression;
        this.includesSeconds = includesSeconds;
        this.secondsMask = secondsMask;
        this.minutesMask = minutesMask;
        this.hoursMask = hoursMask;
        this.daysOfMonthMask = daysOfMonthMask;
        this.monthsMask = monthsMask;
        this.daysOfWeekMask = daysOfWeekMask;
        this.flags = flags;
    }

    //--------------------------------------------------------------------------------
    // Parse
    //--------------------------------------------------------------------------------

    public static CronExpression Parse(string expression) =>
        ParseCore(expression, out var failure) ?? throw CreateFormatException(expression, failure);

    public static bool TryParse([NotNullWhen(true)] string? expression, [NotNullWhen(true)] out CronExpression? result)
    {
        result = expression is null ? null : ParseCore(expression, out _);
        return result is not null;
    }

    private static CronExpression? ParseCore(string expression, out ParseFailure failure)
    {
        failure = default;
        var span = expression.AsSpan();
        ref var head = ref MemoryMarshal.GetReference(span);
        var end = span.Length;
        while ((end > 0) && IsSeparator(Unsafe.Add(ref head, end - 1)))
        {
            end--;
        }

        if (end == 0)
        {
            return null;
        }

        while (IsSeparator(head))
        {
            head = ref Unsafe.Add(ref head, 1);
            end--;
        }

        if (head == '@')
        {
            return ParseMacro(expression, ref head, end, out failure);
        }

        if (!SplitLastField(ref head, ref end, out var dayOfWeek) ||
            !SplitLastField(ref head, ref end, out var month) ||
            !SplitLastField(ref head, ref end, out var dayOfMonth) ||
            !SplitLastField(ref head, ref end, out var hour))
        {
            return null;
        }

        var second = default((int Start, int Length));
        var includesSeconds = SplitLastField(ref head, ref end, out var minute);
        if (includesSeconds && SplitLastField(ref head, ref end, out second))
        {
            return null;
        }

        var flags = 0;
        var seconds = 1UL;
        if ((includesSeconds && !ParseField(ref head, second, 0, 59, FieldKind.Second, 0, 0, out seconds, ref flags, ref failure)) ||
            !ParseField(ref head, minute, 0, 59, FieldKind.Minute, TimeWildcard, 0, out var minutes, ref flags, ref failure) ||
            !ParseField(ref head, hour, 0, 23, FieldKind.Hour, TimeWildcard, 0, out var hours, ref flags, ref failure) ||
            !ParseField(ref head, dayOfMonth, 1, 31, FieldKind.DayOfMonth, DayWildcard, DayOfMonthRestricted, out var daysOfMonth, ref flags, ref failure) ||
            !ParseField(ref head, month, 1, 12, FieldKind.Month, 0, 0, out var months, ref flags, ref failure) ||
            !ParseField(ref head, dayOfWeek, 0, 7, FieldKind.DayOfWeek, DayWildcard, DayOfWeekRestricted, out var daysOfWeek, ref flags, ref failure))
        {
            return null;
        }

        if (((daysOfMonth & Days1To29) == 0) && ((flags & (DayWildcard | DayOfWeekRestricted)) != DayOfWeekRestricted))
        {
            months &= (daysOfMonth & (1UL << 30)) != 0 ? MonthsWithDay30 : MonthsWithDay31;
        }

        return new CronExpression(
            expression,
            includesSeconds,
            seconds,
            minutes,
            (uint)hours,
            (uint)daysOfMonth,
            (ushort)months,
            (byte)((daysOfWeek | (daysOfWeek >> 7)) & AllDaysOfWeek),
            (byte)flags);
    }

    private static CronExpression? ParseMacro(string expression, ref char head, int length, out ParseFailure failure)
    {
        failure = new ParseFailure(FieldKind.Macro, default, false, 0, 0);
        return MemoryMarshal.CreateReadOnlySpan(ref head, length) switch
        {
            "@yearly" => GetMacro(ref yearly, expression, length, 1U, 1U << 1, 1 << 1, AllDaysOfWeek, DayWildcard | DayOfMonthRestricted),
            "@annually" => GetMacro(ref annually, expression, length, 1U, 1U << 1, 1 << 1, AllDaysOfWeek, DayWildcard | DayOfMonthRestricted),
            "@monthly" => GetMacro(ref monthly, expression, length, 1U, 1U << 1, AllMonths, AllDaysOfWeek, DayWildcard | DayOfMonthRestricted),
            "@weekly" => GetMacro(ref weekly, expression, length, 1U, AllDaysOfMonth, AllMonths, 1, DayWildcard | DayOfWeekRestricted),
            "@daily" => GetMacro(ref daily, expression, length, 1U, AllDaysOfMonth, AllMonths, AllDaysOfWeek, DayWildcard),
            "@midnight" => GetMacro(ref midnight, expression, length, 1U, AllDaysOfMonth, AllMonths, AllDaysOfWeek, DayWildcard),
            "@hourly" => GetMacro(ref hourly, expression, length, AllHours, AllDaysOfMonth, AllMonths, AllDaysOfWeek, DayWildcard | TimeWildcard),
            _ => null
        };
    }

    private static CronExpression GetMacro(ref CronExpression? macro, string expression, int length, uint hoursMask, uint daysOfMonthMask, ushort monthsMask, byte daysOfWeekMask, byte flags)
    {
        if (length != expression.Length)
        {
            return new CronExpression(expression, false, 1UL, 1UL, hoursMask, daysOfMonthMask, monthsMask, daysOfWeekMask, flags);
        }

        return macro ??= new CronExpression(expression, false, 1UL, 1UL, hoursMask, daysOfMonthMask, monthsMask, daysOfWeekMask, flags);
    }

    private static FormatException CreateFormatException(string expression, ParseFailure failure) =>
        failure.Kind switch
        {
            FieldKind.None => new FormatException($"Cron expression must have 5 or 6 fields. expression=[{expression}]"),
            FieldKind.Macro => new FormatException($"Unsupported macro. expression=[{expression}]"),
            FieldKind.Second => CreateFieldFormatException(expression, failure, "second"),
            FieldKind.Minute => CreateFieldFormatException(expression, failure, "minute"),
            FieldKind.Hour => CreateFieldFormatException(expression, failure, "hour"),
            FieldKind.DayOfMonth => CreateFieldFormatException(expression, failure, "day-of-month"),
            FieldKind.Month => CreateFieldFormatException(expression, failure, "month"),
            _ => CreateFieldFormatException(expression, failure, "day-of-week")
        };

    private static FormatException CreateFieldFormatException(string expression, ParseFailure failure, string name)
    {
        var field = expression.AsSpan().TrimStart().Slice(failure.Field.Start, failure.Field.Length);
        return new FormatException(failure.IsOutOfRange
            ? $"Value out of range in field. min=[{failure.Min}], max=[{failure.Max}], name=[{name}], field=[{field}]"
            : $"Invalid field. name=[{name}], field=[{field}]");
    }

    //--------------------------------------------------------------------------------
    // Next
    //--------------------------------------------------------------------------------

    public DateTimeOffset? GetNextOccurrence(DateTimeOffset from) =>
        includesSeconds ? GetNextOccurrenceWithSeconds(from) : GetNextOccurrenceWithoutSeconds(from);

    public DateTimeOffset? GetNextOccurrence(DateTimeOffset from, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        if (!timeZone.SupportsDaylightSavingTime)
        {
            return GetNextOccurrence(from.ToOffset(timeZone.BaseUtcOffset));
        }

        var local = TimeZoneInfo.ConvertTime(from, timeZone);
        if (GetNextOccurrence(local) is not { } candidate)
        {
            return null;
        }

        if (timeZone.GetUtcOffset(candidate) == local.Offset)
        {
            var wildcard = (flags & TimeWildcard) != 0;
            var interval = candidate.UtcTicks - local.UtcTicks;
            if ((interval <= MinTransitionInterval) && (wildcard || (interval >= TimeSpan.TicksPerDay)))
            {
                return candidate;
            }

            if (!timeZone.IsAmbiguousTime(candidate.DateTime) &&
                (!wildcard || (interval <= MinReturnInterval) || (timeZone.GetUtcOffset(MoveUtc(local, TimeSpan.TicksPerDay)) == local.Offset)))
            {
                return candidate;
            }
        }

        return GetNextOccurrenceAroundTransition(local, candidate, timeZone);
    }

    public IEnumerable<DateTimeOffset> GetOccurrences(DateTimeOffset from, DateTimeOffset to)
    {
        var next = GetNextOccurrence(MoveBack(from));
        while ((next is { } value) && (value < to))
        {
            yield return value;
            next = GetNextOccurrence(value);
        }
    }

    public IEnumerable<DateTimeOffset> GetOccurrences(DateTimeOffset from, DateTimeOffset to, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        return GetOccurrencesInTimeZone(from, to, timeZone);
    }

    private IEnumerable<DateTimeOffset> GetOccurrencesInTimeZone(DateTimeOffset from, DateTimeOffset to, TimeZoneInfo timeZone)
    {
        var next = GetNextOccurrence(MoveBack(from), timeZone);
        while ((next is { } value) && (value < to))
        {
            yield return value;
            next = GetNextOccurrence(value, timeZone);
        }
    }

    private static DateTimeOffset MoveBack(DateTimeOffset from) => from == DateTimeOffset.MinValue ? from : from.AddTicks(-1);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private DateTimeOffset? GetNextOccurrenceAroundTransition(DateTimeOffset from, DateTimeOffset candidate, TimeZoneInfo timeZone)
    {
        var wildcard = (flags & TimeWildcard) != 0;
        if (wildcard)
        {
            var delta = from.Offset - timeZone.GetUtcOffset(MoveUtc(from, TimeSpan.TicksPerDay));
            if ((delta > TimeSpan.Zero) && (timeZone.GetUtcOffset(from + delta) != from.Offset))
            {
                if (GetNextOccurrence(FindTransition(from, from + delta, timeZone).AddTicks(-1)) is not { } repeated)
                {
                    return null;
                }

                candidate = repeated;
            }
        }

        while (true)
        {
            var before = timeZone.GetUtcOffset(MoveUtc(candidate, -TimeSpan.TicksPerDay));
            var first = new DateTimeOffset(candidate.DateTime, before);
            var after = timeZone.GetUtcOffset(first);
            DateTimeOffset start;
            if (after == before)
            {
                if (first > from)
                {
                    return first;
                }

                if (wildcard)
                {
                    return candidate;
                }

                var transition = FindTransition(first, candidate, timeZone);
                start = transition + (before - transition.Offset);
            }
            else
            {
                var second = new DateTimeOffset(candidate.DateTime, after);
                if ((after < before) || (timeZone.GetUtcOffset(second) == after))
                {
                    return second;
                }

                start = FindTransition(second, first, timeZone);
                if (!wildcard)
                {
                    return start;
                }
            }

            if (GetNextOccurrence(start.AddTicks(-1)) is not { } next)
            {
                return null;
            }

            candidate = next;
        }
    }

    private DateTimeOffset? GetNextOccurrenceWithoutSeconds(DateTimeOffset from)
    {
        var year = from.Year;
        var month = from.Month;
        var day = from.Day;
        var hour = from.Hour;
        var minute = from.Minute + 1;
        var offset = from.Offset;

        if (minute > 59)
        {
            minute = 0;
            hour++;
        }

        if (hour > 23)
        {
            hour = 0;
            day++;
            AdjustDay(ref year, ref month, ref day);
        }

        while (year < EndYear)
        {
            // Reset the lower components and advance to the next matching month
            if ((monthsMask & (1 << month)) == 0)
            {
                if (!AdvanceToNextMonth(ref year, ref month))
                {
                    break;
                }

                day = 1;
                hour = 0;
                minute = 0;
                continue;
            }

            if (!IsDayMatch(year, month, day))
            {
                // If the day does not match, move to the next matching day or to the first day of the next month
                hour = 0;
                minute = 0;
                if (!AdvanceToNextDay(ref year, ref month, ref day))
                {
                    continue;
                }
            }

            var nextHour = FindNextBit(hoursMask, hour, 23);
            if (nextHour < 0)
            {
                // If no matching hour exists on this day, advance to the next day
                day++;
                hour = 0;
                minute = 0;
                AdjustDay(ref year, ref month, ref day);
                continue;
            }

            if (nextHour != hour)
            {
                // When the hour changes, reset lower-order components and search again
                hour = nextHour;
                minute = 0;
            }

            var nextMinute = FindNextBit(minutesMask, minute, 59);
            if (nextMinute < 0)
            {
                // If no matching minute exists within the current hour, advance to the next hour
                hour++;
                minute = 0;
                if (hour > 23)
                {
                    day++;
                    hour = 0;
                    AdjustDay(ref year, ref month, ref day);
                }

                continue;
            }

            minute = nextMinute;

            return new DateTimeOffset(year, month, day, hour, minute, 0, offset);
        }

        return null;
    }

    private DateTimeOffset? GetNextOccurrenceWithSeconds(DateTimeOffset from)
    {
        var year = from.Year;
        var month = from.Month;
        var day = from.Day;
        var hour = from.Hour;
        var minute = from.Minute;
        var second = from.Second + 1;

        if (second > 59)
        {
            second = 0;
            minute++;
        }

        if (minute > 59)
        {
            minute = 0;
            hour++;
        }

        if (hour > 23)
        {
            hour = 0;
            day++;
            AdjustDay(ref year, ref month, ref day);
        }

        var offset = from.Offset;
        while (year < EndYear)
        {
            if ((monthsMask & (1 << month)) == 0)
            {
                if (!AdvanceToNextMonth(ref year, ref month))
                {
                    break;
                }

                day = 1;
                hour = 0;
                minute = 0;
                second = 0;
                continue;
            }

            if (!IsDayMatch(year, month, day))
            {
                hour = 0;
                minute = 0;
                second = 0;
                if (!AdvanceToNextDay(ref year, ref month, ref day))
                {
                    continue;
                }
            }

            var nextHour = FindNextBit(hoursMask, hour, 23);
            if (nextHour < 0)
            {
                day++;
                hour = 0;
                minute = 0;
                second = 0;
                AdjustDay(ref year, ref month, ref day);
                continue;
            }

            if (nextHour != hour)
            {
                hour = nextHour;
                minute = 0;
                second = 0;
            }

            var nextMinute = FindNextBit(minutesMask, minute, 59);
            if (nextMinute < 0)
            {
                hour++;
                minute = 0;
                second = 0;
                if (hour > 23)
                {
                    day++;
                    hour = 0;
                    AdjustDay(ref year, ref month, ref day);
                }

                continue;
            }

            if (nextMinute != minute)
            {
                minute = nextMinute;
                second = 0;
            }

            var nextSecond = FindNextBit(secondsMask, second, 59);
            if (nextSecond < 0)
            {
                minute++;
                second = 0;
                if (minute > 59)
                {
                    minute = 0;
                    hour++;
                    if (hour > 23)
                    {
                        hour = 0;
                        day++;
                        AdjustDay(ref year, ref month, ref day);
                    }
                }

                continue;
            }

            second = nextSecond;

            return new DateTimeOffset(year, month, day, hour, minute, second, offset);
        }

        return null;
    }

    //--------------------------------------------------------------------------------
    // Parse helper
    //--------------------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSeparator(char c) =>
        c <= ' ' ? (c == ' ') || ((uint)(c - '\t') <= ('\r' - '\t')) : (c > '\u007F') && IsUnicodeSeparator(c);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsUnicodeSeparator(char c) =>
        c is '\u0085' or '\u00A0' or '\u1680' or (>= '\u2000' and <= '\u200A') or '\u2028' or '\u2029' or '\u202F' or '\u205F' or '\u3000';

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SplitLastField(ref char head, ref int end, out (int Start, int Length) field)
    {
        var start = end - 1;
        while ((start > 0) && !IsSeparator(Unsafe.Add(ref head, start - 1)))
        {
            start--;
        }

        field = (start, end - start);
        if (start == 0)
        {
            return false;
        }

        do
        {
            start--;
        }
        while (IsSeparator(Unsafe.Add(ref head, start - 1)));

        end = start;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool ParseField(ref char head, (int Start, int Length) field, int min, int max, FieldKind kind, int wildcardFlag, int restrictedFlag, out ulong mask, ref int flags, ref ParseFailure failure)
    {
        ref var first = ref Unsafe.Add(ref head, field.Start);
        if (first == '*')
        {
            flags |= wildcardFlag;
            if (field.Length == 1)
            {
                mask = BuildMask(min, max, 1);
                return true;
            }

            flags |= restrictedFlag;
            if ((field.Length is 3 or 4) && (Unsafe.Add(ref first, 1) == '/'))
            {
                var step = ParseShortNumber(ref Unsafe.Add(ref first, 2), field.Length - 2);
                if (step > 0)
                {
                    mask = BuildMask(min, max, step);
                    return true;
                }
            }
        }
        else
        {
            flags |= restrictedFlag;
            if (field.Length <= 2)
            {
                var value = ParseShortNumber(ref first, field.Length);
                if ((value >= min) && (value <= max))
                {
                    mask = 1UL << value;
                    return true;
                }
            }
        }

        mask = ParseItems(ref first, field.Length, min, max, kind);
        if (mask is > 0 and < OutOfRange)
        {
            return true;
        }

        failure = new ParseFailure(kind, field, mask != 0, min, max);
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ParseShortNumber(ref char field, int length)
    {
        var value = field - '0';
        if ((uint)value > 9)
        {
            return -1;
        }

        if (length == 1)
        {
            return value;
        }

        var ones = Unsafe.Add(ref field, 1) - '0';
        return (uint)ones > 9 ? -1 : (value * 10) + ones;
    }

    private static ulong ParseItems(ref char field, int length, int min, int max, FieldKind kind)
    {
        var mask = 0UL;
        var index = 0;
        while (true)
        {
            var first = min;
            var last = max;
            if (Unsafe.Add(ref field, index) == '*')
            {
                index++;
            }
            else
            {
                var value = ParseValue(ref field, ref index, length, kind);
                if ((value < min) || (value > max))
                {
                    return value < 0 ? 0 : OutOfRange;
                }

                first = (int)value;
                if (index == length)
                {
                    return mask | (1UL << first);
                }

                if (Unsafe.Add(ref field, index) == '-')
                {
                    index++;
                    value = ParseValue(ref field, ref index, length, kind);
                    if ((value < first) || (value > max))
                    {
                        return value < 0 ? 0 : OutOfRange;
                    }

                    last = (int)value;
                }
                else if (Unsafe.Add(ref field, index) != '/')
                {
                    last = first;
                }
            }

            var step = 1;
            if ((index < length) && (Unsafe.Add(ref field, index) == '/'))
            {
                index++;
                var value = ParseValue(ref field, ref index, length, FieldKind.None);
                if ((value <= 0) || (value > Int32.MaxValue))
                {
                    return 0;
                }

                step = (int)value;
            }

            mask |= BuildMask(first, last, step);
            if (index == length)
            {
                return mask;
            }

            if ((Unsafe.Add(ref field, index) != ',') || (++index == length))
            {
                return 0;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long ParseValue(ref char field, ref int index, int length, FieldKind kind)
    {
        var start = index;
        var value = 0L;
        while (index < length)
        {
            var digit = Unsafe.Add(ref field, index) - '0';
            if ((uint)digit > 9)
            {
                break;
            }

            if (value <= Int32.MaxValue)
            {
                value = (value * 10) + digit;
            }

            index++;
        }

        if (index == start)
        {
            value = ParseName(ref Unsafe.Add(ref field, index), length - index, kind);
            index += 3;
        }

        return value;
    }

    private static int ParseName(ref char name, int length, FieldKind kind)
    {
        if ((kind is not (FieldKind.Month or FieldKind.DayOfWeek)) ||
            (length < 3) ||
            !Char.IsAsciiLetter(name) ||
            !Char.IsAsciiLetter(Unsafe.Add(ref name, 1)) ||
            !Char.IsAsciiLetter(Unsafe.Add(ref name, 2)) ||
            ((length > 3) && Char.IsAsciiLetter(Unsafe.Add(ref name, 3))))
        {
            return -1;
        }

        var key = ((name | 0x20) << 16) | ((Unsafe.Add(ref name, 1) | 0x20) << 8) | (Unsafe.Add(ref name, 2) | 0x20);
        return kind == FieldKind.Month ? GetMonth(key) : GetDayOfWeek(key);
    }

    private static int GetMonth(int key) =>
        key switch
        {
            ('j' << 16) | ('a' << 8) | 'n' => 1,
            ('f' << 16) | ('e' << 8) | 'b' => 2,
            ('m' << 16) | ('a' << 8) | 'r' => 3,
            ('a' << 16) | ('p' << 8) | 'r' => 4,
            ('m' << 16) | ('a' << 8) | 'y' => 5,
            ('j' << 16) | ('u' << 8) | 'n' => 6,
            ('j' << 16) | ('u' << 8) | 'l' => 7,
            ('a' << 16) | ('u' << 8) | 'g' => 8,
            ('s' << 16) | ('e' << 8) | 'p' => 9,
            ('o' << 16) | ('c' << 8) | 't' => 10,
            ('n' << 16) | ('o' << 8) | 'v' => 11,
            ('d' << 16) | ('e' << 8) | 'c' => 12,
            _ => -1
        };

    private static int GetDayOfWeek(int key) =>
        key switch
        {
            ('s' << 16) | ('u' << 8) | 'n' => 0,
            ('m' << 16) | ('o' << 8) | 'n' => 1,
            ('t' << 16) | ('u' << 8) | 'e' => 2,
            ('w' << 16) | ('e' << 8) | 'd' => 3,
            ('t' << 16) | ('h' << 8) | 'u' => 4,
            ('f' << 16) | ('r' << 8) | 'i' => 5,
            ('s' << 16) | ('a' << 8) | 't' => 6,
            _ => -1
        };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong BuildMask(int start, int end, int step)
    {
        var range = (UInt64.MaxValue >> (63 - end)) & (UInt64.MaxValue << start);
        if (step == 1)
        {
            return range;
        }

        var result = 1UL << start;
        while (step < 64)
        {
            result |= result << step;
            step <<= 1;
        }

        return result & range;
    }

    //--------------------------------------------------------------------------------
    // Date helper
    //--------------------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int DaysInMonth(int year, int month)
    {
        // Use the lookup table for regular months and apply leap-year correction for February
        var days = Unsafe.Add(ref MemoryMarshal.GetReference(DaysInMonthTable), month);
        if ((month == 2) && IsLeapYear(year))
        {
            days = 29;
        }

        return days;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsLeapYear(int year) =>
        ((year & 3) == 0) && (((year % 25) != 0) || ((year & 15) == 0));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsDayMatch(int year, int month, int day)
    {
        // If there are no day restrictions, every day matches
        var localFlags = flags;
        if ((localFlags & (DayOfMonthRestricted | DayOfWeekRestricted)) == 0)
        {
            return true;
        }

        var dayOfMonthMatched = (daysOfMonthMask & (1U << day)) != 0;
        if ((localFlags & DayOfWeekRestricted) == 0)
        {
            return dayOfMonthMatched;
        }

        // When both are restricted, cron semantics treat them as an OR condition unless either field starts with a wildcard
        if (dayOfMonthMatched != ((localFlags & DayWildcard) != 0))
        {
            return dayOfMonthMatched;
        }

        return (daysOfWeekMask & (1 << CalcDayOfWeek(year, month, day))) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool AdvanceToNextDay(ref int year, ref int month, ref int day)
    {
        var mask = daysOfMonthMask;
        if ((flags & DayOfWeekRestricted) != 0)
        {
            var weekMask = (uint)(((daysOfWeekMask * WeeklyRepeat) >> CalcDayOfWeek(year, month, 1)) << 1);
            mask = (flags & DayWildcard) != 0 ? mask & weekMask : mask | weekMask;
        }

        day = FindNextBit(mask, day, DaysInMonth(year, month));
        if (day > 0)
        {
            return true;
        }

        day = 1;
        month++;
        if (month > 12)
        {
            month = 1;
            year++;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CalcDayOfWeek(int year, int month, int day)
    {
        // Simple day-of-week calculation that treats January and February as months 13 and 14 of the previous year
        if (month < 3)
        {
            year--;
        }

        var monthOffset = Unsafe.Add(ref MemoryMarshal.GetReference(DayOfWeekTable), month - 1);
        var y = (uint)year;
        return (int)((y + (y / 4) - (y / 100) + (y / 400) + monthOffset + (uint)day) % 7);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool AdvanceToNextMonth(ref int year, ref int month)
    {
        // Prefer the next matching month within the same year
        var nextMonth = FindNextBit(monthsMask, month + 1, 12);
        if (nextMonth >= 0)
        {
            month = nextMonth;
            return true;
        }

        // If no candidate exists in the current year, move to the next year and find the first matching month
        year++;
        if (year >= EndYear)
        {
            return false;
        }

        nextMonth = FindNextBit(monthsMask, 1, 12);
        if (nextMonth < 0)
        {
            return false;
        }

        month = nextMonth;
        return true;
    }

    private static DateTimeOffset FindTransition(DateTimeOffset start, DateTimeOffset end, TimeZoneInfo timeZone)
    {
        var offset = timeZone.GetUtcOffset(start);
        var low = start.UtcTicks / TimeSpan.TicksPerMinute;
        var high = (end.UtcTicks / TimeSpan.TicksPerMinute) + 1;
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            if (timeZone.GetUtcOffset(new DateTimeOffset(middle * TimeSpan.TicksPerMinute, TimeSpan.Zero)) == offset)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return TimeZoneInfo.ConvertTime(new DateTimeOffset(high * TimeSpan.TicksPerMinute, TimeSpan.Zero), timeZone);
    }

    private static DateTimeOffset MoveUtc(DateTimeOffset time, long ticks) =>
        new(Math.Clamp(time.UtcTicks + ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), TimeSpan.Zero);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AdjustDay(ref int year, ref int month, ref int day)
    {
        // After incrementing the day, carry into month and year if the end of the month is exceeded
        var maxDay = DaysInMonth(year, month);
        if (day > maxDay)
        {
            day = 1;
            month++;
            if (month > 12)
            {
                month = 1;
                year++;
            }
        }
    }

    //--------------------------------------------------------------------------------
    // Bit helper
    //--------------------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindNextBit(ulong mask, int startBit, int maxBit)
    {
        var filteredMask = mask & (UInt64.MaxValue << startBit);
        if (filteredMask == 0)
        {
            return -1;
        }

        var position = BitOperations.TrailingZeroCount(filteredMask);
        return position <= maxBit ? position : -1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindNextBit(uint mask, int startBit, int maxBit)
    {
        var filteredMask = mask & (UInt32.MaxValue << startBit);
        if (filteredMask == 0)
        {
            return -1;
        }

        var position = BitOperations.TrailingZeroCount(filteredMask);
        return position <= maxBit ? position : -1;
    }

    private enum FieldKind
    {
        None,
        Macro,
        Second,
        Minute,
        Hour,
        DayOfMonth,
        Month,
        DayOfWeek
    }

    private readonly record struct ParseFailure(FieldKind Kind, (int Start, int Length) Field, bool IsOutOfRange, int Min, int Max);
}
