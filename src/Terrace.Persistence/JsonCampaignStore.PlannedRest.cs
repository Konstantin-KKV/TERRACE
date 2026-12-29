using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateRestPlans(WorldState world,int version)
    {
        var career=world.Career;
        var plans=career?.RestPlans;
        var records=world.History.Where(h=>h.Type is PlannedRest.Evidence or PlannedRest.Released or PlannedRest.Missed)
            .ToArray();
        if (plans==null)
        {
            if (version==PlannedRestVersion || records.Length!=0)
                throw new InvalidDataException("A rest plan is missing.");
            return;
        }
        if (plans.Count==0 || version<PlannedRestVersion || career==null)
            throw new InvalidDataException("Invalid rest plan format.");
        var proof=records.Select(h=>h.Id).ToHashSet();
        var index=IndexFor(world);
        var actions=career.Activities.Where(a=>a.Kind==PersonalActionKind.Rest).ToLookup(a=>a.RecordId);
        var start=career.StartedOn;
        var now=world.CurrentDate;
        void Require(HistoricalEvent expected)
        {
            if (index.History[expected.Id] is not [{RestrictedTo.Count:0} entry] ||
                entry.Type!=expected.Type || entry.Description!=expected.Description || entry.Date!=expected.Date ||
                entry.Provenance!=expected.Provenance || !entry.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                entry.Type!="PersonalActivity" && !proof.Remove(entry.Id))
                throw new InvalidDataException("The private receipt does not match the rest plan.");
        }
        for (int i=0;i<plans.Count;i++)
        {
            var p=plans[i];
            if (p==null || p.Number!=i+1 || p.Booked<start || p.Booked>now || p.On.DayNumber-p.Booked.DayNumber is <1 or >6 ||
                p.Result!=RestOutcome.Taken && (p.Before.HasValue || p.After.HasValue))
                throw new InvalidDataException("Invalid or overlapping rest dates.");
            Require(p.Reservation(career));
            if (p.Result==null)
            {
                if (p.On<=now || p.Closed!=null || i!=plans.Count-1)
                    throw new InvalidDataException("Past or overlapping rest without a result.");
                continue;
            }
            if (!Enum.IsDefined(p.Result.Value) || p.Closed is not { } day || day>now || day<p.Booked ||
                (p.Result==RestOutcome.Released ? day>=p.On : day!=p.On))
                throw new InvalidDataException("Invalid closure of a rest plan.");
            start=day;
            var receipt=p.Receipt(career)!;
            Require(receipt);
            if (p.Result!=RestOutcome.Taken) continue;
            if (p.Before is not (>=0 and <=100) || p.After!=PlannedRest.Recover(p.Before.Value) ||
                actions[receipt.Id].SingleOrDefault() is not {Hours:PlannedRest.Hours,TransactionId:null,ReportNumber:null} done ||
                done.On!=day)
                throw new InvalidDataException("Missing two-hour rest or inconsistent recovery.");
        }
        if (proof.Count!=0) throw new InvalidDataException("Unclaimed rest plan or release.");
    }
}
