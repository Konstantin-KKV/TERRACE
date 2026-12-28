namespace Terrace.Core;

public enum CharterVoice { Sponsor, WiderRoll, KeepsSeat, Trust, Service, Confidence, Objects, ProtectsSeat, Stand }
public enum CharterEnd { Applied, NewChair, Review, LostQuorum, Closed }
public sealed record CharterSeat(Guid Member, CharterVoice Ground)
{
    public bool Consents() => Ground is not (CharterVoice.Objects or CharterVoice.ProtectsSeat);
}
/// <summary>One repeated request to the same electorate. Resources and
/// confidence belong to the day of the second vote.</summary>
public sealed record CharterReply(EventId Previous, int Confidence, decimal Balance, decimal Reserve,
    EventId? Display, EventId? Party, int Unanswered)
{
    public const int Window=90, ConfidenceCost=5;
    public bool Covered()=>Display!=null && Balance>=Reserve;
    public int After()=>Unanswered>=2 ? Math.Max(0,Confidence-ConfidenceCost) : Confidence;

    public static IEnumerable<CharterSeat> Repeated(CharterMotion previous,IEnumerable<CharterSeat> now)
    {
        var concerns=previous.Seats.Where(s=>!s.Consents()).ToHashSet();
        return now.Where(concerns.Contains);
    }

    public static bool Returns(CharterMotion? previous, OrganizationId owner,CharacterId chair,GovernanceKind target, DateOnly day) =>
        previous!=null && !previous.Approved() && previous.Owner==owner && previous.Chair==chair && previous.To==target &&
        day.DayNumber-previous.Submitted.DayNumber is >=CharterMotion.Notice and <=Window;

    public string Key()=>FormattableString.Invariant($"/reply/{Previous.Value:N}/{Confidence}/{Balance:G29}/{Reserve:G29}/{Display?.Value:N}/{Party?.Value:N}/{Unanswered}");
}

public sealed record CharterClosure(EventId Record, CharterEnd Reason);

/// <summary>One decision of the outgoing body. The notice interval never
/// changes the active constitution or reassigns an existing paid job.</summary>
public sealed record CharterMotion(OrganizationId Owner, CharacterId Chair, GovernanceKind From,
    GovernanceKind To, DateOnly Submitted, int Number, CharterSeat[] Seats, bool Immediate,
    CharterClosure? Closed = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CharterReply? Reply { get; init; }

    public const string Adopted="CharterApproved", Declined="CharterDeclined", Lapsed="CharterLapsed";
    public const string Applied="GovernanceDecision";
    public const int Notice=7;
    public int Required()=>From switch
    {
        GovernanceKind.CollectiveCouncil => (Seats.Length*2+2)/3,
        GovernanceKind.Democratic => Seats.Length/2+1,
        _ => 1
    };
    public int Support()=>Seats.Count(v=>v.Consents());
    public bool Approved()=>Support()>=Required();
    public bool Pending()=>Approved() && Closed==null;
    public DateOnly Due()=>Submitted.AddDays(Immediate ? 0 : Notice);
    public HistoricalEvent Paper()
    {
        var line = FormattableString.Invariant($"terrace/charter/1/{Owner.Value:N}/{Chair.Value:N}/{From}/{To}/{Submitted.DayNumber}/{Number}/{Immediate}/")
            +string.Join("/",Seats.Select(s=>$"{s.Member:N}-{s.Ground}"));
        line += Reply?.Key();
        var links=new List<Guid> { Owner.Value,Chair.Value };
        links.AddRange(Seats.Where(s=>s.Member!=Chair.Value).Select(s=>s.Member));
        if (Reply is {} review)
        {
            links.Add(review.Previous.Value);
            if (review.Display is {} display && review.Party is {} party)
                links.AddRange([display.Value,party.Value]);
        }
        return new HistoricalEvent(new(new Guid(CupPartners.Draw(line).AsSpan(0,16))),Submitted,
            Approved()?Adopted:Declined,
            FormattableString.Invariant($"{From} → {To}. For {Support()} of {Seats.Length}. Required {Required()}."),
            links.ToArray())
            { RestrictedTo=[Owner],Provenance=DataProvenance.Simulated };
    }
}

public sealed partial class WorldState
{
    public List<CharterMotion> CharterMotions { get; } = [];
}
