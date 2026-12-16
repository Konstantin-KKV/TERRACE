using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadPortRegistrations(CampaignSnapshot snapshot, WorldState world)
    {
        var list=snapshot.PortRegistrations ?? [];
        var reports=world.History.Where(h=>h.Type==PortRegistration.Registered).ToArray();
        var fees=world.Transactions.Where(t=>t.Category==PortRegistration.Purpose).ToArray();
        if (list.Length>2 || (snapshot.FormatVersion==CharterVersion && list.Length==0) ||
            list.Length!=reports.Length || list.Length!=fees.Length || list.Any(c=>c==null) ||
            list.Select(c=>c.Claim).Distinct().Count()!=list.Length ||
            HarbourBid.Bids().Any(b=>list.All(c=>c.Claim!=b.Claim) && !b.Unclaimed(world)))
            throw new InvalidDataException("A successor registration is incomplete or repeated.");
        if (list.Length==0) return;
        if (snapshot.FormatVersion<CharterVersion || world.NorthportLease is not { Ruling.Renewed:false } file ||
            !world.Venues.TryGetValue(file.Ground,out var original) ||
            !world.Cities.TryGetValue(original.CityId,out var port) || port.CountryId!=HarbourLease.Norhaven)
            throw new InvalidDataException("A successor requires a recorded dissolution in Northport.");

        int Position(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        var previous=Position(file.Ruling.Id);
        var earliest=file.Hearing();
        for (int i=0;i<list.Length;i++)
        {
            var c=list[i];
            var at=Position(c.Record);
            if (HarbourBid.Bids().SingleOrDefault(b=>b.Claim==c.Claim) is not { } bid || c.Club!=bid.Club ||
                c.Group!=bid.Group || c.Venue!=bid.Venue || c.Association!=port.CountryId ||
                c.Predecessor!=file.Club || c.Sponsor!=file.Visitor || c.Ruling!=file.Ruling.Id ||
                c.Filed<earliest || c.Filed>world.CurrentDate || at<=previous ||
                !world.Venues.TryGetValue(c.Venue,out var venue) || venue.CityId!=port.Id || venue.Name!=bid.Field ||
                !world.Clubs.TryGetValue(c.Club,out var club) || club.Name!=bid.ClubName || club.City!=port.Name ||
                club.HomeVenueId!=c.Venue || club.Ground!=bid.Field ||
                !world.Organizations.TryGetValue(c.Group,out var society) || society.ClubId!=c.Club ||
                !world.Characters.TryGetValue(bid.First,out var convener) || convener.ClubAffinity!=c.Club ||
                !world.Characters.TryGetValue(bid.Second,out var steward) || steward.ClubAffinity!=c.Club)
                throw new InvalidDataException("The new association, local founders or historical link are invalid.");
            var receipt=c.Entry(bid);
            var report=reports[i];
            if (fees[i]!=c.Fee(bid) || c.Payment==Guid.Empty || world.Transactions.Count(t=>t.Id==c.Payment)!=1 ||
                report.Id!=c.Record || report.Date!=c.Filed || report.RestrictedTo!=null ||
                report.Description!=receipt.Description || report.Provenance!=receipt.Provenance ||
                !report.RelatedEntityIds.SequenceEqual(receipt.RelatedEntityIds) ||
                world.Seasons.Any(s=>s.Participants.Contains(c.Club)) ||
                world.Fixtures.Any(f=>(f.HomeClubId==c.Club || f.AwayClubId==c.Club) &&
                    (f.Date<=c.Filed || f.HomeClubId==c.Club && f.VenueId!=c.Venue ||
                     !world.InternationalPrograms.Any(p=>p.FixtureId==f.Id && p.PartnerId==c.Group &&
                         p.AgreedOn>=c.Filed && Position(p.AgreementHistoryId)>at))) ||
                world.Collectibles.Any(item=>item.OwnerId==c.Group && item.AcquiredOn<c.Filed))
                throw new InvalidDataException("Registration payment, matches or heritage records are inconsistent.");
            world.PortRegistrations.Add(c);
            earliest=c.Filed;
            previous=at;
        }
    }
}
