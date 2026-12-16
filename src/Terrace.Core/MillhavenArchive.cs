namespace Terrace.Core;

/// <summary>A prospective reader is nominated through the ordinary admissions process.
/// Only a named programme may be consulted across the parent/branch boundary.</summary>
public sealed record MillhavenArchive(OrganizationId Branch,DateOnly Filed,EventId Nomination,EventId Record)
{
    public const string Evidence="MillhavenArchiveRequest";
    public static readonly CharacterId Applicant=new(Guid.Parse("7a180000-0000-0118-0000-000000000001"));
    public static Character Resident()=>new(Applicant,"Liv Halm",new(2031,3,7),HarbourLease.Northport)
        {Locality=InterruptedSeason.Town.Name,Provenance=DataProvenance.Fictional,Skills=[CharacterSkill.Logistics]};
    public static DateOnly Anniversary(WorldState world)=>world.MillhavenLetters[0].On.AddYears(ArchiveCustody.Years);
    public HistoricalEvent Paper(WorldState world,RegionalBranch branch)=>new(Record,Filed,Evidence,
        "Liv Halm applied to study Erik Vale's account of the move from Northport to Millhaven.",
        [Branch.Value,Applicant.Value,PrintResidency.Guest.Value,Nomination.Value,branch.FoundingHistoryId.Value,
            world.Interruption!.Notice.Value,world.Homecoming!.Record.Value,world.MillhavenLetters[0].Record.Value])
        {RestrictedTo=[Branch]};
}

public sealed partial class WorldState
{
    public MillhavenArchive? ArchiveRequest {get;set;}

    public bool CanBorrowProgramme(OrganizationId group,CommunityEvent old,DateOnly on) =>
        ArchiveRequest is { } loan && loan.Branch==group && loan.Filed<=on &&
        old.OrganizationId==HarbourLease.Assembly && MillhavenLetters.Count==2 &&
        old.Id==MillhavenLetters[0].Evening &&
        RegionalBranches.Any(b=>b.BranchOrganizationId==group && b.ParentId==HarbourLease.Assembly &&
            b.SiteId==MillhavenLetter.Site && b.FoundedOn<=loan.Filed && (b.Split==null || b.Split.On>=on));
}
