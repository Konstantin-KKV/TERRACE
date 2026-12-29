using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A read-only personal view of an actual stand. It never grants control of the organization.</summary>
public abstract record StandVisit(PassportStamp Stamp, OrganizationId Stand, MatchdaySequence Sequence);
public sealed record PersonalStand(PersonalTrip Ticket, PassportStamp Stamp, OrganizationId Stand,
    MatchdaySequence Sequence) : StandVisit(Stamp, Stand, Sequence);
public sealed record PartyStand(PersonalAwayDay Plan, PassportStamp Stamp, OrganizationId Stand,
    MatchdaySequence Sequence) : StandVisit(Stamp, Stand, Sequence);

public sealed partial class CampaignSimulator
{
    // A replay can point at an existing witness record. It cannot confer
    // attendance, turn an observer into a performer or create a new event.
    public MatchMemorySource? RememberedBeat(CharacterId reader, PersonalTripId ticketId, StandMoment phase) =>
        VisitSource(reader, ReadPersonalStand(reader, ticketId), phase);

    public MatchMemorySource? RememberedPartyBeat(CharacterId reader, EventId settlement, StandMoment phase) =>
        VisitSource(reader, ReadPartyStand(reader, settlement), phase);

    private MatchMemorySource? VisitSource(CharacterId reader, StandVisit? review, StandMoment phase)
    {
        if (review == null || !review.Sequence.Beats.Any(b => b.Moment == phase)) return null;
        if (review is PartyStand && phase is not (StandMoment.Display or StandMoment.Play or StandMoment.Arrival)) return null;
        var id = review.Stamp.FixtureId;
        MatchMemoryKind? kind = phase switch
        {
            StandMoment.Arrival when review.Stamp.Venue == MatchdayVenue.Away &&
                review is not PersonalStand {Ticket.Welcome.End.Result: WelcomeResult.Served} => MatchMemoryKind.ReturnVisit,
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

    // A seat on the club trip is sufficient. Never issue an individual
    // ticket from a group transaction or depend on today's membership.
    public PartyStand? ReadPartyStand(CharacterId reader, EventId settlement)
    {
        if (_world.Career is not { IsPersonalMode: true, AwayDays: { } days } career ||
            career.CharacterId != reader || days.Find(d => d.Outcome == settlement) is not
                { Choice: AwayDayChoice.WithGroup, Result: AwayDayResult.Travelled, Group: { } group } day ||
            !_world.Organizations.TryGetValue(group, out var party)) return null;
        var game = _world.Fixtures.FirstOrDefault(f => f.Id == day.Fixture);
        if (game is not { Kind: FootballFixtureKind.Club, Result: not null } || game.Date != day.Day ||
            party.ClubId != game.AwayClubId || MatchdayVenueFor(group,game.Id) != MatchdayVenue.Away ||
            MatchdayPlanFor(group,game.Id) is not { Venue: MatchdayVenue.Away, Cancellation: null, Outcome: { } visit } plan ||
            visit.ResolvedOn != day.Day || !visit.Attendees.Contains(reader)) return null;
        var stamp = _world.PassportStamps.FirstOrDefault(s => s.FixtureId == day.Fixture && s.CharacterId == reader);
        if (stamp == null || stamp.PersonalTripId != null || stamp.PlanId != plan.Id || stamp.OrganizationId != group ||
            stamp.HistoryId != visit.HistoryId || stamp.Date != day.Day || stamp.Venue != MatchdayVenue.Away ||
            stamp.HostClubId != game.HomeClubId) return null;
        var receipt = _world.History.FirstOrDefault(h => h.Id == settlement);
        if (receipt?.RestrictedTo is not { Count: 0 } || receipt.Date != day.Day ||
            receipt.Type != PersonalAwayDay.ResultType(AwayDayResult.Travelled) ||
            !receipt.RelatedEntityIds.SequenceEqual([reader.Value, game.Id.Value, day.Decision.Value, visit.HistoryId.Value]))
            return null;
        var sequence = StandSequence(group, game.Id);
        if (!sequence.Away || sequence.ResultRecord is not { } score ||
            !_world.History.Any(h => h.Id == visit.HistoryId && h.Type == "MatchdayOutcome" && h.Date == day.Day &&
                h.RelatedEntityIds.SequenceEqual([plan.Id.Value, group.Value, game.Id.Value, score.Value]))) return null;
        return new(day, stamp, group, sequence);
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
