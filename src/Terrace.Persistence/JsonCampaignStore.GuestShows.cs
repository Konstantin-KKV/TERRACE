using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Load only after the crossing, residency, workshop, commissioned drawings and
    // paid events have passed their own checks. Never infer earlier permission
    // from today's roster, a souvenir or the identity of the current editor.
    private static void LoadGuestShows(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.GuestShows is not { Count: > 0 } shows)
        {
            if (snapshot.GuestShows != null || snapshot.FormatVersion == GuestShowVersion ||
                world.History.Any(GuestShow.Related))
                throw new InvalidDataException("A guest print approval or result is missing.");
            return;
        }
        if (snapshot.FormatVersion < GuestShowVersion || world.PrintStay is not { } stay)
            throw new InvalidDataException("Guest prints need a documented residency.");

        var index = IndexFor(world);
        var sessions = world.CommunityEvents.ToLookup(e => e.Id);
        var drawings = world.StandDesigns.ToLookup(d => d.Id);
        var seen = new HashSet<StandDesignId>();
        var nights = new HashSet<CommunityEventId>();
        var positions = new Dictionary<EventId,int>();
        int papers = 0;
        for (int i = 0; i < world.History.Count; ++i)
        {
            var h = world.History[i];
            if (GuestShow.Related(h)) ++papers;
            else if (h.Type is not ("StandDesignCreated" or "CommunityEventResolved" or
                "CommunityCollectibleAcquired" or PrintResidency.Began or WorkshopEntry.HistoryType or ArtCommission.Closed)) continue;
            positions[h.Id] = i;
        }
        int At(EventId id) => positions.GetValueOrDefault(id,-1);
        bool Proof(EventId id, string kind, DateOnly day, string? text, Guid[] links, bool open = false)
        {
            return id.Value != Guid.Empty && index.History[id] is [var h] && h.Type == kind && h.Date == day &&
                h.Provenance == DataProvenance.Simulated && (text == null || text == h.Description) &&
                (open ? h.RestrictedTo == null : h.RestrictedTo is { Count: 1 } group && group.Contains(stay.Host)) &&
                h.RelatedEntityIds != null && h.RelatedEntityIds.SequenceEqual(links);
        }

        int last = At(stay.Opening);
        foreach (var show in shows)
        {
            if (show?.Offer is not { } b || b.Host != stay.Host || !seen.Add(b.Design) || !nights.Add(show.Session) ||
                show.Session.Value == Guid.Empty || sessions[show.Session].ToArray() is not [var night] ||
                night.OrganizationId != b.Host || night.Kind != CommunityEventKind.Culture ||
                night.Scale != CommunityEventScale.Local || night.FundId != null || night.RequiredParticipants != 2 ||
                night.ScheduledOn != b.BookedOn || night.ScheduledOn > world.CurrentDate || night.EventDate != b.Date ||
                night.Locality != world.Cities[DepotPlacement.Destination].Name || night.Cost != b.Cost ||
                night.Cost != FleetbogenPress.MeetingPrice(FleetbogenPress.Terms(world,b.Host,night.Kind,night.Scale,b.BookedOn,b.Date)) ||
                night.TransactionId == Guid.Empty || index.Transactions[night.TransactionId] is not [var debit] ||
                debit != new FinancialTransaction(night.TransactionId,b.BookedOn,-b.Cost,b.Host.Value.ToString(),night.Name,"Community event"))
                throw new InvalidDataException("Invalid guest print session, host or venue payment.");

            int booked = At(night.SchedulingHistoryId);
            var prior = world.WorkshopProjects.LastOrDefault(e => e.Project == b.Design.Value &&
                e.Filing && At(e.Ticket) < booked);
            var release = world.Career?.DesignCommissions?.FirstOrDefault(c => c.Closure?.Drawing == b.Design)?.Closure;
            if (booked <= last || At(show.Permission) != booked + 1 || At(b.Edition) < 0 || At(b.Edition) >= booked ||
                prior?.Action == ProjectAction.Archive || release != null && At(release.Receipt) >= booked ||
                drawings[b.Design].ToArray() is not [var art] || index.History[b.Edition] is not [var created] ||
                b != GuestPrintOffer.Review(world,stay,art,created,b.BookedOn,b.Date,b.Cost) ||
                !Proof(night.SchedulingHistoryId,"CommunityEventScheduled",b.BookedOn,null,
                    [night.Id.Value,b.Host.Value,night.TransactionId,GuestShow.Marker,b.Seal]) ||
                !Proof(show.Permission,GuestShow.Permit,b.BookedOn,GuestShow.PermissionText,show.PermitLinks(stay,night)))
                throw new InvalidDataException("Missing one-print permission or changed artwork, attribution or booking.");
            last = At(show.Permission);
            papers -= 2;

            if (night.Outcome is { } result)
            {
                var shown = GuestShow.Delivered(result);
                int resolved = At(result.HistoryId);
                if (show.Outcome is not { } end || end.Shown != shown || resolved <= last || At(end.Record) <= resolved ||
                    index.History[result.HistoryId] is not [{ Type: "CommunityEventResolved", RestrictedTo: null } source] ||
                    source.Date != b.Date || source.RelatedEntityIds == null ||
                    !source.RelatedEntityIds.Take(2).SequenceEqual([night.Id.Value,b.Host.Value]) ||
                    shown && !world.Collectibles.Any(c => c.Id == result.CollectibleId && c.OwnerId == b.Host &&
                        c.SourceEventId == night.Id && c.AcquiredOn == b.Date && At(c.HistoryId) > resolved &&
                        At(c.HistoryId) < At(end.Record) && Proof(c.HistoryId,"CommunityCollectibleAcquired",b.Date,null,
                            [night.Id.Value,b.Host.Value,c.Id.Value,result.HistoryId.Value],true)) ||
                    !Proof(end.Record,shown ? GuestShow.Published : GuestShow.Missed,b.Date,
                        show.Report(world,stay,night),show.ResultLinks(stay,result),shown))
                    throw new InvalidDataException("Guest credit disagrees with the evening, visitor or original print.");
                --papers;
            }
            else if (show.Outcome != null) throw new InvalidDataException("A future exhibition has a result.");
            world.GuestShows.Add(show);
        }
        if (papers != 0) throw new InvalidDataException("Unmatched exhibition receipt.");
    }
}
