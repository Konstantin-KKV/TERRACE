using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum PricingAnswer { Granted, PrintDeadline, EvidenceRequired }
public enum CounterRequest { Community, Card }
public enum CounterReply { Accepted, NoWitness, PrintClosed }

// The original vote and the refusal stay intact. The club may offer one
// smaller concession at the counter, effective on the next selling day.
public sealed record TicketMeeting(Guid Order,DateOnly On,CharacterId Delegate,CounterRequest Ask,EventId? Drive,CounterReply Result)
{
    public const string Kind="HomeTicketMeeting";
    public const int MemoryDays=90;
    public DateOnly Effective()=>On.AddDays(1);
    public int Cut()=>Ask==CounterRequest.Card ? 4 : 2;
    public static TicketMeeting Read(WorldState w,MatchdayPlan plan,Fixture match,DateOnly day,
        CharacterId person,CounterRequest request)
    {
        var proof=request==CounterRequest.Community ? w.CommunityEvents
            .Where(e=>e.OrganizationId==plan.OrganizationId && e.Kind==CommunityEventKind.Charity &&
                day.DayNumber-e.EventDate.DayNumber is >0 and <=MemoryDays &&
                e.Outcome is {Result:CommunityEventResult.Completed, Impact:>0} crowd &&
                crowd.Participants.Contains(person))
            .OrderByDescending(e=>e.EventDate).ThenBy(e=>e.Id.Value)
            .Select(e=>(EventId?)e.Outcome!.HistoryId).FirstOrDefault() : null;
        var result=match.Date.DayNumber-day.DayNumber<4 ? CounterReply.PrintClosed :
            request==CounterRequest.Community && proof==null ? CounterReply.NoWitness : CounterReply.Accepted;
        return new(plan.TransactionId,day,person,request,proof,result);
    }

    public HistoricalEvent Evidence(MatchdayPlan plan,Fixture game)
    {
        var previous=plan.AdmissionVote!.Evidence(plan,game,true).Id;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {previous,Meeting=this});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        Guid[] links=[plan.OrganizationId.Value,game.Id.Value,plan.TransactionId,game.HomeClubId.Value,
            previous.Value,Delegate.Value,..Drive is {} proof ? new[]{proof.Value} : Array.Empty<Guid>()];
        return new HistoricalEvent(id,On,Kind,$"Ticket counter · {Ask} · {Result}",links)
            { RestrictedTo=[plan.OrganizationId] };
    }
}

public sealed record HomeAppeal(DateOnly Filed,int Reduction,GovernanceKind Rule,GuestVote[] Ballot,
    int Required,EventId? Previous,PricingAnswer? Reply=null)
{
    public const string FiledKind="HomePriceBallot", LetterKind="HomePriceReply";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public TicketMeeting? Meeting {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PricePartnership? Partnership { get; init; }
    [JsonIgnore] public int Yes=>Ballot.Where(v=>v.Supports).Sum(v=>v.Weight);
    [JsonIgnore] public bool Mandate=>Required>0 && Yes>=Required;
    [JsonIgnore] public DateOnly Due=>Filed.AddDays(1);

    // One advertised price for future individual admissions at this fixture.
    // The host prints its matchday prices three days out. A larger concession
    // needs a week and a recent paid display with at least three actual attendees.
    public PricingAnswer Decide(Fixture game)
    {
        if(game.Date.DayNumber-Due.DayNumber<(Reduction==6 ? 7 : 3)) return PricingAnswer.PrintDeadline;
        return Reduction==6 && Previous==null && Partnership==null ? PricingAnswer.EvidenceRequired : PricingAnswer.Granted;
    }

    public static EventId? Precedent(WorldState w,OrganizationId group,DateOnly day) =>
        w.MatchdayPlans.Where(p=>p.OrganizationId==group && p.Venue==MatchdayVenue.Home &&
            p.OptionId=="home-banner" && p.Cost>0 && p.Outcome is {Attendance:>=3} result &&
            result.ResolvedOn<day && day.DayNumber-result.ResolvedOn.DayNumber<=90)
            .OrderByDescending(p=>p.Outcome!.ResolvedOn).ThenBy(p=>p.Id.Value)
            .Select(p=>(EventId?)p.Outcome!.HistoryId).FirstOrDefault();

    public HistoricalEvent Evidence(MatchdayPlan plan,Fixture game,bool letter)
    {
        var item=this with { Meeting=null, Reply=letter ? Reply : null };
        var body=JsonSerializer.SerializeToUtf8Bytes(new {plan.Id,plan.OrganizationId,plan.TransactionId,game.Id.Value,
            game.HomeClubId,game.Date,item});
        var id=new EventId(new Guid(SHA256.HashData(body).AsSpan(0,16)));
        Guid[] links=[plan.OrganizationId.Value,game.Id.Value,plan.TransactionId,game.HomeClubId.Value,
            ..Previous is { } past ? new[]{past.Value} : Array.Empty<Guid>(),
            ..Partnership is { } link
                ? new[]{link.PriorReply.Value,link.FirstDrive.Value,link.Renewal.Value,link.Witness.Value}
                : Array.Empty<Guid>(),
            ..Partnership?.Transfer is { } transfer ? new[]{transfer.Value} : Array.Empty<Guid>()];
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
    public int HomeReduction(FixtureId id,DateOnly day,bool member=false)
    {
        var appeal=PriceOrder(id)?.AdmissionVote;
        if(appeal is {Reply:PricingAnswer.Granted} && appeal.Due<=day) return appeal.Reduction;
        return appeal?.Meeting is {Result:CounterReply.Accepted} meeting && meeting.Effective()<=day &&
            (member || meeting.Ask==CounterRequest.Community) ? meeting.Cut() : 0;
    }
}
