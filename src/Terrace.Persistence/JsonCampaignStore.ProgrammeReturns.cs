using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateProgrammeReturns(WorldState world)
    {
        var entries=world.History.Where(h=>ProgrammeReturn.IsRecord(h.Type)).ToArray();
        if(entries.Length==0) return;
        var events=world.CommunityEvents.ToLookup(e=>e.Id.Value);
        var used=new HashSet<EventId>();
        var pending=new HashSet<CommunityEventId>();
        foreach(var row in entries)
        {
            var paid=row.Type==ProgrammeReturn.Chosen;
            if(row.RelatedEntityIds.Count<6 || events[row.RelatedEntityIds.ElementAt(1)].ToArray() is not [var meeting] ||
                ProgrammeReturn.For(world,meeting.OrganizationId,meeting.ScheduledOn,meeting.Id) is not { } pair ||
                meeting.Kind!=CommunityEventKind.Culture && meeting.Kind!=pair.Learned ||
                (paid ? !used.Add(pair.Lesson) || meeting.Outcome!=null && !pending.Add(meeting.Id)
                    : meeting.Outcome==null || !pending.Remove(meeting.Id)))
                throw new InvalidDataException("A programme handover needs the original lesson and a unique reservation.");
            var expected=pair.Entry(meeting,!paid);
            if(row.Id!=expected.Id || row.Type!=expected.Type || row.Date!=expected.Date ||
                row.RestrictedTo is not {Count:1} || !row.RestrictedTo.Contains(meeting.OrganizationId) ||
                row.Description!=expected.Description || row.Provenance!=expected.Provenance ||
                !row.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("The selected programme, hosts or attendance changed.");
        }
        if(pending.Count!=0) throw new InvalidDataException("Missing programme verdict.");
    }
}
