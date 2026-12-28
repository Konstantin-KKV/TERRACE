using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A bounded, named list of adults who consented to a particular coached session.
/// No outsider may replace them after the volunteer commits to that list.</summary>
public sealed record CourtRoster(CharacterId First, CharacterId? Second = null, CharacterId? Third = null)
{
    public IEnumerable<CharacterId> People()
    {
        yield return First;
        if (Second.HasValue) yield return Second.Value;
        if (Third.HasValue) yield return Third.Value;
    }

    public static bool Consents(Character person, DateOnly day) =>
        person.Age(day) >= CourtSlot.MinimumAge && CupPartners.Draw(FormattableString.Invariant(
            $"terrace/court/consent/v1/{day.DayNumber}/{person.Id.Value:N}"))[0] % 4 != 0;
}

public sealed record CourtShift(int Grade, CourtRoster Volunteers)
{
    public const int PromotionAfter = 2;

    public static int Capacity(CourtClass role, int grade) => role switch
    {
        CourtClass.Organize => grade + 1,
        CourtClass.Coach => grade,
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };
}

public sealed partial record CourtSession
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CourtShift? Shift { get; init; }

    public static Guid[] BookingLinks(CharacterId owner, VenueId venue, CupPartners? partners, CourtShift? shift, HallInvitation? meet = null) =>
        meet != null ? [owner.Value, venue.Value, meet.Source.Value] :
        shift == null ? CupPartners.Booking(owner, venue, partners)
            : [owner.Value, venue.Value, .. shift.Volunteers.People().Select(id => id.Value)];

    public static string BookingText(CourtSlot slot, decimal rate, CourtShift? shift, HallAgreement? hall = null, HallAssessment? assessment = null) =>
        slot.Meet != null ? slot.Summary(rate) + " · " + slot.Meet.Summary() :
        hall != null ? slot.Summary(rate) + " · " + hall.Terms() + (assessment == null ? "" : " · " + assessment.Summary()) :
        shift == null ? slot.Summary(rate) : slot.Summary(rate) + FormattableString.Invariant($" · grade {shift.Grade}");
}

public sealed partial record PersonalCareer
{
    // Qualifications are earned before registration. A future reservation and a withdrawal are never experience.
    public int CourtShifts(CourtClass role, DateOnly through) =>
        Sport?.Count(s => s.Day <= through && s.Result == CourtResult.Completed && s.Slot().Class == role) ?? 0;

    public int CourtGrade(CourtClass role, DateOnly bookedOn)
    {
        bool eligible = role switch
        {
            CourtClass.Organize => Activities.Any(a => a.On < bookedOn && a.Kind == PersonalActionKind.Volunteer)
                || CityVisits?.Any(v => v.On < bookedOn && v.Activity == CityActivity.PrintTable) == true
                || Sport?.Any(s => s.Day <= bookedOn && s.Result == CourtResult.Completed &&
                    s.Slot().Class is CourtClass.Football or CourtClass.Fitness) == true,
            CourtClass.Coach => CourtShifts(CourtClass.Football, bookedOn) >= 2 &&
                Sport!.Any(s => s.Day <= bookedOn && s.Result == CourtResult.Completed &&
                    s.Slot() is { Class: CourtClass.Football, Instructor.Specialty: CourtClass.Football }),
            _ => false
        };
        if (!eligible) return 0;
        // Count only earlier days. A shift cannot certify itself.
        return CourtShifts(role, bookedOn.AddDays(-1)) >= CourtShift.PromotionAfter ? 2 : 1;
    }

    public IEnumerable<CharacterId> CourtAlumni(DateOnly before)
    {
        // Only people who actually attended take priority when a cup needs local volunteers.
        foreach (var session in (Sport ?? []).AsEnumerable().Reverse())
            if (session.Shift != null && session.Day < before && session.Result == CourtResult.Completed)
                foreach (var attendee in session.Shift.Volunteers.People()) yield return attendee;
    }
}
