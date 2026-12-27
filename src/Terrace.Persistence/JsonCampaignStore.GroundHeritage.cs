using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateGroundTransfer(WorldState world, int version)
    {
        var entries = world.History.Where(h => h.Type is GroundTransfer.FiledKind or GroundTransfer.ClosedKind
            or GroundTransfer.AnniversaryKind or GroundTransfer.FarewellKind).ToArray();
        var charges = world.Transactions.Where(t => t.Category is GroundTransfer.Filing or GroundTransfer.Transfer
            or GroundTransfer.Conservation or GroundTransfer.Publication).ToArray();
        if (world.OldEnd is not { } plan)
        {
            if (version == GroundTransferVersion || entries.Length != 0 || charges.Length != 0 ||
                world.Venues.ContainsKey(GroundTransfer.Wharf.Id))
                throw new InvalidDataException("A relocation has no effective-dated agreement.");
            return;
        }
        if (version < GroundTransferVersion || !GroundTransfer.Pilot(world) ||
            world.Venues.GetValueOrDefault(GroundTransfer.Wharf.Id) != GroundTransfer.Wharf ||
            world.Fixtures.Any(f => f.VenueId == GroundTransfer.Wharf.Id) || !Enum.IsDefined(plan.Goal) ||
            plan.Filed > world.CurrentDate || plan.First is not { } first || first.On > plan.Filed ||
            plan.Editions == null || !world.Organizations.TryGetValue(first.Group,out var owner) ||
            owner.ClubId != GroundTransfer.Club || !world.Characters.TryGetValue(plan.Delegate,out var signer) ||
            signer.ClubAffinity != owner.ClubId || !world.Characters.ContainsKey(first.Witness) ||
            first != EndMemory.First(world,owner.Id,first.Sector,plan.Filed) ||
            GroundTransfer.NextFarewell(world,plan.Filed) is not { } last || last.Id != plan.Farewell ||
            last.Date != plan.LastMatch || GroundTransfer.PriorBookings(world,plan.LastMatch,plan.Filed) ||
            (world.CurrentDate > plan.LastMatch) != (plan.Settlement != null))
            throw new InvalidDataException("Invalid site, date, print, witness, booked fixture or custodian.");

        var index = IndexFor(world);
        var ids = new HashSet<Guid>();
        int cash = 0, notes = 0;
        bool Unique(Guid id) => id != Guid.Empty && ids.Add(id);
        bool Debit(Guid id, decimal amount, DateOnly day, string category) =>
            Unique(id) && cash < charges.Length && index.Transactions[id].Count == 1 &&
            charges[cash++] == new FinancialTransaction(id,day,-amount,owner.Id.Value.ToString(),plan.Payee(),category);
        bool Note(EventId id, DateOnly day, string kind, string text, Guid[] links)
        {
            if (!Unique(id.Value) || index.History[id].Count != 1 || notes >= entries.Length) return false;
            var h = entries[notes++];
            return h.Id == id && h.Date == day && h.Type == kind && h.Provenance == DataProvenance.Simulated &&
                h.Description == text && h.RelatedEntityIds.SequenceEqual(links) &&
                (kind == GroundTransfer.AnniversaryKind ? h.RestrictedTo == null :
                    h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(owner.Id));
        }
        if (!Debit(plan.Fee,GroundTransfer.FilingFee,plan.Filed,GroundTransfer.Filing) ||
            !Note(plan.Notice,plan.Filed,GroundTransfer.FiledKind,plan.FilingText(),plan.FilingLinks()) ||
            !world.History.TakeWhile(h => h.Id != plan.Notice).Any(h => h.Id == first.Report))
            throw new InvalidDataException("Missing origin or signed handover receipt.");

        if ((world.CurrentDate >= plan.LastMatch) != plan.FarewellRecord.HasValue)
            throw new InvalidDataException("A farewell was omitted or scheduled before the last match.");
        if (plan.FarewellRecord is { } farewell)
        {
            var result = world.History.FirstOrDefault(h => h.Type == "FixtureResult" && h.Date == last.Date &&
                h.RelatedEntityIds.FirstOrDefault() == last.Id.Value);
            var visitors = plan.ReturningParty(world);
            var memories = world.Memories.Where(m => m.HistoricalEventId == farewell).Select(m => m.CharacterId)
                .OrderBy(id => id.Value);
            if (result == null || last.Result == null || !visitors.SequenceEqual(memories) ||
                !Note(farewell,plan.LastMatch,GroundTransfer.FarewellKind,plan.FarewellText(visitors.Length),
                    plan.FarewellLinks(result.Id,visitors)))
                throw new InvalidDataException("A farewell has missing or unverified participants.");
        }
        if (plan.Settlement is { } close)
        {
            bool dissolved = world.History.TakeWhile(h => h.Id != close.Record)
                .LastOrDefault(h => h.Type is OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType &&
                    h.RelatedEntityIds.FirstOrDefault() == first.Group.Value)?.Type == OrganizationLifecycle.DissolvedHistoryType;
            if (close.Review is not { } review || last.Result == null || close.On != plan.ClosedOn() ||
                review != plan.Evaluate(world,dissolved,review.Decision != HeritageDecision.Unfunded) ||
                review.Approved() != close.Debit.HasValue ||
                close.Debit is { } debit && !Debit(debit,plan.Target(),close.On,plan.Category()) ||
                !Note(close.Record,close.On,GroundTransfer.ClosedKind,plan.ClosingText(review),plan.ClosingLinks(review,close.Debit)))
                throw new InvalidDataException("Invalid closing, attendance, funding or ownership transfer.");
        }

        int year = 0;
        foreach (var anniversary in plan.Editions)
        {
            if (anniversary == null || plan.Settlement == null || anniversary.On > world.CurrentDate ||
                anniversary.On.Year <= year || plan.Anniversary(anniversary.On) == null ||
                !Debit(anniversary.Debit,plan.EditionPrice(anniversary.On),anniversary.On,GroundTransfer.Publication) ||
                !Note(anniversary.Record,anniversary.On,GroundTransfer.AnniversaryKind,plan.EditionText(anniversary.On),
                    plan.EditionLinks(anniversary.Debit)))
                throw new InvalidDataException("Invalid or repeated first-use anniversary.");
            year = anniversary.On.Year;
        }
        var plate = plan.Plate();
        if (cash != charges.Length || notes != entries.Length ||
            world.Banners.Any(b => b.Id.Value == plate) || world.Collectibles.Any(c => c.Id.Value == plate))
            throw new InvalidDataException("Unmatched charges or duplicate site object.");
        bool acquired = false;
        foreach (var h in world.History)
        {
            if (h.Id == plan.Settlement?.Record) acquired = plan.OwnsPlate(first.Group,plan.Plate());
            if (h.Type is "MuseumExhibitionOpened" or HeadquartersCase.Placed &&
                h.RelatedEntityIds.Contains(plate) && (!acquired || h.Date < plan.ClosedOn() ||
                    h.RelatedEntityIds.FirstOrDefault() != first.Group.Value ||
                    h.RelatedEntityIds.Count(id => id == plate) != 1))
                throw new InvalidDataException("The plate was displayed before handover or by another owner.");
        }
    }
}
