using System.Text.Json.Serialization;

namespace Terrace.Core;

public readonly partial record struct CourtSlot
{
    public bool IsHall => Meet == null && Class is CourtClass.Boxing or CourtClass.Wrestling or CourtClass.Judo;
    public bool ReturningOnly => IsHall && Day.DayOfWeek == DayOfWeek.Friday && Instructor.Grade == 3;

    // Separate from the pitch catalogue used for donated football and fitness places.
    // Each venue has two qualified supervisors per sport. Only one is on duty at a time.
    public static CourtSlot? HallAt(VenueId venue, DateOnly day)
    {
        if (day.DayOfWeek is not (DayOfWeek.Friday or DayOfWeek.Saturday)) return null;
        int site = venue.Value.ToByteArray()[15];
        int week = day.DayNumber / 7 + site;
        bool friday = day.DayOfWeek == DayOfWeek.Friday;
        int rotation = week + (friday ? 0 : 1);
        var (sport, code, size) = (rotation % 3) switch
        {
            0 => (CourtClass.Boxing, "B", 8),
            1 => (CourtClass.Wrestling, "W", 6),
            _ => (CourtClass.Judo, "J", 10)
        };
        bool senior = week % 2 == 0;
        var instructor = new CourtInstructor(code + (senior ? "-02" : "-01"), sport,
            senior ? 3 : 2, (week + (friday ? 4 : 0)) % 13 != 0);
        int taken = 2 + (rotation / 3 + site + (friday ? 1 : 0)) % (size - 1);
        return new(venue, day, sport, instructor, size, taken);
    }
}

// A dated private agreement. The quoted gain is credited only for a completed class.
// No transferable rank, vote weight, employment credential or automatic team entry.
public sealed record HallAgreement(CourtClass Sport, bool ReturningOnly, string Badge, int Grade,
    int PriorVisits, bool RepeatCoach, int Credit)
{
    public const int RequiredVisits = 2;

    public string Terms() => FormattableString.Invariant(
        $"adult hall v1 · {Sport} · {ReturningOnly} · {Badge} · {Grade} · {PriorVisits} · {RepeatCoach} · {Credit}");
}

public readonly record struct HallProgress(int Visits, int Skill, DateOnly? LastDay, string? LastCoach)
{
    public HallAgreement TermsFor(CourtSlot slot)
    {
        if (!slot.IsHall) throw new ArgumentException("Expected a supervised hall session.", nameof(slot));
        bool sameCoach = LastCoach == slot.Instructor.Badge && LastDay is { } day &&
            slot.Day.DayNumber - day.DayNumber is > 0 and <= 35;
        int points = slot.Instructor.Grade + (slot.ReturningOnly ? 2 : 0) + (sameCoach ? 1 : 0);
        return new(slot.Class, slot.ReturningOnly, slot.Instructor.Badge, slot.Instructor.Grade,
            Visits, sameCoach, Math.Min(100 - Skill, points));
    }

    public HallProgress Attend(HallAgreement terms, DateOnly day) =>
        new(Visits + 1, Skill + terms.Credit, day, terms.Badge);
}

public sealed partial record CourtSession
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HallAgreement? Hall { get; init; }
}

public sealed partial record PersonalCareer
{
    public HallProgress HallRecord(CourtClass sport, DateOnly through)
    {
        HallProgress progress = default;
        foreach (var s in Sport ?? [])
            if (s.Result == CourtResult.Completed && s.Day <= through && s.Hall is { } terms && terms.Sport == sport)
                progress = progress.Attend(terms, s.Day);
        return progress;
    }
}
