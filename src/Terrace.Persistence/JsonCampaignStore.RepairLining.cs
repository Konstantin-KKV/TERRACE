using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Run after ValidateCityVisits has authenticated the private reply, invitation,
    // host's group and actual HelpGroup work for the same open exhibition.
    private static void ValidateLinings(WorldState world, int version)
    {
        var labels = world.History.Where(h=>h.Type==RepairLining.Evidence).ToArray();
        var invoices = world.Banners.SelectMany(b=>b.Restorations).Where(r=>r.Lining.HasValue).ToArray();
        if (labels.Length == 0)
        {
            if (version==LiningVersion || invoices.Length!=0 || world.History.Exists(h=>
                h.Type==BannerRestoration.HistoryType && h.RelatedEntityIds.Count>3))
                throw new InvalidDataException("A lining needs the preparation receipt.");
            return;
        }
        if (version<LiningVersion || world.Career?.CityVisits is not { } visits)
            throw new InvalidDataException("Missing exhibition visit for a lining.");
        var positions = world.History.Select((h,i)=>(h.Id,i)).ToDictionary(x=>x.Id,x=>x.i);
        int At(EventId id) => positions.TryGetValue(id,out var i) ? i :
            throw new InvalidDataException("Unknown source of exhibition work.");
        var seenWear = new HashSet<EventId>();
        var seenPayments = new HashSet<Guid>();
        foreach (var label in labels)
        {
            int put = At(label.Id);
            if (RepairLining.Read(label) is not {} work || !seenWear.Add(work.Wear) || put==0 ||
                label.RestrictedTo is not { Count:1 } audience || !audience.Contains(work.Group) ||
                world.History[put-1] is not { Type: CityVisit.FollowUp } shift || shift.Date!=label.Date ||
                !visits.Any(v=>v.Activity==CityActivity.Exhibition && v.On==label.Date && v.Group==work.Group &&
                    v.Venue==work.Exhibition.Value && shift.RelatedEntityIds.ElementAt(2)==v.Receipt.Value) ||
                world.History[At(work.Exhibition)] is not { Type:"MuseumExhibitionOpened" } show ||
                !show.RelatedEntityIds.Skip(1).Contains(work.Item.Value) ||
                world.Banners.Find(b=>b.Id==work.Item && b.OwnerId==work.Group) is not {} cloth ||
                cloth.Appearances.FirstOrDefault(a=>a.HistoryId==work.Wear) is not { ConditionAfter: >0 and <100 } use ||
                At(use.HistoryId)>=put || label.Description!=work.Summary(cloth.Name,use.ConditionAfter))
                throw new InvalidDataException("Invalid exhibition work or mismatched cloth.");

            var price = RepairLining.Price(cloth.Cost,use.ConditionAfter);
            if (price<=RepairLining.WithLining(price) ||
                cloth.Trail.Any(a=>At(a.HistoryId)>At(work.Wear) && At(a.HistoryId)<put &&
                    a.Kind is BannerProvenanceKind.Displayed or BannerProvenanceKind.Restored or BannerProvenanceKind.Retired))
                throw new InvalidDataException("Lining cut for an obsolete condition.");

            var next = cloth.Trail.FirstOrDefault(a=>At(a.HistoryId)>put && a.Kind is
                BannerProvenanceKind.Displayed or BannerProvenanceKind.Restored or BannerProvenanceKind.Retired);
            if (next?.Kind!=BannerProvenanceKind.Restored) continue;
            var bill = cloth.Restorations.FirstOrDefault(r=>r.HistoryId==next.HistoryId);
            if (bill==null || bill.Lining!=label.Id || bill.Cost!=RepairLining.WithLining(price) ||
                bill.PreviousCondition!=use.ConditionAfter || !seenPayments.Add(bill.TransactionId) ||
                !world.History[At(bill.HistoryId)].RelatedEntityIds.SequenceEqual(
                    new[]{work.Item.Value,work.Group.Value,bill.TransactionId,label.Id.Value}) ||
                !world.History.Take(At(bill.HistoryId)).Any(h=>h.Type=="MuseumExhibitionClosed" &&
                    h.RelatedEntityIds.LastOrDefault()==work.Exhibition.Value && At(h.Id)>put))
                throw new InvalidDataException("Repair claimed the wrong preparation.");
        }
        if (invoices.Length!=seenPayments.Count || world.History.Count(h=>
            h.Type==BannerRestoration.HistoryType && h.RelatedEntityIds.Count>3)!=invoices.Length)
            throw new InvalidDataException("Extra lining claim.");
    }
}
