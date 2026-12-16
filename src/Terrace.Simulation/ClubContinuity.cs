using Terrace.Core;

namespace Terrace.Simulation;

public sealed record HomeReturn(ClubContinuity Choice,PersonalTripOffer Admission,bool CanArchive);

public sealed partial class CampaignSimulator
{
    public HomeReturn? FirstHomeDecision()
    {
        var career=ActiveCareer();
        if (career.IsRetired || career.Continuity!=null ||
            ClubContinuity.FirstHome(_world,career,_world.CurrentDate) is not { } choice ||
            career.Trips.Any(t=>t.FixtureId==choice.Next)) return null;
        var next=GetFixture(choice.Next);
        if (next.Result!=null || career.SocietyDay(next.Date)!=null || SideTicketDay(career,next.Date) ||
            _world.MatchdayPlans.Any(p=>p.FixtureId==choice.Next && p.Cancellation==null &&
                _world.Organizations[p.OrganizationId].Members.TryGetValue(career.CharacterId,out var role) &&
                WorldState.IsCurrentMember(role))) return null;
        return new(choice,QuotePersonalTrip(career,next,PersonalTravel.HomeTicket),
            PersonalFreeHours(_world.CurrentDate)>=ClubContinuity.ArchiveHours);
    }

    public ClubContinuity DecideFirstHome(HomeReturn shown,bool supportTeam)
    {
        if (shown==null || FirstHomeDecision()!=shown ||
            (supportTeam ? shown.Admission.UnavailableReason!=null : !shown.CanArchive))
            throw new InvalidOperationException("Recheck the transfer, your schedule and the first home date.");
        var career=ActiveCareer();
        var decision=shown.Choice;
        if (supportTeam)
        {
            BookPersonalTrip(decision.Next,PersonalTravel.HomeTicket);
            decision=decision with {Ticket=career.Trips.Single(t=>t.FixtureId==decision.Next).BookedId};
        }
        var note=AddPersonalHistory(ClubContinuity.Evidence,decision.Caption(),decision.References(career.CharacterId));
        return career.Continuity=decision with {Record=note.Id};
    }
}
