using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Test the authority on the starting day, never a later replacement vote.
    private static bool ConsistentStandStart(WorldState world,PersonalCareer career,SupporterStart start)
    {
        if(world.CircuitOrigin?.Key!=StandCompact.Circuit || start.Group is not {} id ||
           start.Status is null or MembershipStatus.Candidate or MembershipStatus.InactiveMember) return false;
        if(start.Route==StartingRoute.OverseasArchivist)
            return start.Person==ArchiveLetter.Curator && world.OverseasRoom() is {} room &&
                room.BranchOrganizationId==id && room.FoundedOn<=career.StartedOn;
        var opening=world.StandMinutes.LastOrDefault(m=>m.Group==id && m.On<career.StartedOn);
        var positions=world.StandMinutes.Where(m=>m.Group==id && m.On==career.StartedOn)
            .Select(m=>m.Result).ToHashSet();
        if(opening!=null) positions.Add(opening.Result);
        if(positions.Count==0) return false;
        return start.Route switch
        {
            StartingRoute.DormantMember=>positions.Contains(StandPosition.Dormant),
            StartingRoute.RevivalOrganizer=>positions.Any(p=>p is StandPosition.Boycotting or StandPosition.Divided
                or StandPosition.Recovering or StandPosition.Dormant),
            StartingRoute.YoungCreator=>world.Characters.TryGetValue(start.Person,out var artist) &&
                artist.Age(career.StartedOn) is >=16 and <=25,
            _=>false
        };
    }

    private static void ValidateOpeningShift(WorldState world,int version)
    {
        var proof=world.History.Where(r=>r.Type==OpeningPartner.Evidence).ToArray();
        if(world.Career is not {} c || !c.Commitments.Any(a=>a.OpeningPair!=null))
        {
            if(proof.Length!=0) throw new InvalidDataException("A private opening shift has lost its receipt.");
            return;
        }
        if(version<StandOpeningVersion || c.StartAs is not {} start || !start.IsStandOpening() ||
           c.Commitments.Where(a=>a.OpeningPair!=null).ToArray() is not [var work] ||
           work!=c.Commitments.FirstOrDefault(a=>a.Kind==CareerCommitmentKind.HelpGroup) ||
           work.Partner!=null || work.Hours!=3 || work.OrganizationId!=start.Group ||
           work.On.DayNumber-c.StartedOn.DayNumber is <1 or >=OpeningPartner.Days ||
           work.OpeningPair is not {} pair || pair.Cost is not (1 or 2) || !start.CanPair(pair.Peer) ||
           !c.Commitments.TakeWhile(a=>a!=work).Any(a=>a.RecordId==pair.Conversation &&
               a.Kind==CareerCommitmentKind.MeetSupporter && a.Counterpart==pair.Peer &&
               a.OrganizationId==start.Group && a.On>=c.StartedOn && a.On<work.On) ||
           c.Commitments.TakeWhile(a=>a!=work).Any(a=>a.On==work.On && a.Counterpart==pair.Peer) ||
           c.Commitments.Any(a=>a.On==work.On && a.Counterpart==pair.Peer && a.Kind==CareerCommitmentKind.MeetSupporter) ||
           proof is not [var row])
            throw new InvalidDataException("Invalid first shift or meeting.");
        var expected=pair.Entry(c,work);
        if(row.Id!=expected.Id || row.Date!=expected.Date || row.RestrictedTo is not {Count:0} ||
           row.Description!=expected.Description || row.Provenance!=expected.Provenance ||
           !row.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
            throw new InvalidDataException("Invalid opening shift evidence.");
    }
}
