using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateAnniversaries(WorldState world)
    {
        if(!world.History.Any(AnniversaryOffer.Tagged)) return;
        var index=IndexFor(world);
        var sessions=world.CommunityEvents.ToLookup(s=>s.SchedulingHistoryId);
        var years=new HashSet<(OrganizationId,DateOnly)>();
        foreach(var receipt in world.History.Where(AnniversaryOffer.Tagged))
        {
            var ids=receipt.RelatedEntityIds.ToArray();
            if(ids.Length!=9 || sessions[receipt.Id].Take(2).ToArray() is not [{ } item] ||
                receipt.Provenance!=DataProvenance.Simulated || receipt.Date!=item.ScheduledOn ||
                receipt.RestrictedTo is not { Count:1 } || !receipt.RestrictedTo.Contains(item.OrganizationId) ||
                ids[0]!=item.Id.Value || ids[1]!=item.OrganizationId.Value || ids[2]!=item.TransactionId ||
                FoundingDay.For(world,item.OrganizationId) is not { } origin || ids[4]!=origin.Source.Value ||
                index.History[origin.Source] is not [{ } source] || source.Date!=origin.Founded ||
                !source.RelatedEntityIds.Contains(ids[1]) || !world.Characters.ContainsKey(new(ids[5])) ||
                !origin.CanPlan(item.ScheduledOn,item.EventDate) || origin.Next(receipt.Date) is not { } birthday ||
                !years.Add((origin.Group,birthday)) || item.FundId!=null || item.Scale!=CommunityEventScale.Local ||
                item.Kind is not (CommunityEventKind.Culture or CommunityEventKind.Charity) ||
                item.Kind==CommunityEventKind.Charity && item.EventDate.DayNumber-receipt.Date.DayNumber<3 ||
                ids[8]!=AnniversaryOffer.Receipt(origin,new(ids[5]),receipt.Date,item.EventDate,
                    item.Kind,item.Cost,item.RequiredParticipants,ids[6],ids[7]) ||
                (item.Outcome!=null)!=(item.EventDate<=world.CurrentDate) ||
                item.Outcome==null && ids[7]!=AnniversaryOffer.Place(item.Venue))
                throw new InvalidDataException("A founding anniversary no longer matches its charter, date or private receipt.");

            if(item.Outcome is { } result && (index.History[result.HistoryId] is not [{ } report] ||
                report.Date!=item.EventDate || !report.RelatedEntityIds.Take(2).SequenceEqual(ids.Take(2)) ||
                !report.Description.Contains(item.Venue,StringComparison.Ordinal)))
                throw new InvalidDataException("The anniversary report belongs to a different gathering.");
        }
    }
}
