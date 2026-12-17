using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum PricingAnswer { Granted, PrintDeadline, EvidenceRequired }
public sealed record HomeAppeal(DateOnly Filed,int Reduction,GovernanceKind Rule,GuestVote[] Ballot,
    int Required,EventId? Previous,PricingAnswer? Reply=null)
{
    public const string FiledKind="HomePriceBallot", LetterKind="HomePriceReply";
    [JsonIgnore] public int Yes=>Ballot.Where(v=>v.Supports).Sum(v=>v.Weight);
    [JsonIgnore] public bool Mandate=>Required>0 && Yes>=Required;
    [JsonIgnore] public DateOnly Due=>Filed.AddDays(1);

    // One advertised price for future individual admissions at this fixture.
    // The host prints its matchday prices three days out. A larger concession
    // needs a week and a recent paid display with at least three actual attendees.
    public PricingAnswer Decide(Fixture game)
    {
        if(game.Date.DayNumber-Due.DayNumber<(Reduction==6 ? 7 : 3)) return PricingAnswer.PrintDeadline;
        return Reduction==6 && Previous==null ? PricingAnswer.EvidenceRequired : PricingAnswer.Granted;
    }

    public static EventId? Precedent(WorldState w,OrganizationId group,DateOnly day) =>
        w.MatchdayPlans.Where(p=>p.OrganizationId==group && p.Venue==MatchdayVenue.Home &&
            p.OptionId=="home-banner" && p.Cost>0 && p.Outcome is {Attendance:>=3} result &&
            result.ResolvedOn<day && day.DayNumber-result.ResolvedOn.DayNumber<=90)
            .OrderByDescending(p=>p.Outcome!.ResolvedOn).ThenBy(p=>p.Id.Value)
            .Select(p=>(EventId?)p.Outcome!.HistoryId).FirstOrDefault();

    public HistoricalEvent Evidence(MatchdayPlan plan,Fixture game,bool letter)
    {
        var item=letter ? this : this with { Reply=null };
        var body=JsonSerializer.SerializeToUtf8Bytes(new {plan.Id,plan.OrganizationId,plan.TransactionId,game.Id.Value,
            game.HomeClubId,game.Date,item});
        var id=new EventId(new Guid(SHA256.HashData(body).AsSpan(0,16)));
        Guid[] links=[plan.OrganizationId.Value,game.Id.Value,plan.TransactionId,game.HomeClubId.Value,
            ..Previous is { } past ? new[]{past.Value} : Array.Empty<Guid>()];
        var text=letter ? $"Home price · {Reduction} · {Reply}" : $"Home ballot · {Yes}/{Required} · {Reduction}";
        return new HistoricalEvent(id,letter ? Due : Filed,letter ? LetterKind : FiledKind,text,links)
            { RestrictedTo=[plan.OrganizationId] };
    }
}

public sealed partial class WorldState
{
    // Derived lookup. Only paid orders with a recorded ballot have an entry.
    public Dictionary<FixtureId,int> HomePricePlans {get;}=new();
    public HashSet<FixtureId> OpenHomeAppeals {get;}=new();
    public MatchdayPlan? PriceOrder(FixtureId id)=>HomePricePlans.TryGetValue(id,out var i) ? MatchdayPlans[i] : null;
    public int HomeReduction(FixtureId id,DateOnly day)=>
        PriceOrder(id)?.AdmissionVote is {Reply:PricingAnswer.Granted} p && p.Due<=day ? p.Reduction : 0;
}
