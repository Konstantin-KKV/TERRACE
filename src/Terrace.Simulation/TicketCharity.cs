using Terrace.Core;

namespace Terrace.Simulation;

public sealed record StubInspection(TicketStub Stub, StubAuction? Latest, StubBlock? Block)
{
    public TicketGift? Donation { get; init; }
    public CharacterId? Owner => Donation == null ? Latest?.Owner() ?? Stub.FirstOwner : null;
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<StubInspection> PersonalTickets()
    {
        var career = ActiveCareer();
        var player = GetCharacter(career.CharacterId);
        var club = _world.Clubs[player.ClubAffinity];
        var today = _world.CurrentDate;
        var gifts = (career.TicketGifts ?? []).ToDictionary(g => g.Stub.Id);
        var last = (career.Charity?.Auctions ?? []).GroupBy(a => a.Stub.Id).ToDictionary(g => g.Key,g => g.Last());
        StubBlock? all = career.Charity?.Auctions.LastOrDefault() is { Result: null } ? StubBlock.InSale
            : player.Age(today) < 18 ? StubBlock.Adult
            : club.HomeVenueId is not { } site || !_world.Venues.ContainsKey(site) || LocalityOf(player) != club.City ? StubBlock.Elsewhere
            : today.DayNumber > DateOnly.MaxValue.DayNumber - StubAuction.Days ? StubBlock.Calendar
            : PersonalFreeHours(today) < 1 ? StubBlock.NoHour : null;
        return career.TicketStubs(_world).Reverse().Select(stub =>
        {
            var sale = last.GetValueOrDefault(stub.Id);
            var gift = gifts.GetValueOrDefault(stub.Id);
            StubBlock? blocked = gift != null || sale?.Result?.Buyer != null ? StubBlock.Transferred
                : sale?.Result != null && today.DayNumber - sale.Ends().DayNumber < StubAuction.Wait
                    ? StubBlock.Cooling : all;
            return new StubInspection(stub, sale, blocked) { Donation = gift };
        }).ToArray();
    }

    public StubAuction OfferTicketForCharity(Guid item, StubReserve rule, CourtPurpose purpose = CourtPurpose.AnyClass)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(rule) || !Enum.IsDefined(purpose) || PersonalTickets().FirstOrDefault(t => t.Stub.Id == item)
            is not { Block: null } available)
            throw new InvalidOperationException("The selected ticket cannot be offered.");
        var player = GetCharacter(career.CharacterId);
        var club = _world.Clubs[player.ClubAffinity];
        var venue = club.HomeVenueId!.Value;
        var today = _world.CurrentDate;
        var circle = _world.Characters.Values.Where(p => StubAuction.Eligible(p, player, today) &&
                LocalityOf(p) == club.City).Select(p => p.Id).OrderBy(id => id.Value).ToArray();
        var lot = new StubAuction(available.Stub, today, rule, default, circle) { Purpose = purpose };
        var record = AddPersonalHistory(StubAuction.Opened, lot.Notice(), lot.References(venue));
        lot = lot with { Registration = record.Id };
        (career.Charity ??= new(venue)).Auctions.Add(lot);
        return lot;
    }

    private void AdvanceTicketCharity(PersonalCareer career, DateOnly day)
    {
        if (career.Charity is not { } fund) return;
        var venue = fund.Venue;
        if (fund.Auctions[^1] is { Result: null } lot && lot.Ends() == day)
        {
            var winner = lot.Winner(_world.RandomSeed, fund.Auctions);
            Guid? credit = null;
            if (winner != null)
            {
                credit = _world.NextDeterministicGuid();
                _world.Transactions.Add(new(credit.Value, day, winner.Amount, StubAuction.Purse(winner.Collector),
                    StubAuction.Fund(venue,lot.Purpose), StubAuction.Credit));
            }
            var result = new StubSettlement(default, winner?.Collector, winner?.Amount ?? 0, credit);
            var outcome = AddPersonalHistory(StubAuction.Closed, StubAuction.Summary(result.Amount), lot.Transfer(venue, result));
            fund.Auctions[^1] = lot with { Result = result with { Record = outcome.Id } };
        }
        // Only a genuinely spare, staffed session qualifies. Any held personal booking has
        // settled first. A sponsored seat also occupies capacity on the same-day timetable.
        if (CourtSlot.At(venue,day) is not { IsCup: false, IsShift: false, Instructor.Present: true } slot ||
            slot.Taken + (career.Sport?.LastOrDefault(s => s.Day == day)?.Result == CourtResult.Completed ? 1 : 0) >= slot.Places)
            return;
        var player = GetCharacter(career.CharacterId);
        var club = _world.Clubs[player.ClubAffinity];
        var rate = _world.EconomyAt(club.Id,day).Materials;
        var fee = slot.Fee(rate);
        if (CourtCharity.Funding(slot.Class,fee,fund.Balance) is not { } purpose || _world.Fixtures.Any(f => f.Date == day &&
                (_world.GroundIdOf(f) == venue || _world.SupporterVenueOf(club.Id, f) != null))) return;
        var recent = fund.Grants.Where(g => day.DayNumber - g.Day.DayNumber < 28).Select(g => g.Resident).ToHashSet();
        // Eligibility is tied to the beneficiary's city, even if the donor has since moved.
        var visitor = _world.Characters.Values.Where(p => StubAuction.Eligible(p,player,day) &&
                LocalityOf(p) == club.City && !recent.Contains(p.Id) && CourtRoster.Consents(p,day) &&
                !_world.CommunityEvents.Any(e => e.EventDate == day &&
                    _world.Organizations[e.OrganizationId].Members.TryGetValue(p.Id, out var role) && WorldState.IsCurrentMember(role)))
            .OrderBy(p => p.Id.Value).FirstOrDefault();
        if (visitor == null) return;
        var debit = _world.NextDeterministicGuid();
        _world.Transactions.Add(new(debit,day,-fee,StubAuction.Fund(venue,purpose),CourtSession.Payment,StubAuction.Debit));
        var grant = new CourtGrant(day,visitor.Id,rate,debit,default) { Purpose = purpose };
        var record = AddPersonalHistory(StubAuction.Sponsored,grant.Text(venue),grant.Links(player.Id,venue));
        fund.Grants.Add(grant with { Record = record.Id });
    }
}
