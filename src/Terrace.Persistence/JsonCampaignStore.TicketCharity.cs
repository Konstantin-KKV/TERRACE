using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateTicketCharity(WorldState world, int version)
    {
        static bool Account(string s) => s?.StartsWith("court-access/", StringComparison.Ordinal) == true ||
            s?.StartsWith("collector/", StringComparison.Ordinal) == true;
        var notes = world.History.Count(h => StubAuction.Private(h.Type));
        var postings = world.Transactions.Count(t => t.Category is StubAuction.Credit or StubAuction.Debit ||
            Account(t.Source) || Account(t.Destination));
        if (world.Career is not { Charity: { } project } career)
        {
            if (version is CharityFormatVersion or CourtPurposeVersion || notes != 0 || postings != 0)
                throw new InvalidDataException("A ticket transfer or court contribution has no register.");
            return;
        }

        var person = world.Characters[career.CharacterId];
        var site = project.Venue;
        if (version < CharityFormatVersion || project.Auctions is not { Count: > 0 } || project.Grants == null ||
            world.Clubs[person.ClubAffinity].HomeVenueId != site || !world.Venues.ContainsKey(site))
            throw new InvalidDataException("Invalid ticket auction version or local beneficiary.");

        var events = new HashSet<EventId>();
        var cash = new HashSet<Guid>();
        var index = IndexFor(world);
        bool Proof(EventId id, string type, DateOnly on, string description, Guid[] links) =>
            events.Add(id) && index.History[id] is [{ RestrictedTo.Count: 0 } h] && h.Date == on &&
            h.Type == type && h.Description == description && h.RelatedEntityIds.SequenceEqual(links);
        bool Posting(Guid id, DateOnly on, decimal units, string source, string destination, string category) =>
            cash.Add(id) && index.Transactions[id] is [var t] &&
            t == new FinancialTransaction(id,on,units,source,destination,category);

        var originals = career.TicketStubs(world).ToDictionary(stub => stub.Id);
        var previous = new List<StubAuction>();
        var last = new Dictionary<Guid,StubAuction>();
        bool directed = false;
        foreach (var lot in project.Auctions)
        {
            if (lot?.Stub == null || !originals.TryGetValue(lot.Stub.Id,out var ticket) || ticket != lot.Stub ||
                !Enum.IsDefined(lot.Purpose) || lot.Purpose != CourtPurpose.AnyClass && version < CourtPurposeVersion ||
                lot.Listed < ticket.Acquired || lot.Listed > world.CurrentDate || person.Age(lot.Listed) < 18 ||
                lot.Listed.DayNumber > DateOnly.MaxValue.DayNumber - StubAuction.Days || !Enum.IsDefined(lot.Reserve) ||
                previous.Count != 0 && previous[^1].Ends() > lot.Listed ||
                last.TryGetValue(ticket.Id,out var prior) && (prior.Result?.Buyer != null ||
                    lot.Listed.DayNumber - prior.Ends().DayNumber < StubAuction.Wait) ||
                lot.Circle == null || !lot.Circle.SequenceEqual(lot.Circle.Distinct().OrderBy(id => id.Value)) ||
                lot.Circle.Any(id => !world.Characters.TryGetValue(id,out var bidder) || !StubAuction.Eligible(bidder,person,lot.Listed)) ||
                !Proof(lot.Registration,StubAuction.Opened,lot.Listed,lot.Notice(),lot.References(site)))
                throw new InvalidDataException("Missing admission, invalid eligibility or repeated transfer.");

            directed |= lot.Purpose != CourtPurpose.AnyClass;
            if ((lot.Ends() <= world.CurrentDate) != (lot.Result != null))
                throw new InvalidDataException("A ticket settlement has the wrong closing day.");
            if (lot.Result is { } result)
            {
                var win = lot.Winner(world.RandomSeed, previous);
                if (win?.Collector != result.Buyer || (win?.Amount ?? 0) != result.Amount ||
                    !Proof(result.Record,StubAuction.Closed,lot.Ends(),StubAuction.Summary(result.Amount),lot.Transfer(site,result)) ||
                    (result.Credit != null) != (win != null) ||
                    win != null && !Posting(result.Credit!.Value,lot.Ends(),win.Amount,StubAuction.Purse(win.Collector),StubAuction.Fund(site,lot.Purpose),StubAuction.Credit))
                    throw new InvalidDataException("The winner, allowance or restricted credit does not match the bids.");
            }
            previous.Add(lot);
            last[ticket.Id] = lot;
        }

        var lastVisit = new Dictionary<CharacterId,DateOnly>();
        var transactions = project.Auctions.Where(l => l.Result?.Buyer != null).ToArray();
        int received = 0;
        if (!directed && version == CourtPurposeVersion)
            throw new InvalidDataException("A directed auction needs a recorded beneficiary.");
        var balances = new Dictionary<CourtPurpose,decimal>();
        DateOnly? latest = null;
        foreach (var grant in project.Grants)
        {
            if (grant == null || !Enum.IsDefined(grant.Purpose) || grant.Day <= latest || grant.Day > world.CurrentDate ||
                !world.Characters.TryGetValue(grant.Resident, out var attendee) ||
                !StubAuction.Eligible(attendee,person,grant.Day) || !CourtRoster.Consents(attendee,grant.Day) ||
                lastVisit.TryGetValue(attendee.Id, out var seen) && grant.Day.DayNumber - seen.DayNumber < 28 ||
                CourtSlot.At(site,grant.Day) is not { IsCup: false, IsShift: false, Instructor.Present: true } slot ||
                slot.Taken + (career.Sport?.Any(s => s.Day == grant.Day && s.Result == CourtResult.Completed) == true ? 1 : 0) >= slot.Places ||
                grant.Rate != world.EconomyAt(person.ClubAffinity,grant.Day).Materials ||
                world.Fixtures.Any(f => f.Date == grant.Day && (world.GroundIdOf(f) == site || world.SupporterVenueOf(person.ClubAffinity,f) != null)) ||
                !Proof(grant.Record,StubAuction.Sponsored,grant.Day,grant.Text(site),grant.Links(person.Id,site)) ||
                !Posting(grant.Debit,grant.Day,-grant.Paid(site),StubAuction.Fund(site,grant.Purpose),CourtSession.Payment,StubAuction.Debit))
                throw new InvalidDataException("The restricted payment needs an actual eligible court place.");
            while (received < transactions.Length && transactions[received].Ends() <= grant.Day)
            {
                var income = transactions[received++];
                balances[income.Purpose] = balances.GetValueOrDefault(income.Purpose) + income.Result!.Amount;
            }
            if (CourtCharity.Funding(slot.Class,grant.Paid(site),p=>balances.GetValueOrDefault(p)) != grant.Purpose)
                throw new InvalidDataException("The project used unavailable or differently restricted proceeds.");
            balances[grant.Purpose] -= grant.Paid(site);
            latest = grant.Day;
            lastVisit[attendee.Id] = grant.Day;
        }
        if (events.Count != notes || cash.Count != postings)
            throw new InvalidDataException("Unattached or diverted auction proceeds.");
    }
}
