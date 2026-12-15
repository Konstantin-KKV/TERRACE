using Terrace.Core;

namespace Terrace.Simulation;

public enum LeaseConflict { FirstBill, AlreadySigned, Calendar, ReservedTravel }
public sealed record LeaseOffer(LivingArrangement Kind, DateOnly First, DateOnly End, decimal Delta,
    LeaseConflict? Block, DateOnly? ConflictDay);

public sealed partial class CampaignSimulator
{
    private void UpdateRecognition(PersonalCareer career)
    {
        career.StandingVersion = 1;
        career.Reputation = career.Recognition(_world).Total;
    }

    // Private plans do not consume identifiers from the simulated world.
    private EventId AddPersonalNote(PersonalCareer career, string type, int option, string description)
    {
        var day = _world.CurrentDate;
        var id = career.PersonalNoteId(type,option,day);
        _world.History.Add(new(id,day,type,description,[career.CharacterId.Value])
            { RestrictedTo = [], Provenance = DataProvenance.Simulated });
        return id;
    }

    public void SetPersonalAim(CareerAim aim)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(aim)) throw new ArgumentOutOfRangeException(nameof(aim));
        if ((career.Aims?.LastOrDefault()?.Aim ?? CareerAim.None) == aim || career.Aims?.LastOrDefault()?.On == _world.CurrentDate)
            throw new InvalidOperationException("Keep one change of direction per day.");
        var proof = AddPersonalNote(career,CareerAimEntry.Evidence,(int)aim,aim.ToString());
        (career.Aims ??= []).Add(new(aim,_world.CurrentDate,proof));
    }

    public LeaseOffer PreviewLease(LivingArrangement kind)
    {
        var career = ActiveCareer();
        var delta = RoomLease.Price(kind);
        var day = _world.CurrentDate;
        if (DateOnly.MaxValue.DayNumber - day.DayNumber < 7 * (RoomLease.Weeks + 1))
            return new(kind,day,day,delta,LeaseConflict.Calendar,null);
        var candidate = new RoomLease(kind,day,default);
        LeaseOffer Quote(LeaseConflict? block = null, DateOnly? conflict = null) =>
            new(kind,candidate.First,candidate.End,delta,block,conflict);
        if (career.FirstHouseholdBill is not { } first || first > day) return Quote(LeaseConflict.FirstBill);
        if (career.Leases?.LastOrDefault()?.End > candidate.First) return Quote(LeaseConflict.AlreadySigned);
        if (delta < 0)
        {
            var days = career.Trips.Where(t => t.Result == null).Select(t => GetFixture(t.FixtureId).Date)
                .Concat((career.AwayDays ?? []).Where(d => d.Result == null).Select(d => d.Day));
            foreach (var date in days.Distinct().Order())
                if (candidate.Covers(date) && date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
                    && career.EmploymentOn(date) != PersonalEmployment.Unemployed && PersonalHoursBalance(date) < 1)
                    return Quote(LeaseConflict.ReservedTravel,date);
        }
        return Quote();
    }

    public void SignLease(LivingArrangement kind)
    {
        var career = ActiveCareer();
        if (PreviewLease(kind).Block is { } problem) throw new InvalidOperationException($"Room unavailable ({problem}).");
        var proof = AddPersonalNote(career,RoomLease.Evidence,(int)kind,kind.ToString());
        (career.Leases ??= []).Add(new(kind,_world.CurrentDate,proof));
    }
}
