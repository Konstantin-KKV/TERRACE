using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public sealed record AssemblyTerms(OrganizationId From,OrganizationId Host,DateOnly Day,EventId Closure,
    EventId Intake,CharacterId[] Volunteers,CharacterId[] Leaving,CharacterId Chair,GovernanceKind Rule,
    GuestVote[] Votes,int Required,decimal Treasury,int Copies)
{
    public int Support()=>Votes.Where(v=>v.Supports).Sum(v=>v.Weight);
    public bool Accepted()=>Required>0 && Support()>=Required;
    public bool Matches(AssemblyTerms other)=>this with { Volunteers=other.Volunteers,Leaving=other.Leaving,Votes=other.Votes }==other &&
        Volunteers.SequenceEqual(other.Volunteers) && Leaving.SequenceEqual(other.Leaving) && Votes.SequenceEqual(other.Votes);
}

// The old identity remains the custodian of its physical collection. Only the
// approved volunteers and unrestricted balance cross to the existing host.
public sealed record AssociationUnion(AssemblyTerms Terms, Guid? Debit,Guid? Credit, EventId[] Departures,EventId[] Entries)
{
    public const string Accepted="AssociationMerged", Refused="AssociationUnionDeclined", Category="Association consolidation";
    public HistoricalEvent Paper()
    {
        var t=Terms;
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        Guid[] links=[t.From.Value,t.Closure.Value,t.Host.Value,t.Intake.Value,t.Chair.Value,
            ..t.Volunteers.Select(c=>c.Value),..Departures.Select(e=>e.Value),..Entries.Select(e=>e.Value),
            ..Debit is {} debit && Credit is {} credit ? new[]{debit,credit} : Array.Empty<Guid>()];
        var text=FormattableString.Invariant($"Joint assembly · {t.Support()}/{t.Required} · {Entries.Length} entrants · {t.Copies} held");
        return new HistoricalEvent(id,t.Day,t.Accepted() ? Accepted : Refused,text,links)
            { RestrictedTo=[t.From,t.Host],Provenance=DataProvenance.Simulated };
    }
}

public sealed partial class WorldState
{
    public List<AssociationUnion> Unions { get; }=[];
    public AssociationUnion? MergedInto(OrganizationId id)=>Unions.Find(u=>u.Terms.From==id && u.Terms.Accepted());
}
