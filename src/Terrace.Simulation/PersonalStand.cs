using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A read-only personal view of an actual stand. It never grants control of the organization.</summary>
public sealed record PersonalStand(PersonalTrip Ticket, PassportStamp Stamp, OrganizationId Stand,
    MatchdaySequence Sequence);

public sealed partial class CampaignSimulator
{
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
