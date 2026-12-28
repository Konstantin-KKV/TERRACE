using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum CourtClass { Football, Fitness, CupSemi, CupPlaces, Organize, Coach, Boxing, Wrestling, Judo }
public enum CourtResult { Completed, Withdrawn, VenueClosed, NoTime, RestNeeded, InsufficientFunds, TeamUnavailable, Weather, ParticipantUnavailable, BorderClosed }

/// <summary>Fictional municipal staff rotate independently of a supporter's club and its elected officers.
/// Instructor codes are local to the venue. A specialist can supervise a smaller class.</summary>
public readonly record struct CourtInstructor(string Badge, CourtClass Specialty, int Grade, bool Present);

public readonly partial record struct CourtSlot(VenueId Venue, DateOnly Day, CourtClass Class, CourtInstructor Instructor,
    int Places, int Taken)
{
    public const int Window = 14;
    public const int MinimumAge = 18;
    public const int MinimumCondition = 35;

    public bool IsCup => Class is CourtClass.CupSemi or CourtClass.CupPlaces;
    public bool IsShift => Class is CourtClass.Organize or CourtClass.Coach;
    public int Hours => Meet != null ? 4 + (int)Meet.Tier : Class is CourtClass.Fitness or CourtClass.Coach or CourtClass.Boxing or CourtClass.Judo ? 2 : 3;
    public int Load => Meet != null ? 22 : IsHall ? (Class == CourtClass.Wrestling ? 20 : Class == CourtClass.Boxing ? 16 : 14) : IsShift ? 6 : IsCup ? 22 : Class == CourtClass.Football ? 18 : 12;
    public int HealthCost => Meet != null ? 7 : IsHall ? (Class == CourtClass.Wrestling ? 6 : 4) : IsShift ? 2 : IsCup ? 7 : Class == CourtClass.Football ? 5 : 3;
    public int Tuition(CourtClass? interest, int motivation) =>
        (Instructor.Specialty == Class ? Instructor.Grade + 1 : 1) +
        (interest == Class ? 1 : 0) + (motivation >= 3 ? 1 : 0);
    public decimal Fee(decimal rate) => Meet != null ? Meet.Entry(rate) + Meet.Fare : Cost(Class,rate);
    public static decimal Cost(CourtClass kind, decimal rate) => decimal.Round(rate * (kind switch
    {
        CourtClass.Boxing => 7m,
        CourtClass.Wrestling => 9m,
        CourtClass.Judo => 6m,
        CourtClass.Coach => 3m,
        CourtClass.Fitness => 4m,
        CourtClass.Football => 8m,
        _ => 6m
    }), 2);

    // Monday/Wednesdays are supervised sessions, distinct from Saturday's supporter gathering.
    // The timetable is published in advance. Looking at it never draws from the campaign RNG.
    public static CourtSlot? At(VenueId venue, DateOnly day)
    {
        var site = (venue.Value.ToByteArray()[15] + 255) % 256;
        var week = day.DayNumber / 7;
        if (day.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday)
        {
            var host = day.DayOfWeek == DayOfWeek.Tuesday;
            var lead = new CourtInstructor(host ? "H-01" : "M-01", CourtClass.Football, 2, (week + site) % 13 != 0);
            return new(venue, day, host ? CourtClass.Organize : CourtClass.Coach, lead, host ? 3 : 2, 0);
        }
        if (day.DayOfWeek == DayOfWeek.Sunday && week % 4 is 2 or 3)
        {
            if (week % 4 == 2 && day.DayNumber > DateOnly.MaxValue.DayNumber - 7) return null;
            // Each local edition has one referee and one open place alongside two volunteers.
            var official = new CourtInstructor("R-01", CourtClass.Football, 2, (week + site) % 17 != 0);
            return new(venue, day, week % 4 == 2 ? CourtClass.CupSemi : CourtClass.CupPlaces, official, 12, 11);
        }
        if (day.DayOfWeek is not (DayOfWeek.Monday or DayOfWeek.Wednesday)) return null;
        var kind = day.DayOfWeek == DayOfWeek.Wednesday ? CourtClass.Football : CourtClass.Fitness;
        var shift = (site + week + (int)kind) % 4;
        var specialist = shift % 2 == 0 ? CourtClass.Football : CourtClass.Fitness;
        var instructor = new CourtInstructor($"C-{shift + 1:00}", specialist, shift < 2 ? 2 : 1, (week + site) % 17 != 0);
        int places = kind == specialist ? 8 : 10;
        int taken = 3 + (site + week * 5 + 3 * (int)kind) % (places - 2);
        return new(venue, day, kind, instructor, places, taken);
    }

    public string Summary(decimal rate) => FormattableString.Invariant(
        $"{Day:yyyy-MM-dd} · {Class} · {Instructor.Badge} · {Instructor.Grade} · {Taken}/{Places} · {Hours} · {rate:G29} · {Fee(rate):0.00}");
}

public sealed partial record CourtSession(VenueId Venue, DateOnly Day, DateOnly BookedOn, decimal Rate, EventId Reservation)
{
    public const string Booked = "PersonalCourtReservation";
    public const string Settled = "PersonalCourtResult";
    public const string Payment = "Municipal court";
    public DateOnly? ClosedOn { get; init; }
    public EventId? Record { get; init; }
    public CourtResult? Result { get; init; }
    public Guid? Charge { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CupPartners? Entered { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalCupRound? Round { get; init; }

    public string OutcomeText() => Placement != null ? Placement.Summary() : Assessment?.Decision is { } verdict ? $"{Result} · {verdict}"
        : Round is null ? Result.ToString()! : FormattableString.Invariant(
        $"{Result} · {Round.Partners.First.Value:N} · {Round.Partners.Second.Value:N} · {Round.Place}");

    public CourtSlot Slot() => Meet?.Slot(Day) ?? CourtSlot.At(Venue, Day) ?? CourtSlot.HallAt(Venue, Day) ?? throw new InvalidDataException("Unknown court session.");
    public int ReservedHours() => Result is null or CourtResult.Completed ? Slot().Hours + (Assessment == null ? 0 : HallAssessment.ExtraHours) : 0;
    public Guid[] References(CharacterId player) => Charge is { } id
        ? [player.Value, Venue.Value, Reservation.Value, id] : [player.Value, Venue.Value, Reservation.Value];
}

public sealed record CourtCondition(int Fitness, int Stamina, int FootballSkill, int Fatigue, int RecoveryPerDay,
    int FootballClasses, int FitnessClasses, CourtClass? Interest, int Motivation)
{
    public int DaysToRecover => (Fatigue + RecoveryPerDay - 1) / RecoveryPerDay;
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CourtSession>? Sport { get; set; }

    public int CourtHours(DateOnly day) => Sport?.FindLast(s => s.Day == day)?.ReservedHours() ?? 0;

    // These are fictional career values. Progress belongs only to sport. No supporter skills,
    // influence, votes, employment qualifications or general reputation are awarded.
    public CourtCondition Conditioning(Character person, DateOnly day)
    {
        var age = person.Age(day);
        int recovery = age >= 60 ? 4 : age >= 45 ? 6 : 8;
        CourtClass? interest = (person.BirthDate.DayNumber % 3) switch
        {
            0 => CourtClass.Football,
            1 => CourtClass.Fitness,
            _ => null
        };
        var practice = 0;
        var football = 0;
        var fitness = 0;
        var general = 0;
        CourtSlot? last = null;
        CourtSlot? lastWorkout = null;
        // A Saturday meetup can sustain interest. Only actual supervised attendance earns skill.
        int cityIndex = 0;
        DateOnly? meeting = null;
        int Motivation(DateOnly on)
        {
            while (CityVisits != null && cityIndex < CityVisits.Count && CityVisits[cityIndex].On <= on)
            {
                var visit = CityVisits[cityIndex++];
                if (visit.Activity == CityActivity.Training) meeting = visit.On;
            }
            return (interest.HasValue ? 2 : 1)
                + (meeting is { } date && on.DayNumber - date.DayNumber < 28 ? 1 : 0)
                + (lastWorkout is { } prior && on.DayNumber - prior.Day.DayNumber < 28 ? 1 : 0);
        }
        foreach (var session in Sport ?? [])
        {
            if (session.Result != CourtResult.Completed || session.Day > day) continue;
            var slot = session.Slot();
            last = slot;
            if (slot.IsShift) continue;
            if (lastWorkout is { } prior)
                general = Math.Max(0, general - (slot.Day.DayNumber - prior.Day.DayNumber) / 28);
            int progress = slot.Tuition(interest, Motivation(slot.Day));
            if (slot.Class == CourtClass.Football)
            {
                football++;
                practice += progress;
            }
            else if (slot.Class == CourtClass.Fitness) fitness++;
            else if (slot.IsCup) practice++;
            general += slot.Class == CourtClass.Fitness ? progress + 1 : 1;
            general = Math.Min(40, general);
            lastWorkout = slot;
        }
        int inactive = lastWorkout is { } workout ? day.DayNumber - workout.Day.DayNumber : 0;
        int gap = last is { } attended ? day.DayNumber - attended.Day.DayNumber : 0;
        int restDays = last == null || gap > 7 ? 0 : Activities.Count(a => a.Kind == PersonalActionKind.Rest &&
            a.On > last.Value.Day && a.On < day);
        general = Math.Max(0, general - inactive / 28);
        recovery += general / 12;
        int fatigue = Math.Max(0, (last?.Load ?? 0) - gap * recovery - restDays * 4);
        int baseFitness = age >= 60 ? 36 : age >= 45 ? 40 : 44;
        int capacity = baseFitness + general;
        int motivation = Motivation(day);
        return new(capacity, Math.Max(0, Math.Min(capacity, Health) - fatigue),
            Math.Min(100, practice), fatigue, recovery, football, fitness, interest, motivation);
    }
}
