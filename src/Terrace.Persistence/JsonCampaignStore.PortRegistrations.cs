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

    private static void ValidatePortReview(WorldState w,int version)
    {
        var trail=w.History.Where(h=>PortReview.IsRecord(h.Type)).ToArray();
        var grants=w.Transactions.Where(t=>t.Category==PortTerms.Purpose).ToArray();
        if(w.NorthportLease?.Review is not {} file)
        {
            if(version==PortReviewVersion || trail.Length!=0 || grants.Length!=0)
                throw new InvalidDataException("A licence ruling lost its original register.");
            return;
        }
        if(version<PortReviewVersion || file.Terms is not {} terms || terms.Filed>w.CurrentDate ||
            PortTerms.Offer(w,terms.Filed)!=terms || (w.CurrentDate>=terms.Due())!=(file.Ruling!=null) ||
            file.Ruling is {} verdict && verdict.Decision!=terms.Verdict(file.Aid!=null) ||
            grants.Length!=(file.Aid==null?0:1) || file.Aid is {} grant &&
                (grant.PaidOn<terms.Filed || grant.PaidOn>=terms.Due() || grant.PaidOn>w.CurrentDate ||
                 grant.Payment==Guid.Empty || grants[0]!=file.Payment() || w.Transactions.Count(t=>t.Id==grant.Payment)!=1))
            throw new InvalidDataException("Port licences must agree with the two receipts, hearing and restricted payment.");

        int Position(EventId id)=>w.History.FindIndex(h=>h.Id==id);
        int start=Position(file.Filed);
        var expected=file.Evidence().ToArray();
        if(expected.Length!=trail.Length || expected.Select(h=>h.Id).Distinct().Count()!=expected.Length ||
            new[]{terms.Short.Receipt,terms.Host.Receipt,terms.Short.Registration,terms.Host.Registration}
                .Any(id=>Position(id)<0 || Position(id)>=start))
            throw new InvalidDataException("The renewal needs two previous reports and both registrations.");
        for(int i=0;i<expected.Length;i++)
        {
            var a=trail[i];var b=expected[i];
            if(a.Id!=b.Id || a.Id.Value==Guid.Empty || w.History.Count(e=>e.Id==a.Id)!=1 ||
                a.Type!=b.Type || a.Provenance!=b.Provenance || a.Date!=b.Date || a.RestrictedTo!=null ||
                a.Description!=b.Description || !a.RelatedEntityIds.SequenceEqual(b.RelatedEntityIds))
                throw new InvalidDataException("The public port ruling or its sources were rewritten.");
        }
        foreach(var p in w.InternationalPrograms.Where(p=>w.IsSuccessorGroup(p.PartnerId)))
        {
            if(p.AgreedOn>=terms.Filed && (p.AgreedOn<terms.Due() ||
                file.Ruling==null || Position(p.AgreementHistoryId)<=Position(file.Ruling.Id) ||
                p.PartnerId==terms.Short.End && file.Ends(terms.Short.Club,p.AgreedOn)))
                throw new InvalidDataException("An exchange used an unavailable registration.");
        }
    }
}
