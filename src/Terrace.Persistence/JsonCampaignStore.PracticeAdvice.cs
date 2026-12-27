using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePracticeAdvice(WorldState world,int version)
    {
        var entries=world.History.Where(h=>h.Type==PracticeConversation.Evidence).ToArray();
        if (entries.Length==0 && version==PracticeAdviceVersion || entries.Length>0 && version<PracticeAdviceVersion)
            throw new InvalidDataException("A practice conversation requires its save version.");
        if (entries.Length==0) return;
        var seen=new HashSet<EventId>();
        foreach(var h in entries)
        {
            if (h.RelatedEntityIds.Count!=7 || h.Date>world.CurrentDate ||
                IndependentRole.Find(world,new(h.RelatedEntityIds.ElementAt(0)),new(h.RelatedEntityIds.ElementAt(1))) is not { } role ||
                !seen.Add(role.Admission) || PracticeConversation.At(world,role,h.Date) is not { } advice)
                throw new InvalidDataException("A practice conversation needs one real shift and an admitted apprentice.");
            var proof=advice.Entry(h.Description==nameof(PracticeReply.LearnerLeads));
            int first=world.History.FindIndex(e=>e.Id==advice.Attendance);
            int index=world.History.IndexOf(h);
            var practice=role.Practice(world);
            if (first<0 || first>=index || practice.Length==2 &&
                world.History.FindIndex(e=>e.Id==practice[1].Outcome!.HistoryId)<=index ||
                h.Id!=proof.Id || h.Description!=proof.Description || h.RestrictedTo==null ||
                !h.RestrictedTo.SequenceEqual(proof.RestrictedTo!) || h.Provenance!=proof.Provenance ||
                !h.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("The private reply must match the two named people and the attendance record.");
        }
    }
}
