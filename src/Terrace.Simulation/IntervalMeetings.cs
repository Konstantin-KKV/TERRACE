using Terrace.Core;

namespace Terrace.Simulation;

public sealed record IntervalOffer(CharacterId Peer, OrganizationId Group, MatchdayPlanId Plan, DateOnly Today,
    DateOnly MatchDay, PersonalTripId Ticket, FixtureId Game, int Health, SectionSwap? Place, SectionSwap? Block);

public sealed partial class CampaignSimulator
{
    // Only the holder's own group's published home plan can supply an introduction.
    // The projected roster is not a promise of attendance. Never expose a hidden relationship.
    public IReadOnlyList<IntervalOffer> IntervalOffers(FixtureId id)
    {
        if (_world.Career is not { IsPersonalMode:true } career ||
            career.Trips.Find(t => t.FixtureId == id) is not { Venue:MatchdayVenue.Home, Travel:PersonalTravel.HomeTicket,
                Result:null, OtherSide:null, Interval:null } ticket || ticket.Pledge?.Alone == false) return [];
        var game = GetFixture(id);
        var day = _world.CurrentDate;
        var me = career.CharacterId;
        if (game.Kind != FootballFixtureKind.Club || game.Date <= day || game.Result != null ||
            !PersonalAccess(career,game) || GetCharacter(me).Age(day) < 18) return [];

        var offers = new List<IntervalOffer>();
        foreach (var plan in _world.MatchdayPlans)
        {
            if (plan.FixtureId != id || plan.Venue != MatchdayVenue.Home || plan.Cancellation != null ||
                plan.Outcome != null || plan.Cost <= 0 || !IntervalMeeting.SameEnd(ticket,plan)) continue;
            var group = GetOrganization(plan.OrganizationId);
            bool Member(CharacterId c) => group.Members.TryGetValue(c,out var status) && WorldState.IsCurrentMember(status);
            if (!Member(me) || group.ClubId != game.HomeClubId) continue;
            foreach (var peer in BannerCrew(group.Id,id))
            {
                if (peer == me || !Member(peer) || GetCharacter(peer).Age(day)<18 ||
                    TieOf(me,peer) is { Known:true, Trust:<0 } ||
                    career.Trips.Any(t => t.Interval is { } prior && prior.Peer == peer &&
                        prior.End is null or { Result:IntervalResult.Met } &&
                        Math.Abs(prior.MatchDay.DayNumber-game.Date.DayNumber) < IntervalMeeting.CooldownDays)) continue;
                offers.Add(new(peer,group.Id,plan.Id,day,game.Date,ticket.Id,id,career.Health,ticket.Place,plan.Place));
            }
        }
        return offers.OrderBy(o => o.Peer.Value).ThenBy(o => o.Plan.Value).ToList();
    }

    public NationalPage? IntervalPage(IntervalOffer offer)
    {
        if (_world.Career is not { IsPersonalMode: true, IsRetired: false, National: not null } c ||
            c.Trips.Exists(t => t.Interval?.Programme != null) ||
            TieOf(offer.Peer,c.CharacterId) is { Trust:<0 } ||
            ContactAfterBreach(offer.Peer) is { Stance:not ContactStance.Reconnected }) return null;
        return NationalPage.From(_world,offer.Peer,offer.Group,offer.Today,offer.MatchDay);
    }

    public void ArrangeInterval(IntervalOffer offer, NationalPage? share = null)
    {
        if (offer == null || !IntervalOffers(offer.Game).Contains(offer))
            throw new InvalidOperationException("The invitation, home end or projected roster has changed.");
        var career = ActiveCareer();
        int slot = career.Trips.FindIndex(t => t.Id == offer.Ticket);
        var ticket = career.Trips[slot];
        if (share != null && IntervalPage(offer) != share)
            throw new InvalidOperationException("Recheck both admissions and the original page.");
        var meeting = new IntervalMeeting(offer.Peer,offer.Group,offer.Plan,offer.Today,offer.MatchDay)
            { Programme = share };
        career.Trips[slot] = ticket with { Interval=meeting };
        _world.History.Add(meeting.Evidence(career.CharacterId,ticket,false));
    }

    private void ResolveInterval(Fixture game)
    {
        if (_world.Career is not { } career) return;
        int slot = career.Trips.FindIndex(t => t.FixtureId == game.Id && t.Interval is { End:null });
        if (slot < 0) return;
        var ticket = career.Trips[slot];
        var meeting = ticket.Interval!;
        var plan = _world.MatchdayPlans.Single(p => p.Id == meeting.Plan);
        PassportStamp? Stamp(CharacterId c) => _world.PassportStamps.FirstOrDefault(s =>
            s.CharacterId == c && s.FixtureId == game.Id && s.Date == game.Date && s.Venue == MatchdayVenue.Home);
        var end = meeting.Resolve(ticket,plan,Stamp(career.CharacterId),Stamp(meeting.Peer),career.Health);
        FinishInterval(career,slot,end);
    }

    private void FinishInterval(PersonalCareer career, int slot, IntervalEnd end)
    {
        var ticket = career.Trips[slot];
        if (ticket.Interval is not { End:null } meeting) throw new InvalidOperationException("No interval meeting pending.");
        var closed = meeting with { End=end };
        career.Trips[slot] = ticket with { Interval=closed };
        _world.History.Add(closed.Evidence(career.CharacterId,ticket,true));
        if (end.Result != IntervalResult.Met) return;
        career.Health -= IntervalMeeting.Effort;
        bool returning=ticket.Crossing?.OldNeighbours(_world,career.CharacterId,meeting.Peer)==true;
        ShiftPersonalTie(career.CharacterId,meeting.Peer,returning ? 2 : 0,2,true);
        // Keep the normal kiosk effect. The listener only responds to a shared page if both arrived.
        if (meeting.Programme != null)
            ShiftPersonalTie(meeting.Peer,career.CharacterId,2,0,true);
    }
}
