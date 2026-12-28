using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateOpening(WorldState world,int version)
    {
        var notices=world.History.Where(h=>h.Type==CampaignOpening.Filed).ToArray();
        if(world.Opening==null && notices.Length==0 && version!=OpeningVersion) return;
        if(version<OpeningVersion || world.Opening is not {} start || notices is not [var paper] ||
            !Enum.IsDefined(start.Kind) || start.Day>world.CurrentDate || start.Day<StandCompact.Epoch ||
            !world.Organizations.TryGetValue(start.Group,out var group) || group.ClubId!=start.Club ||
            !world.Characters.ContainsKey(start.Recorder) || start.Active<1 || start.Inactive<0 || start.Cash<0)
            throw new InvalidDataException("Invalid opening register.");
        var proof=start.Paper();
        if(paper.Id!=proof.Id || paper.Date!=start.Day || paper.Description!=proof.Description ||
            !paper.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) || paper.Provenance!=proof.Provenance ||
            paper.RestrictedTo is not {Count:1} || !paper.RestrictedTo.Contains(group.Id) ||
            IndexFor(world).History[proof.Id].Count!=1)
            throw new InvalidDataException("Opening figures or readers changed.");
        var records=world.History.TakeWhile(h=>h.Id!=paper.Id).ToArray();
        if(start.Source is {} source && !records.Any(h=>h.Id==source && h.Date<=start.Day))
            throw new InvalidDataException("Missing evidence before scenario handover.");
        bool valid=start.Kind switch
        {
            OpeningKind.Lock or OpeningKind.FirstSeason=>
                StandCompact.Charters.TryGetValue(start.Group,out var charter) &&
                charter.Slot==(start.Kind==OpeningKind.Lock ? 302 : 305) &&
                start.Source==charter.Opening().Evidence().Id && start.Day==StandCompact.Epoch,
            OpeningKind.Drummers=>start.Group.Value==Guid.Parse("20000000-0000-0001-0000-000000000003") &&
                start.Cash==64 && start.Active==3 && start.Source==null && start.Day==StandCompact.Epoch,
            OpeningKind.Berlin=>world.RegionalBranches.Any(b=>b.BranchOrganizationId==start.Group &&
                b.ParentId==ArchiveLetter.Home.Group && b.FoundingHistoryId==start.Source && b.FoundedOn==start.Day),
            OpeningKind.NorthBank=>world.OldEnd is {} plan && plan.First.Group==start.Group && plan.Notice==start.Source,
            OpeningKind.Tidegate=>start.Group.Value==Guid.Parse("20000000-0000-0001-0000-000000000002") &&
                start.Active==20 && start.Inactive==12 && start.Source!=null && start.Day==StandCompact.Epoch &&
                records.Count(h=>h.Type=="MembershipChanged" && h.RelatedEntityIds.Contains(start.Group.Value) &&
                    RosterTransition.ReadBody(h.Description)?.Change.To==MembershipStatus.InactiveMember)==12,
            _=>false
        };
        if(!valid) throw new InvalidDataException("Opening conditions contradict the campaign record.");
    }
}
