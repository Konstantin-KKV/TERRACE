using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>A group may change one name on its own charter list. The private
/// allocation, group size, original payment and ticket release date do not move.</summary>
public sealed record GuestReissue(DateOnly Filed,int Quota,CharacterId[] Roster,CharacterId Recipient)
{
    public const string EvidenceType="GuestNameChange";
    public CharacterId Previous()=>Roster[Quota-1];

    public HistoricalEvent Evidence(GuestSector sector,GuestOrder order)
    {
        Guid[] links=[order.Group!.Value.Value,sector.Match.Value,order.Payment,order.Receipt(sector.Match,sector.Ground).Value,
            Previous().Value,Recipient.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {links,Filed,Quota,Roster});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,Filed,EvidenceType,"One name changed on the visiting allocation.",links)
            { RestrictedTo=[order.Group.Value], Provenance=DataProvenance.Simulated };
    }

    // Recheck the live eligibility list. Both fit after an extra grant,
    // either may no longer be eligible, or the queue may have changed.
    public IReadOnlyList<CharacterId> Apply(IReadOnlyList<CharacterId> ranked,int places)
    {
        if(places<1 || places>=ranked.Count) return ranked;
        var donor=Previous();
        int a=-1,b=-1;
        for(int i=0;i<ranked.Count;i++)
        {
            if(ranked[i]==donor) a=i;
            if(ranked[i]==Recipient) b=i;
        }
        if(a<0 || a>=places || b<places) return ranked;
        var list=ranked.ToArray();
        (list[a],list[b])=(list[b],list[a]);
        return list;
    }
}
