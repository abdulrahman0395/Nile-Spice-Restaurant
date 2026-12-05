namespace NileSpice.Domain.Restaurant;

/// <summary>The restaurant's own clock. Times are stored in UTC and shown in Cairo time.</summary>
public static class CairoTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    public static DateTimeOffset From(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Zone);

    public static DateOnly DateOf(DateTimeOffset moment) => DateOnly.FromDateTime(From(moment).DateTime);

    public static DateTimeOffset StartOf(DateOnly date) => At(date, 0);

    /// <summary>When Cairo clocks show this many minutes past midnight of <paramref name="date"/>. Past 1440 is the next day.</summary>
    public static DateTimeOffset At(DateOnly date, int minutes)
    {
        var time = date.ToDateTime(TimeOnly.MinValue).AddMinutes(minutes);

        // When summer time begins in Egypt, the clock skips from midnight to 1 AM.
        if (Zone.IsInvalidTime(time)) time = time.AddHours(1);
        return new DateTimeOffset(time, Zone.GetUtcOffset(time));
    }
}
