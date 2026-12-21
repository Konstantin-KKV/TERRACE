using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    /// <summary>The host's next paid evening may instead seat a returning pupil.
    /// Only an evening with the actual Northport guest can be offered as a show.</summary>
    public IReadOnlyList<GuestPrintOffer> GuestPrintOffers(OrganizationId host)
    {
        if (_world.PrintStay is not { } stay || stay.Host != host || _world.StandDesigns.Count == 0 ||
            NextSharedEvening(host) is not { } night || night.ExpectedParticipants < night.Required ||
            !night.Funding.Any(f => f.FundId == null && f.UnavailableReason == null)) return [];
        var group = GetOrganization(host);
        var day = _world.CurrentDate;
        var (roster,_) = CommunityVenueRoster(group,CommunityEventKind.Culture,night.Date,CommunityEventScale.Local,day,out _);
        if (!roster.Contains(PrintResidency.Guest) ||
            _world.Characters[PrintResidency.Guest].Locality != _world.Cities[DepotPlacement.Destination].Name) return [];

        var used = _world.GuestShows.Select(show => show.Offer.Design).ToHashSet();
        var crew = MatchdayRoster(group).ToHashSet();
        var drawings = _world.StandDesigns.Where(d => d.OwnerId == host && d.DesignerId is { } author &&
            crew.Contains(author) && d.Revisions.Count > 0 && !used.Contains(d.Id) && !_world.FiledProject(d.Id.Value)).ToArray();
        if (drawings.Length == 0) return [];
        var wanted = drawings.Select(d => d.Revisions[0].HistoryId).ToHashSet();
        var receipts = _world.History.Where(h => wanted.Contains(h.Id)).ToLookup(h => h.Id);
        var offers = new List<GuestPrintOffer>(drawings.Length);
        foreach (var drawing in drawings)
        {
            var proof = receipts[drawing.Revisions[0].HistoryId].ToArray();
            if (proof is [var created] &&
                GuestPrintOffer.Review(_world,stay,drawing,created,day,night.Date,night.Cost) is { } offer)
                offers.Add(offer);
        }
        return offers;
    }

    public GuestShow BookGuestPrint(GuestPrintOffer offer, bool permitLocalPrint)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (!permitLocalPrint || !GuestPrintOffers(offer.Host).Contains(offer))
            throw new InvalidOperationException("Review the original, host, crossing, guest and date, then allow one local print.");
        var host = GetOrganization(offer.Host);
        var night = PreviewCommunityEvent(offer.Host,CommunityEventKind.Culture,CommunityEventScale.Local,offer.Date);
        var cash = night.Funding.Single(f => f.FundId == null);
        if (cash.UnavailableReason != null || night.Cost != offer.Cost)
            throw new InvalidOperationException("The evening is no longer available at the reviewed price.");
        var session = WriteCommunityEvent(host,CommunityEventScale.Local,night,cash,null,[GuestShow.Marker,offer.Seal]);
        var show = new GuestShow(offer,session.Id,default);
        var permit = AddRestrictedHistory(GuestShow.Permit,GuestShow.PermissionText,[offer.Host],
            show.PermitLinks(_world.PrintStay!,session));
        show = show with { Permission = permit.Id };
        _world.GuestShows.Add(show);
        return show;
    }

    private void ResolveGuestShow(CommunityEvent night)
    {
        if (night.Outcome is not { } result || _world.PrintStay is not { } stay || stay.Host != night.OrganizationId ||
            night.Kind != CommunityEventKind.Culture || _world.GuestShows.Count == 0) return;
        int i = _world.GuestShows.FindLastIndex(s => s.Session == night.Id && s.Outcome == null);
        if (i < 0) return;
        var show = _world.GuestShows[i];
        var shown = GuestShow.Delivered(result);
        var links = show.ResultLinks(stay,result);
        var report = show.Report(_world,stay,night);
        var paper = shown ? AddHistory(night.EventDate,GuestShow.Published,report,links)
            : AddRestrictedHistory(GuestShow.Missed,report,[show.Offer.Host],links);
        _world.GuestShows[i] = show with { Outcome = new GuestShowResult(shown,paper.Id) };
        if (shown) AddMemories([PrintResidency.Guest,show.Offer.Designer],paper,report,3,true);
    }
}
