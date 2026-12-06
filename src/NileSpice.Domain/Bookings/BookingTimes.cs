using NileSpice.Domain.Restaurant;

namespace NileSpice.Domain.Bookings;

/// <summary>
/// When a booking can start and how long it can last. A time of day is minutes from midnight of the opening day, so one past
/// 1440 is after midnight, the way <see cref="OpeningHours"/> counts.
/// </summary>
public static class BookingTimes
{
    public const int Step = 30;
    public const int MinLength = 60;
    public const int DefaultLength = 120;

    /// <summary>Today and the 13 days after it.</summary>
    public const int DaysAhead = 14;

    // A day of bookings runs from here to the same time the next morning, or from opening if that's earlier.
    private const int MorningCutoff = 6 * 60;

    // No day is open longer than this, so no stay is. Closing time is what really ends a stay.
    private const int LongestDay = 24 * 60;

    /// <summary>An hour or more, in half hours. How long it can be on a day depends on when it starts and when that day closes.</summary>
    public static bool IsLength(int minutes) => minutes is >= MinLength and <= LongestDay && minutes % Step == 0;

    /// <summary>Every half hour from opening, for a booking that ends by closing time.</summary>
    public static IReadOnlyList<int> Starts(OpeningHours hours, int length)
    {
        List<int> starts = [];
        if (!hours.IsOpen) return starts;

        for (var start = (hours.OpensAt + Step - 1) / Step * Step; start + length <= hours.ClosesAt; start += Step) starts.Add(start);
        return starts;
    }

    /// <summary>The start times on that day still ahead of <paramref name="now"/>.</summary>
    public static IReadOnlyList<int> StartsAfter(OpeningWeek week, DateOnly day, int length, DateTimeOffset now) =>
        [.. Starts(week.On(day.DayOfWeek), length).Where(start => CairoTime.At(day, start) > now)];

    /// <summary>The days with a time left to book, from the one going on now to two weeks ahead.</summary>
    public static IReadOnlyList<DateOnly> Days(OpeningWeek week, DateTimeOffset now)
    {
        // Just after midnight, yesterday's opening day may still be going on.
        var today = CairoTime.DateOf(now);
        return [.. Enumerable.Range(-1, DaysAhead + 1).Select(today.AddDays).Where(day => StartsAfter(week, day, MinLength, now).Count > 0)];
    }

    /// <summary>The stretch of time the staff see as one day of bookings, from the morning to the next morning.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) Window(OpeningWeek week, DateOnly day) =>
        (CairoTime.At(day, DayStart(week, day)), CairoTime.At(day.AddDays(1), DayStart(week, day.AddDays(1))));

    /// <summary>The day of bookings going on at <paramref name="now"/>.</summary>
    public static DateOnly DayOf(OpeningWeek week, DateTimeOffset now)
    {
        var today = CairoTime.DateOf(now);
        return now < Window(week, today).From ? today.AddDays(-1) : today;
    }

    private static int DayStart(OpeningWeek week, DateOnly day) =>
        week.On(day.DayOfWeek) is { IsOpen: true } hours ? Math.Min(hours.OpensAt, MorningCutoff) : MorningCutoff;
}
