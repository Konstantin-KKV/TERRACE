using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateWitnessFolios(WorldState world,int version)
    {
        var proof=world.History.Where(h=>h.Type=="CareerCommitment" &&
            h.Description?.StartsWith(WitnessFolio.Prefix,StringComparison.Ordinal)==true).ToArray();
        if(world.Career?.Folios is not {Count:>0} items)
        {
            if(version==FolioVersion || world.Career?.Folios!=null || proof.Length!=0)
                throw new InvalidDataException("A private edition lost its contributors.");
            return;
        }
        var c=world.Career;
        if(version<FolioVersion || items.Count!=proof.Length || items.Any(f=>f==null) || c.WitnessPages==null)
            throw new InvalidDataException("A private edition needs both original pages and a meeting.");
        var meetings=c.Commitments.ToLookup(m=>m.RecordId);
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        var last=c.StartedOn;
        for(int i=0;i<items.Count;i++)
        {
            var f=items[i];
            var row=proof[i];
            var expected=f.Entry(c);
            if(f.Day<=last || f.Day>world.CurrentDate || f.Editor!=c.CharacterId && f.Editor!=f.Reader ||
                WitnessFolio.Pair(c,f.Reader,f.Day) is not { } pair ||
                pair.First.Page!=f.First || pair.Second.Page!=f.Second ||
                !world.Characters.TryGetValue(f.Reader,out var reader) || reader.Age(f.Day)<18 ||
                world.Characters[c.CharacterId].Age(f.Day)<18 ||
                At(f.First)<0 || At(f.Second)<=At(f.First) || At(row.Id)<=At(f.Second) ||
                meetings[row.Id].ToArray() is not [var meeting] ||
                meeting!=new CareerCommitment(CareerCommitmentKind.MeetSupporter,f.Day,f.Hours,row.Id,f.Circle,f.Reader) ||
                row.Id!=expected.Id || row.Date!=expected.Date || row.Description!=expected.Description ||
                row.Provenance!=expected.Provenance || row.RestrictedTo is not {Count:0} ||
                !expected.RelatedEntityIds.SequenceEqual(row.RelatedEntityIds))
                throw new InvalidDataException("Edition, source sequence or editorial meeting changed.");
            last=f.Day;
        }
    }
}
