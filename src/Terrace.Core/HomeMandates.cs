using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum StandCause { Ownership, TicketPrice, Admission, GroundMove, Federation }
public enum HomeTerm { SixWeeks, UntilReview, Reopen }

public sealed record StandGround(StandCause Cause, EventId Source, DateOnly Since);

// Applies to new bookings only. A spectator, a travelling party, and a
// previously paid home crew do not owe this mandate a fresh declaration.
public sealed record HomeMandate(OrganizationId Owner, ClubId Club, DateOnly On, StandGround Grounds,
    HomeTerm Term, GovernanceKind Rule, GuestVote[] Ballot, EventId? Earlier, EventId? Hearing)
{
    public const string Evidence="HomeMandateVote";
    public const string Block="The group has suspended new home bookings. Individual tickets are separate.";
    public const int ReviewDays=28;
    public const int Duration=42;
    public int Support()=>Ballot.Where(v=>v.Supports).Sum(v=>v.Weight);
    public int Required()=>Rule switch
    {
        GovernanceKind.CollectiveCouncil=>(2*Ballot.Length+2)/3,
        GovernanceKind.Democratic=>Ballot.Length/2+1,
        _=>(Ballot.Sum(v=>v.Weight)+1)/2
    };
    public bool Passed()=>Support()>=Required();
    public bool Active(DateOnly day)=>day>=On && Term!=HomeTerm.Reopen && Passed() &&
        (Term==HomeTerm.UntilReview || day.DayNumber-On.DayNumber<Duration);
    public HistoricalEvent Paper()
    {
        var key=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this));
        var refs=new List<Guid>{Owner.Value,Club.Value,Grounds.Source.Value};
        if(Earlier is {} first) refs.Add(first.Value);
        if(Hearing is {} meeting) refs.Add(meeting.Value);
        return new HistoricalEvent(new(new Guid(key.AsSpan(0,16))),On,Evidence,
            FormattableString.Invariant($"Home bookings · {Grounds.Cause} · {Term} · {Support()}/{Required()}"),refs)
            { RestrictedTo=[Owner],Provenance=DataProvenance.Simulated };
    }
}

public sealed partial class WorldState
{
    public List<HomeMandate> HomeMandates {get;}=[];
    public HomeMandate? HomePause(OrganizationId owner,DateOnly day)
    {
        if(HomeMandates.Count==0) return null;
        var last=HomeMandates.LastOrDefault(v=>v.Owner==owner && v.On<=day && v.Passed());
        return last!=null && last.Active(day) ? last : null;
    }
    public bool DomesticHome(ClubId club,Fixture game) =>
        game.Kind==FootballFixtureKind.Club && SupporterVenueOf(club,game)==MatchdayVenue.Home;

    public bool HomeOrderPaused(OrganizationId owner,Fixture game) =>
        HomeMandates.Count!=0 && HomePause(owner,CurrentDate) is {} mandate &&
        DomesticHome(mandate.Club,game) && mandate.Active(game.Date);

    // Every ground for a motion must be independently traceable before the
    // motion in the archive. Later concessions must not invalidate earlier votes.
    public IEnumerable<StandGround> HomeGrievances(OrganizationId owner,DateOnly on,Func<EventId,bool> known,bool archival=false)
    {
        var club=Organizations[owner].ClubId;
        if(club==GroundTransfer.Club && OldEnd?.Settlement is {} move && move.On<=on && known(move.Record))
            yield return new(StandCause.GroundMove,move.Record,move.On);
        foreach(var policy in ClubTransitions.Where(p=>p.ClubId==club && p.TransferOn<=on))
        {
            if(policy.TransferId is not {} transfer || !known(transfer)) continue;
            yield return new(StandCause.Ownership,transfer,policy.TransferOn);
            if((policy.Federation is not {ClearanceId:{} permit} || !known(permit)) &&
                !(TrustCleared(policy,on) && known(ClubTrust!.Ruling!.Record)))
                yield return new(StandCause.Federation,transfer,policy.TransferOn);
            var rule=policy.AccessReviews?.LastOrDefault(r=>r.Decision is {} d && d.EffectiveOn<=on && known(d.Record))?.Decision;
            bool eased=rule==null && policy.Boycotts.Any(b=>b.Result?.AccessSimplified==true &&
                Fixtures.Any(f=>f.Id==b.FixtureId && f.Date<on));
            // Original format 298 allowed a vote on the old ground after a move.
            // Keep that record readable without offering the expired question again.
            if(!eased && (RegistrationCoversHome(policy,rule?.After??AccessScope.Ground,on) ||
                archival && policy.TrialSite==null && rule?.After is not (AccessScope.Suspended or AccessScope.Repealed)))
                yield return new(StandCause.Admission,rule?.Record??transfer,rule?.EffectiveOn??policy.TransferOn);
        }
        foreach(var plan in MatchdayPlans.Where(p=>p.OrganizationId==owner && p.AdmissionVote is
            {Reply:PricingAnswer.PrintDeadline or PricingAnswer.EvidenceRequired} ask &&
            on.DayNumber-ask.Due.DayNumber is >=0 and <=90))
        {
            var reply=plan.AdmissionVote!;
            var game=Fixtures.First(f=>f.Id==plan.FixtureId);
            var source=reply.Evidence(plan,game,true).Id;
            if(known(source) && !(reply.Meeting is {Result:CounterReply.Accepted} fix && known(fix.Evidence(plan,game).Id)))
                yield return new(StandCause.TicketPrice,source,reply.Due);
        }
    }
}
