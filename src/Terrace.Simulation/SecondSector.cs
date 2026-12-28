using Terrace.Core;

namespace Terrace.Simulation;

public enum SectorLimit { None, NoOrder, AlreadyPaid, WrongSurface, Source, Outside, Capacity, TooLate, Funds, Motif, Venue, Gallery, Ramp }

public sealed record SectorQuote(SectorAssignment Assignment, SectorLimit Limit, DateOnly ReadyOn = default,
    decimal Cost = 0, int HandsPerCopy = 0, int MaterialCells = 0, int ExpectedCopies = 0,
    ChoreographyId PriorityOrder = default, decimal CashAfter = 0);

public sealed partial class CampaignSimulator
{
    // One crew per complete extra piece. The original paid print has first call on
    // hands up to its minimum. No standby spectator is promoted to a participant.
    private static int ExtraCopies(int available, int reserved, int perCopy, int copies) =>
        Math.Min(copies, Math.Max(0, available - reserved) / perCopy);

    public SectorQuote QuoteSecondSector(OrganizationId owner, FixtureId match, SectorAssignment assignment)
    {
        if (ChoreographyCancellationUnavailableReason(owner, match) != null ||
            ChoreographyFor(owner, match) is not { Design: { } main } order ||
            PrintMaterialsFor(owner, match) is not { Custody: PrintCustody.Reserved })
            return new(assignment, SectorLimit.NoOrder);
        if (order.SecondSector != null) return new(assignment, SectorLimit.AlreadyPaid);
        if (YardAllocation.For(_world,GetFixture(match)) != null) return new(assignment,SectorLimit.Venue);
        if (StandSurface.Other(main.SectorId) is not { } target || target.Id != assignment.SectorId)
            return new(assignment, SectorLimit.WrongSurface);
        var source = _world.StandDesigns.FirstOrDefault(d => d.OwnerId == owner && d.Id == assignment.DesignId)
            ?.Revisions.FirstOrDefault(r => r.Number == assignment.Revision);
        if (source == null || source.SavedOn > _world.CurrentDate) return new(assignment, SectorLimit.Source);
        if (assignment.Place(source) is not {} cuts) return new(assignment, SectorLimit.Outside);
        if (WharfHearing.For(_world,GetFixture(match))?.Refusal(cuts,target.Rows,target.Columns) is {} exit)
            return new(assignment,exit==WharfHearing.Row ? SectorLimit.Gallery : SectorLimit.Ramp);
        var price = EstimateStandDesign(assignment.DesignId, assignment.Revision);
        if (!price.IsValid || price.Budget <= 0) return new(assignment, SectorLimit.Source);
        var days=price.PreparationDays + assignment.Copies - 1;
        if (MotifLimit(owner,GetFixture(match),source,days)!=null) return new(assignment,SectorLimit.Motif);
        if (_world.LastReview(owner,match,source.HistoryId) is { } vote) days+=_world.ProgrammeDays(vote,_world.CurrentDate);
        var ready = _world.CurrentDate.AddDays(days);
        var cost = assignment.Copies * price.Budget;
        var cashAfter = GetOrganization(owner).Cash - cost;
        var limit = assignment.Copies * price.MinimumParticipants > target.Capacity ? SectorLimit.Capacity :
            ready > GetFixture(match).Date ? SectorLimit.TooLate :
            cashAfter < 0 ? SectorLimit.Funds : SectorLimit.None;
        int copies = ExtraCopies(ProjectedMatchdayMembers(owner, match).Count, order.MinimumParticipants,
            price.MinimumParticipants, assignment.Copies);
        return new(assignment, limit, ready, cost, price.MinimumParticipants,
            assignment.Copies * price.MaterialCells.Values.Sum(), limit == SectorLimit.None ? copies : 0, order.Id, cashAfter);
    }

    public SecondSectorPrint OrderSecondSector(OrganizationId owner, FixtureId match, SectorQuote reviewed)
    {
        var quote = QuoteSecondSector(owner, match, reviewed.Assignment);
        if (quote.Limit != SectorLimit.None || quote != reviewed)
            throw new InvalidOperationException("The secondary print is unavailable or its quote changed.");
        var order = ChoreographyFor(owner, match)!;
        var group = GetOrganization(owner);
        var assignment = quote.Assignment;
        var design = GetStandDesign(assignment.DesignId);
        var source = GetRevision(design, assignment.Revision);
        var items = Enumerable.Range(0, assignment.Copies).Select(_ => _world.NextDeterministicGuid()).ToArray();
        var paid = new SecondSectorPrint(assignment, _world.CurrentDate, quote.ReadyOn, quote.Cost,
            quote.HandsPerCopy, Array.AsReadOnly(items), _world.NextDeterministicGuid(), default, null);
        _world.Organizations[owner] = group with { Cash = group.Cash - quote.Cost };
        _world.Transactions.Add(new FinancialTransaction(paid.Payment, paid.OrderedOn, -paid.Cost,
            owner.Value.ToString(), paid.Dispatch, SecondSectorPrint.Category));
        var entry = RecordOrganizationEvent(group, SecondSectorPrint.Ordered,
            $"{group.Name} paid {paid.Cost:0.##} for a second sector (quantity {items.Length}) with {design.Name} (r{source.Number}) at {FixtureLabel(GetFixture(match))}.",
            paid.ReceiptLinks(order, source));
        paid = paid with { Receipt = entry.Id };
        if (_world.LastReview(owner,match,source.HistoryId) is { Verdict:MotifVerdict.Accepted } vote)
            _world.History.Add(vote.Issuance(entry.Id,paid.Payment,paid.OrderedOn));
        _world.Choreographies[_world.Choreographies.IndexOf(order)] = order with { SecondSector = paid };
        return paid;
    }

    public int PlannedSecondSectorCopies(Choreography order)
    {
        if (order.SecondSector is not { } side || order.Cancellation != null) return 0;
        if (order.Outcome != null) return side.Issued;
        return ExtraCopies(ProjectedMatchdayMembers(order.OrganizationId, order.FixtureId).Count,
            order.MinimumParticipants, side.HandsPerCopy, side.Assignment.Copies);
    }

    private SecondSectorPrint? ResolveSecondSector(Choreography order, EventId report, CharacterId[] people)
    {
        if (order.SecondSector is not { } side) return null;
        var used = side with { Deployment = new SectorDeployment(Array.AsReadOnly(people), default) };
        var name = GetStandDesign(used.Assignment.DesignId).Name;
        var entry = AddHistory(_world.CurrentDate, SecondSectorPrint.Played,
            $"{name} (r{used.Assignment.Revision}): holders {people.Length}, additional prints raised {used.Issued}/{side.ItemIds.Count}.",
            used.ReportLinks(order, report));
        AddMemories(people, entry, $"Raised {name} in the second sector.", 3, true);
        return used with { Deployment = used.Deployment! with { HistoryId = entry.Id } };
    }
}
