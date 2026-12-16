using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateIndependentRoles(WorldState world,int version)
    {
        var entries=world.History.Where(h=>IndependentRole.IsRecord(h.Type)).ToList();
        if (entries.Count==0 && version==IndependentRoleVersion || entries.Count>0 && version<IndependentRoleVersion)
            throw new InvalidDataException("The apprenticeship format and work records must agree.");
        if (entries.Count==0) return;
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id) => order[id].Count()==1 ? order[id].First() : -1;
        void Require(HistoricalEvent expected,EventId after)
        {
            if (At(after)<0 || At(expected.Id)<=At(after) || entries.Find(h=>h.Id==expected.Id) is not { } entry ||
                entry.Provenance!=DataProvenance.Simulated || entry.Date!=expected.Date || entry.Type!=expected.Type ||
                entry.Description!=expected.Description || entry.RestrictedTo==null ||
                !entry.RestrictedTo.SequenceEqual(expected.RestrictedTo!) ||
                !entry.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("An apprentice needs a specific private record and admission.");
            entries.Remove(entry);
        }
        foreach (var bid in world.MembershipCandidacies)
        {
            if (IndependentRole.From(world,bid) is not { } role ||
                !entries.Any(h=>h.Id==role.Receipt().Id)) continue;
            var start=role.Receipt();
            Require(start,role.Admission);
            var practice=role.Practice(world);
            if (practice.Length<2) continue;
            if (!world.Characters[role.Learner].Skills.Contains(role.Interest) ||
                At(practice[0].Outcome!.HistoryId)<=At(start.Id) ||
                At(practice[1].Outcome!.HistoryId)<=At(practice[0].Outcome!.HistoryId))
                throw new InvalidDataException("Independent work needs two later attended fixtures.");
            Require(role.Receipt(practice),practice[1].Outcome!.HistoryId);
        }
        if (entries.Count!=0) throw new InvalidDataException("Orphaned or premature apprentice record.");
    }
}
