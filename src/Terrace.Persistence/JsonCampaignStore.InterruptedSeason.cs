using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void CheckCupSlot(CampaignSnapshot save,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type is CupSlot.Switch or CupSlot.Ticket).ToArray();
        if (save.Interruption?.Saturday is not {} offer)
        {
            if (papers.Length!=0 || save.FormatVersion==CupSlotVersion)
                throw new InvalidDataException("A rail transfer has lost its date.");
            return;
        }
        if (save.FormatVersion<CupSlotVersion || offer.Filed>world.CurrentDate ||
            CupSlot.Terms(world,save.Interruption,offer.Filed)!=offer || papers.Length!=2)
            throw new InvalidDataException("Invalid return leg transfer.");
        var ids=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        var note=offer.Announcement();
        var ticket=offer.Endorsement();
        bool Match(HistoricalEvent item,HistoricalEvent expected) =>
            item.Id==expected.Id && ids[item.Id].Count()==1 && item.Type==expected.Type &&
            item.Provenance==expected.Provenance && item.Date==expected.Date && item.Description==expected.Description &&
            item.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds);
        if (world.MatchdayPlans.Where(p=>p.Id==offer.Plan).ToArray() is not [var plan] ||
            world.Transactions.Count(t=>t.Id==offer.Payment)!=1)
            throw new InvalidDataException("A rail transfer requires a single paid order.");
        if (!Match(papers[0],note) || !Match(papers[1],ticket) || papers[0].RestrictedTo!=null ||
            papers[1].RestrictedTo is not {Count:1} readers || readers.Single()!=HarbourLease.Assembly ||
            ids[offer.Confirmation].Count()!=1 || ids[offer.FirstResult].Count()!=1 ||
            ids[offer.FirstResult].Single()>=ids[note.Id].Single() || ids[offer.Confirmation].Single()>=ids[note.Id].Single() ||
            ids[note.Id].Single()+1!=ids[ticket.Id].Single() ||
            plan.Cancellation is {} refund && (ids[refund.HistoryId].Count()!=1 || ids[refund.HistoryId].Single()<=ids[ticket.Id].Single()) ||
            world.History[ids[offer.Confirmation].Single()] is not {Type:"MatchdayPlanConfirmed"} original ||
            original.Date!=plan.ConfirmedOn ||
            !original.RelatedEntityIds.SequenceEqual(new[]{plan.Id.Value,plan.OrganizationId.Value,plan.FixtureId.Value,plan.TransactionId}))
            throw new InvalidDataException("Invalid ticket endorsement or announcement.");
    }

    private static void LoadInterruptedSeason(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>InterruptedSeason.IsRecord(h.Type)).ToArray();
        var payments=world.Transactions.Where(t=>t.Category is InterruptedSeason.RemovalAccount or InterruptedSeason.ShareAccount).ToArray();
        var seasons=world.Seasons.Where(s=>s.CompetitionId==InterruptedSeason.Cup && s.Id!=HarbourReturn.Edition || s.Id==InterruptedSeason.Edition).ToArray();
        var games=world.Fixtures.Where(f=>f.Id!=HarbourReturn.Home && f.Id!=HarbourReturn.Away && (f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second ||
            f.HomeClubId==InterruptedSeason.TownClub.Id || f.AwayClubId==InterruptedSeason.TownClub.Id)).ToArray();
        var agreement=world.CoastAgreements.FirstOrDefault();
        CheckCupSlot(snapshot,world);
        if (snapshot.Interruption is not { } pause)
        {
            if (agreement?.Opening==CoastStart.Interrupted || snapshot.FormatVersion==InterruptedVersion ||
                papers.Length+payments.Length+seasons.Length+games.Length!=0 || world.Venues.ContainsKey(InterruptedSeason.Yard.Id))
                throw new InvalidDataException("The suspended programme has no notice.");
            return;
        }
        var rooms=world.HeadquartersDecisions.Where(d=>d.OrganizationId==HarbourLease.Assembly).ToArray();
        var homecoming=world.Homecoming;
        var yard=InterruptedSeason.Yard;
        var town=InterruptedSeason.Town;
        var club=InterruptedSeason.TownClub;
        if (snapshot.FormatVersion<InterruptedVersion || agreement?.Opening!=CoastStart.Interrupted ||
            pause.On!=agreement.Issued || pause.On>world.CurrentDate || pause.On.DayNumber>DateOnly.MaxValue.DayNumber-77 ||
            world.Cities.GetValueOrDefault(town.Id)!=town || world.Clubs.GetValueOrDefault(club.Id)!=club ||
            world.Venues.GetValueOrDefault(yard.Id)!=yard ||
            world.Venues.GetValueOrDefault(InterruptedSeason.Park.Id)!=InterruptedSeason.Park ||
            world.Clubs.GetValueOrDefault(HarbourLease.Northport)?.HomeVenueId!=InterruptedSeason.Harbour ||
            world.Venues.GetValueOrDefault(InterruptedSeason.Harbour)?.CityId!=PrintResidency.Port ||
            !world.Characters.TryGetValue(PrintResidency.Guest,out var fan) ||
            fan.Locality!=town.Name || fan.ClubAffinity!=HarbourLease.Northport ||
            !world.Organizations.TryGetValue(HarbourLease.Assembly,out var assembly) ||
            assembly.ClubId!=HarbourLease.Northport || assembly.Locality!=(homecoming==null ? town.Name : null) ||
            (homecoming==null && (rooms.Length==0 ? assembly.Seat!=InterruptedSeason.Room :
                rooms[0].PreviousPlace!=InterruptedSeason.Room || rooms[^1].Place!=assembly.Seat)) ||
            snapshot.PrintStay!=null || snapshot.NorthportLease!=null ||
            (pause.Reissued!=null)!=(world.CurrentDate>=pause.Release()) ||
            pause.Share is { } share && (share.On<pause.On || share.On>=pause.Review() || share.On>world.CurrentDate ||
                !world.Organizations.TryGetValue(share.Group,out var host) || world.CountryOf(host.ClubId)?.Id!=agreement.Origin))
            throw new InvalidDataException("Invalid relocation, authority or resumption date.");
        var index=IndexFor(world);
        if (!payments.SequenceEqual(pause.Payments()) || payments.Any(t=>t.Id==default || index.Transactions[t.Id].Count!=1) ||
            !papers.Select(h=>h.Id).SequenceEqual(pause.Evidence().Select(h=>h.Id)) ||
            papers.Zip(pause.Evidence()).Any(row=>row.First.Id==default || index.History[row.First.Id].Count!=1 ||
                row.First.Date!=row.Second.Date || row.First.Type!=row.Second.Type ||
                row.First.Description!=row.Second.Description || row.First.RestrictedTo!=null ||
                row.First.Provenance!=row.Second.Provenance ||
                !row.First.RelatedEntityIds.SequenceEqual(row.Second.RelatedEntityIds)))
            throw new InvalidDataException("Missing or rewritten relocation receipt.");
        var registered=pause.Season();
        if (pause.Reissued==null ? games.Length+seasons.Length!=0 :
            seasons is not [var season] || season.Id!=registered.Id || season.CompetitionId!=registered.CompetitionId ||
            season.Provenance!=registered.Provenance || season.CompetitionName!=registered.CompetitionName ||
            season.Name!=registered.Name || !season.Participants.SequenceEqual(registered.Participants) ||
            !season.FixtureIds.SequenceEqual(registered.FixtureIds) || games.Length!=2 ||
            games.OrderBy(f=>f.Date).Zip(pause.Programme()).Any(pair=>
                (pair.First with {Result=null})!=pair.Second ||
                (pair.First.Result!=null)!=(pair.First.Date<=world.CurrentDate)))
            throw new InvalidDataException("The Harbour Cup does not match the published dates.");
        if (world.Fixtures.Any(f=>(world.GroundIdOf(f)==InterruptedSeason.Harbour ||
            f.HomeClubId==HarbourLease.Northport || f.AwayClubId==HarbourLease.Northport) &&
            f.Id!=InterruptedSeason.First && f.Id!=InterruptedSeason.Second &&
            (homecoming==null || f.Date<homecoming.FirstMatch() ||
             f.Id!=HarbourReturn.Home && f.Id!=HarbourReturn.Away &&
             !world.InternationalPrograms.Any(p=>p.FixtureId==f.Id && p.PartnerId==HarbourLease.Assembly))) ||
            world.MatchdayPlans.Any(p=>(p.FixtureId==InterruptedSeason.First || p.FixtureId==InterruptedSeason.Second) &&
                (pause.Reissued==null || p.ConfirmedOn<pause.Release() ||
                    p.FixtureId==InterruptedSeason.First && p.Venue==MatchdayVenue.Home &&
                    (p.Capacity!=pause.Places() || p.Outcome?.Attendees.Count>pause.Places()))))
            throw new InvalidDataException("A club match or group booking bypassed the suspension.");
        world.Interruption=pause;
        CheckCupScores(world,games);
    }

    private static void CheckCupScores(WorldState world,Fixture[] games)
    {
        foreach (var game in games)
        {
            var reports=world.History.Where(h=>h.Type=="FixtureResult" && h.RelatedEntityIds.Contains(game.Id.Value)).ToArray();
            if (game.Result is { } score ? reports is not [var report] || report.Date!=game.Date || report.RestrictedTo!=null ||
                !report.RelatedEntityIds.SequenceEqual(new[]{game.Id.Value,game.HomeClubId.Value,game.AwayClubId.Value}) ||
                report.Description!=$"{world.Clubs[game.HomeClubId].Name} v {world.Clubs[game.AwayClubId].Name}: {score.HomeGoals}-{score.AwayGoals}"
                : reports.Length>0)
                throw new InvalidDataException("A Harbour Cup score has no matching public report.");
        }
    }
}
