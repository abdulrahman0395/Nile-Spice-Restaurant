using NileSpice.Domain.Common;

namespace NileSpice.Domain.Restaurant;

/// <summary>One day. Minutes are counted from midnight. A closing time past 1440 is after midnight.</summary>
public sealed record OpeningHours(DayOfWeek Day, bool IsOpen, int OpensAt, int ClosesAt);

/// <summary>What an admin typed for one day. A closing time that isn't later than the opening time means the next morning.</summary>
public sealed record DayPlan(DayOfWeek Day, bool IsOpen, TimeOnly? From, TimeOnly? To);

public sealed record OpeningWeek(IReadOnlyList<OpeningHours> Days)
{
    private const int Hour = 60;
    private const int FullDay = 24 * Hour;

    public static readonly IReadOnlyList<DayOfWeek> Order =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    public static readonly OpeningWeek Default = new(
    [
        .. Order.Select(day => day is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday
            ? new OpeningHours(day, true, 11 * Hour, 26 * Hour)
            : new OpeningHours(day, true, 10 * Hour, 23 * Hour))
    ]);

    public OpeningHours On(DayOfWeek day) => Days.First(d => d.Day == day);

    public static Result<OpeningWeek> Plan(IReadOnlyList<DayPlan> plans)
    {
        if (!plans.Select(p => p.Day).SequenceEqual(Order)) return HoursErrors.WrongDays;

        List<Error> errors = [];
        List<OpeningHours> days = [];
        for (var i = 0; i < plans.Count; i++)
        {
            var plan = plans[i];
            if (plan.IsOpen && plan.From is null) errors.Add(HoursErrors.TimeRequired with { Field = $"Days[{i}].From" });
            if (plan.IsOpen && plan.To is null) errors.Add(HoursErrors.TimeRequired with { Field = $"Days[{i}].To" });

            var opens = Minutes(plan.From);
            var closes = Minutes(plan.To);
            days.Add(new OpeningHours(plan.Day, plan.IsOpen, opens, closes <= opens ? closes + FullDay : closes));
        }

        if (errors.Count > 0) return Result<OpeningWeek>.Failure(errors);

        for (var i = 0; i < days.Count; i++)
        {
            var next = days[(i + 1) % days.Count];
            var runsIntoNextDay = days[i].IsOpen && next.IsOpen && days[i].ClosesAt - FullDay > next.OpensAt;
            if (runsIntoNextDay) errors.Add(HoursErrors.Overlap with { Field = $"Days[{i}].To" });
        }

        return errors.Count > 0 ? Result<OpeningWeek>.Failure(errors) : new OpeningWeek(days);
    }

    private static int Minutes(TimeOnly? time) => time is { } t ? t.Hour * Hour + t.Minute : 0;
}

public static class HoursErrors
{
    public static readonly Error WrongDays = new("hours.days");
    public static readonly Error TimeRequired = new("hours.time.required");
    public static readonly Error Overlap = new("hours.overlap");
}
