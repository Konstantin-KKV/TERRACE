using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateGuestEdition(WorldState world,int version)
    {
        const string category="Personal: "+GuestTicket.Charge;
        var evidence=world.History.Where(h=>h.Type is GuestRegistration.Evidence or GuestTicket.Ordered or GuestTicket.Resolved).ToArray();
        var purchases=world.Transactions.Where(t=>t.Category==category).ToArray();
        if(world.Career is not {} career || career.GuestCard==null && career.GuestTickets==null)
        {
            if(version==GuestEditionVersion || evidence.Length+purchases.Length!=0)
                throw new InvalidDataException("A visiting supporter receipt has lost its owner.");
            return;
        }
        var tickets=career.GuestTickets;
        if(version<GuestEditionVersion || tickets is {Count:0} || purchases.Length!=(tickets?.Count ?? 0))
            throw new InvalidDataException("Invalid matchbook edition or account.");
        var fan=career.CharacterId;
        var index=IndexFor(world);
        var ids=new HashSet<EventId>();
        int Position(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        bool Signed(EventId id,DateOnly date,string type,string summary,params Guid[] links)=>
            id.Value!=Guid.Empty && ids.Add(id) && index.History[id] is [{ RestrictedTo.Count:0 } h] &&
            h.Date==date && h.Type==type && h.Provenance==DataProvenance.Simulated &&
            h.Description==summary && h.RelatedEntityIds.SequenceEqual(links) &&
            Position(id)>Position(career.StartedId);
        if(career.GuestCard is {} card && (card.On<career.StartedOn || card.On>world.CurrentDate ||
            !GuestMatch.Edition.Any(e=>e.CanPlan(card.On) && e.Gate.Finding()==AdmissionFinding.Required) ||
            !Signed(card.Record,card.On,GuestRegistration.Evidence,GuestRegistration.Caption,fan.Value)))
            throw new InvalidDataException("Invalid private guest registration date or source.");
        var used=new HashSet<int>();
        var last=career.StartedOn;
        for(int i=0;i<purchases.Length;i++)
        {
            var t=tickets![i];
            if(t==null || GuestMatch.Find(t.Number) is not {} game || !used.Add(t.Number) ||
                t.On<last || t.On>world.CurrentDate || !game.CanPlan(t.On) ||
                game.Gate.Finding()==AdmissionFinding.Unknown ||
                (game.Gate.Finding()==AdmissionFinding.Required ?
                    career.GuestCard is not {} pass || pass.Record!=t.Card || pass.On>t.On || Position(pass.Record)>=Position(t.Record) :
                    t.Card!=null) ||
                t.Payment==Guid.Empty || index.Transactions[t.Payment].Count!=1 ||
                purchases[i]!=new FinancialTransaction(t.Payment,t.On,-game.Journey,fan.Value.ToString(),GuestTicket.Charge,category) ||
                !Signed(t.Record,t.On,GuestTicket.Ordered,game.Caption(),t.Sources(fan,game)) ||
                (game.Day<=world.CurrentDate)!=(t.Result!=null) || career.SocietyDay(game.Day)!=null ||
                career.Trips.Any(p=>!PersonalRefund.Closed(p) && world.Fixtures.Any(g=>g.Id==p.FixtureId && g.Date==game.Day)) ||
                career.AwayDays?.Any(a=>a.Day==game.Day)==true)
                throw new InvalidDataException("Invalid guest match, credential, booking date or personal charge.");
            last=t.On;
            if(t.Result is not {} result) continue;
            var expected=game.Caption()+" · "+result.Entry;
            var memories=world.Memories.Where(m=>m.HistoricalEventId==result.Record).ToArray();
            if(!Enum.IsDefined(result.Entry) || Position(result.Record)<=Position(t.Record) ||
                !Signed(result.Record,game.Day,GuestTicket.Resolved,expected,fan.Value,game.Key,t.Record.Value) ||
                (result.Entry==GuestEntry.Present ?
                    memories is not [{Significance:2} memory] || memory.CharacterId!=fan ||
                    memory.Date!=game.Day || memory.Summary!=game.Caption() ||
                    world.PassportStamps.Any(s=>s.CharacterId==fan && s.Date==game.Day) : memories.Length!=0))
                throw new InvalidDataException("Invalid arrival or personal memory at a guest match.");
        }
        if(evidence.Length!=ids.Count || evidence.Any(e=>!ids.Contains(e.Id)))
            throw new InvalidDataException("Unlinked visiting supporter record.");
    }
}
