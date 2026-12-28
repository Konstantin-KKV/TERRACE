namespace Terrace.Core;

public enum CharterVoice { Sponsor, WiderRoll, KeepsSeat, Trust, Service, Confidence, Objects, ProtectsSeat }
public enum CharterEnd { Applied, NewChair, Review, LostQuorum, Closed }
public sealed record CharterSeat(Guid Member, CharterVoice Ground)
{
    public bool Consents() => Ground is not (CharterVoice.Objects or CharterVoice.ProtectsSeat);
}
public sealed record CharterClosure(EventId Record, CharterEnd Reason);

/// <summary>One decision of the outgoing body. The notice interval never
/// changes the active constitution or reassigns an existing paid job.</summary>
public sealed record CharterMotion(OrganizationId Owner, CharacterId Chair, GovernanceKind From,
    GovernanceKind To, DateOnly Submitted, int Number, CharterSeat[] Seats, bool Immediate,
    CharterClosure? Closed = null)
{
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
        return new HistoricalEvent(new(new Guid(CupPartners.Draw(line).AsSpan(0,16))),Submitted,
            Approved()?Adopted:Declined,
            FormattableString.Invariant($"{From} → {To}. For {Support()} of {Seats.Length}. Required {Required()}."),
            [Owner.Value,Chair.Value,..Seats.Where(s=>s.Member!=Chair.Value).Select(s=>s.Member)])
            { RestrictedTo=[Owner],Provenance=DataProvenance.Simulated };
    }
}

public sealed partial class WorldState
{
    public List<CharterMotion> CharterMotions { get; } = [];
}
