using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateGateRefit(WorldState world,int version)
    {
        var papers=world.History.Where(h=>h.Type is GateRefit.Work or GateRefit.Open).ToArray();
        var debits=world.Transactions.Where(t=>t.Category==GateRefit.Category).ToArray();
        if(world.OldEnd is not {Refit:{ } gate} site)
        {
            if(version==GateRefitVersion || papers.Length!=0 || debits.Length!=0) throw new InvalidDataException("Gate works without a contract.");
            return;
        }
        var owner=site.First.Group;
        var index=IndexFor(world);
        bool Proof(HistoricalEvent paper,EventId id,DateOnly date,string type,string caption,Guid[] refs)=>
            id.Value!=Guid.Empty && index.History[id].Count==1 && paper.Id==id && paper.Date==date &&
            paper.Type==type && paper.Description==caption && paper.Provenance==DataProvenance.Simulated &&
            paper.RestrictedTo is { Count:1 } && paper.RestrictedTo.Contains(owner) &&
            paper.RelatedEntityIds.SequenceEqual(refs);

        if(version<GateRefitVersion || site.Settlement is not { Review:{Decision:HeritageDecision.Protected,Art:not null} } close ||
            !Enum.IsDefined(gate.Contract) || gate.Started<close.On || gate.Started>world.CurrentDate ||
            gate.Started.DayNumber>DateOnly.MaxValue.DayNumber-GateRefit.Days(gate.Contract) ||
            gate.Payment==Guid.Empty || index.Transactions[gate.Payment].Count!=1 || debits.Length!=1 ||
            debits[0]!=new FinancialTransaction(gate.Payment,gate.Started,-GateRefit.Price(gate.Contract),
                owner.Value.ToString(),site.Payee(),GateRefit.Category) ||
            (gate.Due()<=world.CurrentDate)!=gate.Reopened.HasValue ||
            papers.Length!=(gate.Reopened==null?1:2) ||
            !Proof(papers[0],gate.Order,gate.Started,GateRefit.Work,gate.OrderText(),gate.OrderLinks(site)) ||
            !world.History.TakeWhile(e=>e.Id!=gate.Order).Any(e=>e.Id==close.Record) ||
            gate.Reopened is { } id && !Proof(papers[1],id,gate.Due(),GateRefit.Open,gate.ReopeningText(site),gate.OpenLinks(world,site)))
            throw new InvalidDataException("Gate order, bill, opening date or proof source is incorrect.");
    }
}
