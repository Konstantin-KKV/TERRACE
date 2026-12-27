using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ExchangeLicenceNotice(OrganizationId Owner,Fixture Match,DateOnly Quoted,DateOnly NeededBy,
    DateOnly? Hearing,bool Pending,decimal Fee,decimal Invitation,decimal? Booking,
    AwayTravelCancellationPreview? Cancellation,bool CanFile)
{
    public DateOnly LastFiling => NeededBy.AddDays(-ClubTransition.ReviewDays);
    public bool InTime => Hearing is {} day && day<=NeededBy;
}

public sealed partial class CampaignSimulator
{
    // A prior travel agreement can survive a border change while competition
    // eligibility is still lost. Do not equate paid travel with admission.
    public IReadOnlyList<ExchangeLicenceNotice> ExchangeLicences(OrganizationId owner)
    {
        if(!IsPlayerControlled(owner) || DomesticInstitutionOf(owner) is not {} policy) return [];
        var group=GetOrganization(owner);
        var now=_world.CurrentDate;
        if(_world.TrustCleared(policy,now) || policy.Federation?.ClearanceId!=null) return [];
        var trust=_world.ClubTrust;
        var vote=trust is {Deposit:not null,Ruling:null} && trust.Transfer==policy.Id;
        var pending=vote || policy.Federation!=null;
        var start=now<policy.TransferOn ? policy.TransferOn : now;
        DateOnly? hearing=vote ? trust!.Hearing() : policy.Federation?.DecisionOn ??
            (start.DayNumber<=DateOnly.MaxValue.DayNumber-ClubTransition.ReviewDays
                ? start.AddDays(ClubTransition.ReviewDays) : (DateOnly?)null);
        var fee=ClubTransition.ClearanceFee-LicenceContribution(policy);
        var rows=new List<ExchangeLicenceNotice>();
        foreach(var invitation in _world.InternationalPrograms.Where(p=>p.OrganizerId==owner && p.Outcome==null
            && p.Kind!=InternationalProgramKind.NationalMatch))
        {
            var game=GetFixture(invitation.FixtureId);
            if(game.Date<policy.TransferOn || game.Date<=now || game.Kind!=FootballFixtureKind.InternationalClubFriendly ||
                MatchdayVenueFor(owner,game.Id) is not {} venue || _world.ClubDissolved(group.ClubId,game.Date)) continue;
            var booking=MatchdayPlanRecord(owner,game.Id);
            if(booking?.Cancellation!=null) continue;
            // Where travel is not paid yet, clearance has to precede the
            // booking cut-off, which may be earlier than the fixture.
            var lead=booking!=null ? 0 : AvailableMatchdayOptions(group,game,venue)
                .Select(o=>MatchdayBookingDays(owner,game.Id,o)).DefaultIfEmpty(1).Min();
            var needed=game.Date.AddDays(-lead);
            rows.Add(new(owner,game,now,needed,hearing,pending,fee,invitation.Cost,booking?.Cost,
                booking?.Venue==MatchdayVenue.Away ? PreviewAwayTravelCancellation(owner,game.Id) : null,
                hearing<=needed && FederationReviewUnavailableReason(owner)==null));
        }
        return rows.OrderBy(r=>r.NeededBy).ThenBy(r=>r.Match.Id.Value).ToList();
    }

    public void FileExchangeLicence(ExchangeLicenceNotice quote)
    {
        var current=ExchangeLicences(quote.Owner).FirstOrDefault(n=>n.Match.Id==quote.Match.Id);
        if(current is not {CanFile:true} || current.Quoted!=quote.Quoted || current.NeededBy!=quote.NeededBy ||
            current.Hearing!=quote.Hearing || current.Fee!=quote.Fee || !quote.CanFile)
            throw new InvalidOperationException("The exchange licensing terms changed.");
        RequestFederationReview(quote.Owner);
    }
}
