using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateHouseholdMoves(WorldState world,int version)
    {
        var notes=world.History.Where(h=>h.Type==HouseholdMove.Evidence).ToArray();
        var charges=world.Transactions.Where(t=>t.Category=="Personal: "+HouseholdMove.Fee).ToArray();
        if (world.Career is not { Moves:{ } moves } career)
        {
            if (notes.Length!=0 || charges.Length!=0 || version is HouseholdMoveVersion or CoastMoveVersion)
                throw new InvalidDataException("A private moving record is missing.");
            return;
        }
        if (version<HouseholdMoveVersion || moves.Count==0 || moves.Count!=notes.Length || moves.Count!=charges.Length ||
            !(HouseholdMove.Corridor(world,career) || HouseholdMove.CoastRoute(world,career)) ||
            (moves.Any(m=>m?.Overseas()==true) ? version<CoastMoveVersion : version==CoastMoveVersion))
            throw new InvalidDataException("Invalid household move count or city.");
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        HouseholdMove? previous=null;
        var paid=new HashSet<Guid>();
        var chargesById=world.Transactions.ToLookup(t=>t.Id);
        for (int i=0;i<moves.Count;i++)
        {
            var m=moves[i];
            var h=notes[i];
            var t=charges[i];
            if (m==null || h.Id!=m.Record || h.Date!=m.On || h.RestrictedTo is not {Count:0} ||
                h.Provenance!=DataProvenance.Simulated || h.Id.Value==Guid.Empty || At(h.Id)<0 ||
                h.Description!=m.Caption() || !h.RelatedEntityIds.SequenceEqual(m.References(career.CharacterId)) ||
                t.Id==Guid.Empty || !paid.Add(t.Id) || chargesById[t.Id].Count()!=1 || t.Id!=m.Payment ||
                t.Source!=career.CharacterId.Value.ToString() || t.Destination!=HouseholdMove.Fee ||
                t.Date!=m.On || t.Amount!=-m.Price || m.Price<=0 ||
                HouseholdMove.Offer(world,career,m.On,previous,id=>At(id)>=0 && At(id)<At(h.Id))
                    !=m with { Payment=default,Record=default })
                throw new InvalidDataException("A move needs a dated room, visit, private entry and exact personal fare.");
            previous=m;
        }
        if (world.Characters[career.CharacterId].Locality!=world.Cities[moves[^1].To].Name)
            throw new InvalidDataException("Current residence disagrees with the latest move.");
    }
}
