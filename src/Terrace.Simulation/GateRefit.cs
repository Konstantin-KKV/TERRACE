using Terrace.Core;

namespace Terrace.Simulation;

public sealed record GateQuote(OrganizationId Owner,EventId Decision,DateOnly Today,GateContract Contract,decimal Cash)
{
    public DateOnly Due=>Today.AddDays(GateRefit.Days(Contract));
    public decimal Cost=>GateRefit.Price(Contract);
}

public sealed partial class CampaignSimulator
{
    public GateQuote? ReviewGate(OrganizationId owner,GateContract kind)
    {
        if(!Enum.IsDefined(kind) || _world.OldEnd is not { Refit:null,Settlement:{Review.Decision:HeritageDecision.Protected} close } site ||
            site.First.Group!=owner || !IsPlayerControlled(owner) ||
            _world.CurrentDate.DayNumber>DateOnly.MaxValue.DayNumber-GateRefit.Days(kind)) return null;
        return new(owner,close.Record,_world.CurrentDate,kind,GetOrganization(owner).Cash);
    }

    public GateRefit RestoreGate(GateQuote quote)
    {
        if(quote==null || quote!=ReviewGate(quote.Owner,quote.Contract) || quote.Cost>quote.Cash)
            throw new InvalidOperationException("Review the site, day, mandate and available cash.");
        var site=_world.OldEnd!;
        var bill=PayEnd(quote.Owner,quote.Cost,GateRefit.Category,site.Payee());
        var works=new GateRefit(quote.Contract,quote.Today,bill,default);
        var record=AddRestrictedHistory(GateRefit.Work,works.OrderText(),[quote.Owner],works.OrderLinks(site));
        works=works with { Order=record.Id };
        _world.OldEnd=site with { Refit=works };
        return works;
    }

    private void ReopenGate(DateOnly day)
    {
        if(_world.OldEnd is not { Refit:{Reopened:null} works } site || day!=works.Due()) return;
        var record=AddRestrictedHistory(GateRefit.Open,works.ReopeningText(site),[site.First.Group],works.OpenLinks(_world,site));
        _world.OldEnd=site with { Refit=works with { Reopened=record.Id } };
    }
}
