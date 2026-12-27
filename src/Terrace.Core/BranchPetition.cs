namespace Terrace.Core;

/// <summary>The applicant pays for the meeting whether or not neighbours
/// volunteer. The ordinary branch history remains the authority for the vote.</summary>
public sealed record BranchPetition(string Site,BranchAutonomy Terms,EventId Service,Guid Payment,OrganizationId? Branch)
{
    public const decimal Cost=6m;
    public const int Hours=3, ServiceDays=90;
    public const string Fee="Branch meeting", Caption="Local branch petition";

    public HistoricalEvent Entry(PersonalCareer career,OrganizationId parent,DateOnly day,Guid result)
    {
        var key=FormattableString.Invariant($"terrace/found/1/{career.StartedId.Value:N}/{parent.Value:N}/{day.DayNumber}/{Site}/{Terms}/{Service.Value:N}/{Payment:N}/{Branch?.Value:N}/{result:N}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),day,"CareerCommitment",Caption,
            [career.CharacterId.Value,parent.Value,result,Service.Value,Payment])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}
