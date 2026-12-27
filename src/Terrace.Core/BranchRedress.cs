namespace Terrace.Core;

/// <summary>The groups remain independent. Only the original objection is settled.
/// A private agreement references the conversation, the later match and both payments.</summary>
public static class BranchRedress
{
    public const string Full="SeparationRepaid";
    public const string Half="SeparationCompromise";
    public const string Category="Voluntary settlement after separation";
    public const int ReviewDays=90;
    public const int DaysAfterMatch=1;

    public static bool Signed(HistoricalEvent h)=>h.Type is Full or Half;
    public static decimal Payment(BranchSplit split,bool compromise) =>
        compromise ? decimal.Round(split.SettledAmount/2,2,MidpointRounding.AwayFromZero) : split.SettledAmount;

    public static bool Discussion(HistoricalEvent h,RegionalBranch link) =>
        h.Type=="OpenMeetingHeld" && h.RelatedEntityIds.Count==3 &&
        h.RelatedEntityIds.Take(2).ToHashSet().SetEquals([link.ParentId.Value,link.BranchOrganizationId.Value]);

    public static bool JointWork(Choreography work,RegionalBranch link) =>
        work.Partner is { } partner &&
        (work.OrganizationId==link.BranchOrganizationId && partner.OrganizationId==link.ParentId ||
         work.OrganizationId==link.ParentId && partner.OrganizationId==link.BranchOrganizationId) &&
        work.Outcome is {Result:ChoreographyResult.Complete,OrganizerParticipants.Count:>0,PartnerParticipants.Count:>0};

    public static HistoricalEvent Receipt(RegionalBranch link,RelationshipFact objection,EventId talk,EventId work,
        DateOnly day,bool compromise,Guid? paid,Guid? received)
    {
        var ids=new List<Guid>{link.BranchOrganizationId.Value,link.ParentId.Value,link.Split!.HistoryId.Value,
            objection.Id.Value,talk.Value,work.Value};
        if(paid is { } debit && received is { } credit) ids.AddRange([debit,credit]);
        var type=compromise?Half:Full;
        var key=FormattableString.Invariant($"terrace/separation/1/{type}/{day.DayNumber}/")+
            string.Join("/",ids.Select(id=>id.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),day,type,
            "The two groups settled their separation dispute after a meeting and a joint display.",ids)
            { RestrictedTo=[link.ParentId,link.BranchOrganizationId],Provenance=DataProvenance.Simulated };
    }
}
