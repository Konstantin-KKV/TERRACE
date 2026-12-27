namespace Terrace.Core;

public enum GateContract { Regular, Express }

/// <summary>Works are at the old ground. The gate stays with the trust.
/// Completion releases two proofs from the actual displays, never current drafts.</summary>
public sealed record GateRefit(GateContract Contract, DateOnly Started, Guid Payment, EventId Order, EventId? Reopened=null)
{
    public const string Work="NorthBankGateWork", Open="NorthBankGateOpened", Category="North Bank gate refit";
    public static decimal Price(GateContract type)=>type==GateContract.Regular?26m:29m;
    public static int Days(GateContract type)=>type==GateContract.Regular?14:3;
    public DateOnly Due()=>Started.AddDays(Days(Contract));
    public string OrderText()=>FormattableString.Invariant(
        $"North Bank Ground · gate renovation · {Price(Contract)} · opens {Due():yyyy-MM-dd}.");
    public Guid[] OrderLinks(GroundTransfer site)=>
        [site.First.Group.Value,GroundTransfer.Bank.Value,site.Settlement!.Record.Value,Payment];
    public string ReopeningText(GroundTransfer site)=>FormattableString.Invariant(
        $"North Bank Ground · gate reopened · paired proofs from {site.First.On:yyyy-MM-dd} and {site.LastMatch:yyyy-MM-dd}.");

    public static (StandDesign Design,StandDesignRevision Edition) Source(WorldState world,EventId report)
    {
        var print=world.Choreographies.Single(c=>c.Outcome?.HistoryId==report).Design!;
        var source=world.StandDesigns.Single(d=>d.Id==print.DesignId);
        return (source,source.Revisions.Single(r=>r.Number==print.Revision));
    }

    public Guid[] OpenLinks(WorldState world,GroundTransfer site)
    {
        var first=site.First.Report;
        var last=site.Settlement!.Review.Art!.Value;
        return [site.First.Group.Value, GroundTransfer.Bank.Value,Order.Value,
            site.First.Fixture.Value,first.Value,Source(world,first).Edition.HistoryId.Value,
            site.Farewell.Value,last.Value,Source(world,last).Edition.HistoryId.Value,site.First.Witness.Value];
    }
}
