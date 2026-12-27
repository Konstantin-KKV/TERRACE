namespace Terrace.Core;

/// <summary>Public proof of representation. No donor, attendee or individual ballot is published.</summary>
public sealed record StandTestimony(EventId Mandate, EventId Seat, EventId Boycott);

public sealed partial class WorldState
{
    // A seat lets the group explain withheld participation during a consultation.
    // The ordinary missing-ID channel stays available to every eligible group.
    public StandTestimony? CouncilEvidence(ClubTransition policy,AccessInquiry hearing,MatchdayPlan plan,DateOnly on)
    {
        if (ClubTrust is not { Ruling: {Decision:TrustDecision.Seated} ruling } seat ||
            seat.Transfer!=policy.Id || seat.Founder!=plan.OrganizationId || seat.Club!=policy.ClubId ||
            plan.Outcome is not {} actual || plan.Cost<=0 || actual.ResolvedOn < seat.Hearing() ||
            on < hearing.OpenedOn || on >= hearing.DecisionOn || on < actual.ResolvedOn ||
            on.DayNumber-actual.ResolvedOn.DayNumber >= 365 ||
            CivicOn(policy.CountryId,hearing.OpenedOn) is not {} mandate ||
            mandate.Priority()!=PublicPriority.Consultation || CanSubmitAccessEvidence(policy,plan,on))
            return null;

        var protest=policy.Boycotts.FirstOrDefault(b=>b.OrganizationId==seat.Founder && b.FixtureId==plan.FixtureId);
        if (protest is not {Approved:true, Result: {Participation.Count: >0} result} ||
            Fixtures.FirstOrDefault(f=>f.Id==plan.FixtureId) is not {} game || game.Date!=actual.ResolvedOn ||
            !CoversFixture(policy,game) || !result.Participation.Any(p=>
                !RequiresIdentification(game,p) && !actual.Attendees.Contains(p))) return null;
        return new(mandate.Record,ruling.Record,result.RecordId);
    }
}
