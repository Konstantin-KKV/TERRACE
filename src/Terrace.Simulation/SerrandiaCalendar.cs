using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Fictional six-round seasons. Inland return legs follow irregular rail service intervals.</summary>
internal static class SerrandiaCalendar
{
    private static readonly int[] CoastOffsets = [0, 14, 28, 42, 56, 70];
    private static readonly int[] InlandOffsets = [0, 8, 19, 33, 45, 58];

    internal static IReadOnlyList<DateOnly>? Window(DateOnly after, IReadOnlySet<DateOnly> occupied)
    {
        var opening = PilotLeagueCalendar.ScheduleRounds(1, after, day =>
            day.DayNumber > DateOnly.MaxValue.DayNumber - CoastOffsets[^1]
            || CoastOffsets.Concat(InlandOffsets).Any(offset => occupied.Contains(day.AddDays(offset))));
        return opening is null ? null : CoastOffsets.Select(offset => opening[0].AddDays(offset)).ToArray();
    }

    internal static IReadOnlyList<DateOnly> InlandDates(DateOnly opening) =>
        InlandOffsets.Select(offset => opening.AddDays(offset)).ToArray();
}
