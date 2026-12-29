using Terrace.Core;

namespace Terrace.Simulation;

public sealed record LiningOffer(CityInvitation Shift, RepairLining Work, int Condition, decimal Price)
{
    public decimal After => RepairLining.WithLining(Price);
}

public sealed record LiningRecord(EventId Source, int Condition, decimal Price, BannerRestoration? Bill, bool Fits);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<LiningOffer> ExhibitionTasks()
    {
        if (_world.Career is not { IsPersonalMode:true } ||
            CurrentCityInvitation() is not { Blocked: null, Visit: { Activity: CityActivity.Exhibition, Venue: { } door } visit } shift ||
            MuseumExhibitionsOf(visit.Group).FirstOrDefault(e=>e.Id.Value==door && e.ClosedOn==null) is not {} open)
            return [];
        var offers = new List<LiningOffer>();
        foreach (var id in open.ArtifactIds)
        {
            if (_world.Banners.FirstOrDefault(b=>b.OwnerId==visit.Group && b.Id.Value==id) is not
                { Status: BannerStatus.Active, Condition: >0 and <100, Bookings.Count:0 } cloth ||
                cloth.Appearances.LastOrDefault() is not {} use || use.ConditionAfter!=cloth.Condition ||
                ReadyLining(cloth) != null) continue;
            var price = RepairLining.Price(cloth.Cost,cloth.Condition);
            if (price > RepairLining.WithLining(price))
                offers.Add(new(shift,new(visit.Group,cloth.Id,open.Id,use.HistoryId),cloth.Condition,price));
        }
        return offers;
    }

    public HistoricalEvent CutExhibitionLining(LiningOffer expected)
    {
        if (!ExhibitionTasks().Contains(expected))
            throw new InvalidOperationException("Recheck the original cloth, opening and shift.");
        var work = expected.Work;
        var banner = GetBanner(work.Item);
        AnswerCityInvitation(expected.Shift,true);
        return AddRestrictedHistory(RepairLining.Evidence,work.Summary(banner.Name,expected.Condition),
            [work.Group],work.References());
    }

    // A personal reply belongs only to its visitor. The group's evidence has
    // neither the identity of the worker nor the linked private receipt.
    public BannerArtifact? ClothWorkedAt(CityVisit visit)
    {
        if (CityReply(visit) is not { Type: CityVisit.FollowUp } reply) return null;
        int pos = _world.History.FindLastIndex(h=>h.Id==reply.Id)+1;
        if (pos<=0 || pos>=_world.History.Count || RepairLining.Read(_world.History[pos]) is not { } work ||
            work.Group!=visit.Group || work.Exhibition.Value!=visit.Venue) return null;
        return GetBanner(work.Item);
    }

    public LiningRecord? ExhibitionWorkOf(BannerArtifact cloth, EventId show)
    {
        if (_world.SelectedOrganizationId!=cloth.OwnerId || _world.Career?.IsPersonalMode==true) return null;
        var note = _world.History.FindLast(h => h.Type==RepairLining.Evidence && RepairLining.Read(h) is { } work &&
            work.Item==cloth.Id && work.Exhibition==show && work.Group==cloth.OwnerId);
        if (note==null) return null;
        var wear = RepairLining.Read(note)!.Wear;
        var grade = cloth.Appearances.First(a=>a.HistoryId==wear).ConditionAfter;
        var bill = cloth.Restorations.FirstOrDefault(b=>b.Lining==note.Id);
        return new(note.Id,grade,RepairLining.Price(cloth.Cost,grade),bill,
            cloth.Status==BannerStatus.Active && ReadyLining(cloth)==note.Id);
    }

    private EventId? ReadyLining(BannerArtifact cloth)
    {
        if (cloth.Condition>=100 || cloth.Appearances.LastOrDefault() is not {} use) return null;
        return _world.History.FindLast(h => h.Type==RepairLining.Evidence && RepairLining.Read(h) is { } work &&
            work.Item==cloth.Id && work.Group==cloth.OwnerId && work.Wear==use.HistoryId)?.Id;
    }
}
