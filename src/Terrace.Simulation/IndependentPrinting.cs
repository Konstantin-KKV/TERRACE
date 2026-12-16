using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public PrintEstimate QuotePublication(FixtureId fixture, int quantity, int price)
    {
        var career = ActiveCareer();
        var report = OwnDispatch(career, fixture);
        var offer = IndependentPublication.Estimate(_world,career,career.Press!.Publication ?? [],
            report,_world.CurrentDate,quantity,price);
        if (offer.Block != null) return offer;
        if (_world.PersonalBalance(career.CharacterId) < offer.Required) return offer with { Block = PrintBlock.Funds };
        if (PersonalFreeHours(_world.CurrentDate) < 2) return offer with { Block = PrintBlock.Time };
        return offer;
    }

    public PrintEntry OrderPublication(FixtureId fixture, int quantity, int price)
    {
        var career = ActiveCareer();
        if (QuotePublication(fixture,quantity,price).Block != null)
            throw new InvalidOperationException("The selected print run is unavailable.");
        return EnterPrintRecord(career,fixture,PrintAction.Order,quantity,price);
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

    private PrintEntry EnterPrintRecord(PersonalCareer career, FixtureId fixture, PrintAction action, int quantity = 0, int price = 0)
    {
        var report = OwnDispatch(career,fixture);
        var row = IndependentPublication.Next(_world,career,career.Press!.Publication ?? [],
            report,_world.CurrentDate,action,quantity,price);
        (career.Press.Publication ??= []).Add(row);
        if (row.Payment(career) is { } movement) _world.Transactions.Add(movement);
        _world.History.Add(row.Evidence(career,report));
        return row;
    }
}
