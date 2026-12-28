using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum AssessmentResult { Qualified, Deferred, Strain }

/// <summary>Optional adult assessment. Only dated attendance counts. The same schedule and
/// campaign reproduce the examiner's ruling without touching the simulation RNG.</summary>
public sealed record HallAssessment(int RecentLoad, int Skill, AssessmentResult? Decision = null)
{
    public const int ExtraHours = 1;
    public const int PauseDays = 8;
    public const int Interval = 28;
    public bool Crowded() => RecentLoad >= 14;
    public string Summary() => FormattableString.Invariant($"hall assessment · {RecentLoad} · {Skill}");

    public AssessmentResult Resolve(int seed, CourtSlot slot)
    {
        var draw = CupPartners.Draw(FormattableString.Invariant(
            $"terrace/hall/assessment/v1/{seed}/{slot.Venue.Value:N}/{slot.Day.DayNumber}/{slot.Class}"));
        // Overlapping high-load dates are a known trade-off. A spaced programme cannot trigger this setback.
        if (Crowded() && draw[0] * 100 / 256 < Math.Min(50,RecentLoad + 8)) return AssessmentResult.Strain;
        int target = Math.Clamp(35 + Skill * 4 + slot.Instructor.Grade * 4 - RecentLoad, 15, 95);
        return draw[1] * 100 / 256 < target ? AssessmentResult.Qualified : AssessmentResult.Deferred;
    }

    public static HallAssessment? Quote(CourtSlot slot, IReadOnlyList<CourtSession> history, int count)
    {
        if (!slot.IsHall || slot.Day.DayNumber > DateOnly.MaxValue.DayNumber - PauseDays) return null;
        int skill = 0, visits = 0, load = 0;
        for (int i = count - 1; i >= 0; --i)
        {
            var s = history[i];
            if (s.Result != CourtResult.Completed || s.Day >= slot.Day) continue;
            int gap = slot.Day.DayNumber - s.Day.DayNumber;
            var prior = s.Slot();
            if (gap <= 10 && !prior.IsShift) load += prior.Load;
            if (s.Hall is not { } signed || signed.Sport != slot.Class) continue;
            if (s.Assessment != null && gap < Interval) return null;
            visits++;
            skill += signed.Credit;
        }
        return visits < HallAgreement.RequiredVisits ? null : new(load, skill);
    }
}

public sealed partial record CourtSession
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HallAssessment? Assessment { get; init; }

    public DateOnly? ReturnDate() => Assessment?.Decision == AssessmentResult.Strain
        ? Day.AddDays(HallAssessment.PauseDays) : null;
}

public sealed partial record PersonalCareer
{
    public DateOnly? SportsReturn(DateOnly day)
    {
        var last = Sport?.FindLast(s => s.Day <= day && s.Assessment?.Decision == AssessmentResult.Strain);
        return last?.ReturnDate() is { } date && day < date ? date : null;
    }
}
