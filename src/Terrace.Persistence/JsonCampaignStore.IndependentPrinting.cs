using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePortfolio(WorldState world,int version)
    {
        if (world.Career?.Portfolio is not { } entries)
        {
            if (version==PortfolioVersion) throw new InvalidDataException("Missing artist portfolio.");
            return;
        }
        if (version<PortfolioVersion || entries.Count==0 || world.Career.Press?.Publication==null)
            throw new InvalidDataException("A portfolio needs an independent issue.");
        var shared=world.Career.Press.Reports.Where(a=>a.Post!=null).ToDictionary(a=>a.Post!.Id);
        foreach (var listing in entries)
            if (listing==null || !shared.Remove(listing.Post,out var report) ||
                CoverListing.Credit(world,world.Career,report,listing)==null)
                throw new InvalidDataException("The selected issue lacks its signed post, performance or paid joint cover.");
    }

    private static void ValidateIndependentPrinting(WorldState world, int version)
    {
        var movements = world.Transactions.Where(t =>
            t.Category == PrintDeed.Proceeds || t.Category == SerialIssue.FeeCategory || t.Category == JointCover.PaymentCategory || t.Category == "Personal: " + IndependentPublication.TransferLabel ||
            t.Source?.StartsWith("Publication/",StringComparison.Ordinal) == true ||
            t.Destination?.StartsWith("Publication/",StringComparison.Ordinal) == true).ToArray();
        var records = world.History.Where(h => h.Type == IndependentPublication.RecordType).ToArray();
        if (world.Career is not { Press.Publication: { } journal } career)
        {
            if (version is PrintDeedVersion or PrintTradeVersion or StandPressVersion or SeriesVersion or PublicationFormatVersion or PrintSupplierFormatVersion or JointCoverFormatVersion || movements.Length != 0 || records.Length != 0)
                throw new InvalidDataException("A publication must have an owner and ledger.");
            return;
        }
        if (version < PublicationFormatVersion || journal.Count == 0 || records.Length != journal.Count)
            throw new InvalidDataException("Missing publication receipts or incompatible version.");
        if (journal.Any(e => e?.Deed != null) ? version < PrintDeedVersion : version == PrintDeedVersion)
            throw new InvalidDataException("A signed stall transfer requires a compatible journal.");
        if (journal.Any(e => e?.Trade != null) ? version < PrintTradeVersion : version == PrintTradeVersion)
            throw new InvalidDataException("A trade order requires a compatible journal.");
        if (journal.Any(e => e?.Series != null) ? version < SeriesVersion : version == SeriesVersion)
            throw new InvalidDataException("Missing periodical or incompatible format.");
        if (journal.Any(e => e?.Contract?.Supplier == PrintSupplier.StandPress)
            ? version < StandPressVersion : version == StandPressVersion)
            throw new InvalidDataException("A stand printer contract needs its own shop receipt and version.");
        bool alternate = journal.Any(e => e?.Contract != null);
        if (alternate && version < PrintSupplierFormatVersion || !alternate && version == PrintSupplierFormatVersion)
            throw new InvalidDataException("A supplier contract is missing or has an incompatible format.");
        if (journal.Any(e=>e?.Cover!=null) ? version<JointCoverFormatVersion : version==JointCoverFormatVersion)
            throw new InvalidDataException("Missing joint cover or incompatible format.");
        var index = IndexFor(world);
        var authors = career.Press.Reports.ToDictionary(d => d.Fixture);
        var verified = new List<PrintEntry>();
        int payment = 0;
        foreach (var row in journal)
        {
            if (row == null || !authors.TryGetValue(row.Fixture,out var report) ||
                report.Published == null || report.Post == null)
                throw new InvalidDataException("This print run has no signed report.");
            PrintEntry expected;
            try
            {
                expected = IndependentPublication.Next(world,career,verified,report,row.Day,row.Action,row.Quantity,row.Price,
                    row.Contract?.Supplier ?? PrintSupplier.CopyShop,row.Action==PrintAction.Order && row.Cover!=null,
                    row.Action==PrintAction.Order ? row.Series?.Plan : null,
                    row.Action==PrintAction.Order ? row.Trade?.Plan : null);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
            {
                throw new InvalidDataException("Invalid independent print order, date or action.",ex);
            }
            var history = expected.Evidence(career,report);
            var stored = records[verified.Count];
            if (row != expected || stored.Id != history.Id || stored.Date != history.Date || stored.Provenance != history.Provenance ||
                stored.Description != history.Description || stored.RestrictedTo is not { Count: 0 } ||
                stored.RelatedEntityIds == null || !stored.RelatedEntityIds.SequenceEqual(history.RelatedEntityIds) || index.History[stored.Id].Count != 1)
                throw new InvalidDataException("Replayed print costs, stock, sales or receipt differed.");
            if (expected.Payment(career) is { } transfer &&
                (payment >= movements.Length || movements[payment++] != transfer || index.Transactions[transfer.Id].Count != 1))
                throw new InvalidDataException("A publication transfer is missing, duplicated or misdirected.");
            if (expected.Cover?.Share(career,expected) is { } royalty &&
                (payment>=movements.Length || movements[payment++]!=royalty || index.Transactions[royalty.Id].Count!=1))
                throw new InvalidDataException("A joint cover share was lost or paid to a different person.");
            if (expected.Series?.Payment(career,expected) is { } fee &&
                (payment>=movements.Length || movements[payment++]!=fee || index.Transactions[fee.Id].Count!=1))
                throw new InvalidDataException("Missing or repeated column payment.");
            if (expected.Deed?.Payment(career,expected) is { } proceeds &&
                (payment>=movements.Length || movements[payment++]!=proceeds || index.Transactions[proceeds.Id].Count!=1))
                throw new InvalidDataException("Successor sales were paid twice or to the wrong account.");
            verified.Add(expected);
        }
        if (verified[^1].Due <= world.CurrentDate || payment != movements.Length)
            throw new InvalidDataException("Unsettled circulation or orphan publication transfer.");

        // A later payday cannot retroactively fund an earlier order.
        var account = career.CharacterId.Value.ToString();
        decimal savings = 0;
        foreach (var t in world.Transactions)
            if (t.Source == account || t.Destination == account)
            {
                savings += t.Amount;
                if (t.Category == "Personal: " + IndependentPublication.TransferLabel && savings < 0)
                    throw new InvalidDataException("The proprietor lacked capital on the order date.");
            }
    }
}
