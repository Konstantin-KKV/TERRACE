using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public PrintEstimate QuotePublication(FixtureId fixture, int quantity, int price, PrintSupplier supplier = PrintSupplier.CopyShop, bool joint = false, SeriesPlan? series = null, TradePlan? trade = null)
    {
        var career = ActiveCareer();
        var report = OwnDispatch(career, fixture);
        // Availability is checked when the proprietor signs. Later changes
        // to notification and work preferences cannot retract a paid column.
        if (series?.Letter is { } id && !SerialIssue.Volunteers(_world,career,_world.CurrentDate)
            .Any(l => l.Id == id && SerialIssue.Available(_world,career,l,_world.CurrentDate)))
            throw new InvalidOperationException("Choose a consenting and available correspondent.");
        var offer = IndependentPublication.Estimate(_world,career,career.Press!.Publication ?? [],
            report,_world.CurrentDate,quantity,price,supplier,joint,series,trade);
        if (offer.Block != null) return offer;
        if (_world.PersonalBalance(career.CharacterId) < offer.Required) return offer with { Block = PrintBlock.Funds };
        if (PersonalFreeHours(_world.CurrentDate) < (offer.Trade?.Labour ?? 2)) return offer with { Block = PrintBlock.Time };
        return offer;
    }

    public PrintEntry OrderPublication(FixtureId fixture, int quantity, int price, PrintSupplier supplier = PrintSupplier.CopyShop, bool joint = false, SeriesPlan? series = null, TradePlan? trade = null)
    {
        var career = ActiveCareer();
        if (QuotePublication(fixture,quantity,price,supplier,joint,series,trade).Block != null)
            throw new InvalidOperationException("The selected print run is unavailable.");
        return EnterPrintRecord(career,fixture,PrintAction.Order,quantity,price,supplier,joint,series,trade);
    }

    public ReaderLetter? StallSuccessor()
    {
        var career = ActiveCareer();
        if (career.Press?.Publication?.LastOrDefault() is not { } last) return null;
        var reader = PrintDeed.Candidate(_world,career,OwnDispatch(career,last.Fixture),last,_world.CurrentDate);
        return reader != null && SerialIssue.Available(_world,career,reader,_world.CurrentDate) ? reader : null;
    }

    public PrintEntry TransferStall(CharacterId successor)
    {
        if (StallSuccessor()?.Reader != successor || PersonalFreeHours(_world.CurrentDate)<1)
            throw new InvalidOperationException("No available successor or signing hour.");
        var career = ActiveCareer();
        return EnterPrintRecord(career,career.Press!.Publication![^1].Fixture,PrintAction.Handover);
    }

    public PrintEntry ManagePublication(PrintAction action)
    {
        var career = ActiveCareer();
        if (action is not (PrintAction.Markdown or PrintAction.Draw or PrintAction.Close) ||
            action == PrintAction.Markdown && PersonalFreeHours(_world.CurrentDate) < 1 ||
            career.Press?.Publication?.LastOrDefault() is not { } last)
            throw new InvalidOperationException("The publication cannot take this decision.");
        return EnterPrintRecord(career,last.Fixture,action);
    }

    private void AdvancePublication(PersonalCareer career, DateOnly day)
    {
        if (career.Press?.Publication?.LastOrDefault() is { } last && last.Due == day)
            EnterPrintRecord(career,last.Fixture,last.Action == PrintAction.Order ? PrintAction.OpeningSale : PrintAction.LastSale);
    }

    private PrintEntry EnterPrintRecord(PersonalCareer career, FixtureId fixture, PrintAction action, int quantity = 0, int price = 0,
        PrintSupplier supplier = PrintSupplier.CopyShop, bool joint = false, SeriesPlan? series = null, TradePlan? trade = null)
    {
        var report = OwnDispatch(career,fixture);
        var row = IndependentPublication.Next(_world,career,career.Press!.Publication ?? [],
            report,_world.CurrentDate,action,quantity,price,supplier,joint,series,trade);
        (career.Press.Publication ??= []).Add(row);
        if (row.Payment(career) is { } movement) _world.Transactions.Add(movement);
        if (row.Cover?.Share(career,row) is { } royalty) _world.Transactions.Add(royalty);
        if (row.Series?.Payment(career,row) is { } fee) _world.Transactions.Add(fee);
        if (row.Deed?.Payment(career,row) is { } proceeds) _world.Transactions.Add(proceeds);
        _world.History.Add(row.Evidence(career,report));
        return row;
    }
}

public sealed partial class CampaignSimulator
{
    /// <summary>A public credit is optional. It cannot alter the printed edition or the fee split.</summary>
    public void ListCover(EventId post, EventId sale, bool visible)
    {
        var career=ActiveCareer();
        var existing=career.Portfolio?.Find(c=>c.Post==post);
        if (visible==(existing!=null) || existing!=null && existing.Sale!=sale ||
            career.Press?.Reports.Find(a=>a.Post?.Id==post) is not { } report)
            throw new InvalidOperationException("Choose your own sold joint edition.");
        if (existing!=null)
        {
            career.Portfolio!.Remove(existing);
            if (career.Portfolio.Count==0) career.Portfolio=null;
            return;
        }
        var listing=new CoverListing(post,sale,_world.CurrentDate);
        if (CoverListing.Credit(_world,career,report,listing)==null)
            throw new InvalidOperationException("Only a credited joint cover with a public performance and sale may be listed.");
        (career.Portfolio??=[]).Add(listing);
    }
}
