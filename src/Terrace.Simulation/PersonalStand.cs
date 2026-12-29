using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A read-only personal view of an actual stand. It never grants control of the organization.</summary>
public sealed record PersonalStand(PersonalTrip Ticket, PassportStamp Stamp, OrganizationId Stand,
    MatchdaySequence Sequence);

public sealed partial class CampaignSimulator
{
    // A replay can point at an existing witness record. It cannot confer
    // attendance, turn an observer into a performer or create a new event.
    public MatchMemorySource? RememberedBeat(CharacterId reader, PersonalTripId ticketId, StandMoment phase)
    {
        if (ReadPersonalStand(reader, ticketId) is not { } review ||
            !review.Sequence.Beats.Any(b => b.Moment == phase)) return null;
        var id = review.Ticket.FixtureId;
        MatchMemoryKind? kind = phase switch
        {
            StandMoment.Arrival => MatchMemoryKind.Welcome,
            StandMoment.Interval => MatchMemoryKind.Interval,
            StandMoment.Display => MatchMemoryKind.Display,
            StandMoment.Play => MatchMemoryKind.Voices,
            _ => null
        };
        if (kind == null) return null;
        // A public show can belong to another end. Only suggest the exact
        // stand being replayed. Leave ambiguous episodes to manual selection.
        var candidates = MatchMemorySource.Available(_world,reader,id)
            .Where(s => s.Kind == kind && s.Stamp == review.Stamp.HistoryId)
            .Where(s => kind switch
            {
                MatchMemoryKind.Display => _world.Choreographies.Any(c => c.FixtureId == id &&
                    c.OrganizationId == review.Stand && c.Outcome?.HistoryId == s.Record),
                MatchMemoryKind.Voices => _world.ChantPlans.Any(c => c.FixtureId == id &&
                    c.OrganizationId == review.Stand && c.Outcome?.HistoryId == s.Record),
                _ => true
            }).Take(2).ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    public PersonalStand? ReadPersonalStand(CharacterId reader, PersonalTripId ticketId)
    {
        if (_world.Career is not { IsPersonalMode:true } career || reader != career.CharacterId ||
            career.Trips.Find(t => t.Id == ticketId) is not
                { Result:PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup } ticket ||
            ticket.OtherSide != null || ticket.OutcomeId == null) return null;
        var game = GetFixture(ticket.FixtureId);
        if (game.Kind != FootballFixtureKind.Club || game.Result == null) return null;
        var entry = _world.PassportStamps.FirstOrDefault(s => s.FixtureId == game.Id && s.CharacterId == reader &&
            s.Date == game.Date && s.Venue == ticket.Venue && s.HostClubId == game.HomeClubId);
        if (entry == null) return null;
        if (ticket.Result == PersonalTripResult.AttendedWithGroup)
        {
            if (entry.OrganizationId is not { } party || MatchdayPlanFor(party,game.Id) is not { Outcome:{ } visit } purchase ||
                purchase.Id != entry.PlanId || !visit.Attendees.Contains(reader) || visit.HistoryId != entry.HistoryId)
                return null;
        }
        else if (entry.PersonalTripId != ticket.Id || entry.HistoryId != ticket.OutcomeId) return null;

        // A privately admitted spectator watches a public end. Prefer the
        // actual travelling party or the scheduled meeting over any other display.
        var side = ticket.Venue == MatchdayVenue.Home ? game.HomeClubId : game.AwayClubId;
        var candidates = _world.Organizations.Values.Where(o => o.ClubId == side &&
            MatchdayVenueFor(o.Id,game.Id) == ticket.Venue);
        var stand = candidates.OrderByDescending(g => g.Id == entry.OrganizationId)
            .ThenByDescending(g => g.Id == ticket.Interval?.Group)
            .ThenByDescending(g => MatchdayPlanFor(g.Id,game.Id)?.Outcome?.Attendance ?? 0)
            .ThenBy(g => g.Id.Value).FirstOrDefault();
        if (stand == null) return null;
        var sequence = StandSequence(stand.Id,game.Id);
        if (sequence.ResultRecord == null) return null;
        return new(ticket,entry,stand.Id,sequence);
    }
}
