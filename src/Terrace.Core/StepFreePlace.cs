using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>One place within an issued order. No diagnosis or named beneficiary is recorded.</summary>
public sealed record StepFreePlace(DateOnly On,int Number,DateOnly? Released=null)
{
    public const string Assigned="VisitorLevelAccess", Surrendered="VisitorLevelRelease";

    public HistoricalEvent Evidence(GuestSector sector,GuestOrder order,bool release)
    {
        var day=release ? Released!.Value : On;
        var kind=release ? Surrendered : Assigned;
        var original=order.Receipt(sector.Match,sector.Ground);
        Guid[] links=[sector.Match.Value,sector.Ground.Value,order.Payment,original.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {links,On,Number,kind,day});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,day,kind,
            release ? "Step-free place released" : "Step-free place assigned",links)
            { RestrictedTo=order.Group is { } group ? [group] : [],Provenance=DataProvenance.Simulated };
    }
}
