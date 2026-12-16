using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public PrintEstimate QuotePublication(FixtureId fixture, int quantity, int price, PrintSupplier supplier = PrintSupplier.CopyShop)
    {
        var career = ActiveCareer();
        var report = OwnDispatch(career, fixture);
        var offer = IndependentPublication.Estimate(_world,career,career.Press!.Publication ?? [],
            report,_world.CurrentDate,quantity,price,supplier);
        if (offer.Block != null) return offer;
        if (_world.PersonalBalance(career.CharacterId) < offer.Required) return offer with { Block = PrintBlock.Funds };
        if (PersonalFreeHours(_world.CurrentDate) < 2) return offer with { Block = PrintBlock.Time };
        return offer;
    }

    public PrintEntry OrderPublication(FixtureId fixture, int quantity, int price, PrintSupplier supplier = PrintSupplier.CopyShop)
    {
        var career = ActiveCareer();
        if (QuotePublication(fixture,quantity,price,supplier).Block != null)
            throw new InvalidOperationException("The selected print run is unavailable.");
        return EnterPrintRecord(career,fixture,PrintAction.Order,quantity,price,supplier);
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
        PrintSupplier supplier = PrintSupplier.CopyShop)
    {
        var report = OwnDispatch(career,fixture);
        var row = IndependentPublication.Next(_world,career,career.Press!.Publication ?? [],
            report,_world.CurrentDate,action,quantity,price,supplier);
        (career.Press.Publication ??= []).Add(row);
        if (row.Payment(career) is { } movement) _world.Transactions.Add(movement);
        _world.History.Add(row.Evidence(career,report));
        return row;
    }
}
