namespace Terrace.Core;

/// <summary>A group-visible application for a new hearing. The two personal
/// visits that qualified the signers remain private in the career book.</summary>
public sealed record StandPetition(OrganizationId Group,EventId Previous,CharacterId Proposer,
    CharacterId Second,PolicyPosition Side)
{
    public const int Days=90;
    public Guid[] References(PolicyDisputeId id)=>[id.Value,Group.Value,Previous.Value,Proposer.Value,Second.Value];
    public string Caption()=>$"Stand review · {Side} · {Proposer.Value:N} + {Second.Value:N} · {Previous.Value:N}";

    public bool Met(PersonalCareer career,DateOnly today,Func<EventId,bool> earlier) =>
        career.CharacterId==Proposer && career.Commitments.Where(c=>c.Kind==CareerCommitmentKind.MeetSupporter &&
            c.OrganizationId==Group && c.Counterpart==Second && today.DayNumber-c.On.DayNumber is >=0 and <Days &&
            earlier(c.RecordId)).Select(c=>c.On).Distinct().Take(2).Count()==2;
}
