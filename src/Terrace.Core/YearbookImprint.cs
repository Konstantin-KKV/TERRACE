using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum IndexStyle { Country, Artwork, Type, BackPage, Hall, Appeal }

/// <summary>One annual group edition, entirely separate from private cover choices.
/// Only aggregate counts go into the minutes. A new ballot cannot reuse a rejected option.</summary>
public sealed record YearbookImprint(OrganizationId Owner,CommunityEventId Source,DateOnly Day,IndexStyle Style,
    GovernanceKind Rule,int Total,int Support,int Required,Guid? Payment)
{
    public const decimal Cost=12m;
    public const string Evidence="YearbookImprintVote", Account="Yearbook printing", Shop="Programme press";
    public static bool Available(WorldState world,OrganizationId owner,IndexStyle style) =>
        world.Compact(owner)!=null ? style is IndexStyle.Country or IndexStyle.Artwork or IndexStyle.Type :
        FleetbogenPress.Participates(world,owner) && style is IndexStyle.Type or IndexStyle.BackPage or IndexStyle.Hall or IndexStyle.Appeal;
    public decimal Price()=>Style switch
    {
        IndexStyle.BackPage=>4m,
        IndexStyle.Hall=>Cost+3*FleetbogenPress.HallDiscount,
        IndexStyle.Appeal=>18m,
        _=>Cost
    };
    public bool Accepted()=>Support>=Required;
    public string? Plate()=>Style switch
    {
        IndexStyle.Country=>SymbolRegistry.StateFlag,
        IndexStyle.Artwork=>SymbolRegistry.HeritageFlag,
        _=>null
    };
    public static bool SourceValid(CommunityEvent meeting,OrganizationId owner,DateOnly day) =>
        meeting.OrganizationId==owner && meeting.EventDate.Year==day.Year && meeting.EventDate<=day &&
        meeting is {Kind:CommunityEventKind.Culture,Cost:>0,Outcome:{Result:CommunityEventResult.Completed,CollectibleId:not null}};

    public FinancialTransaction Invoice(Guid id)=>new(id,Day,-Price(),Owner.Value.ToString(),Shop,Account);
    public HistoricalEvent Entry()
    {
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        var text=FormattableString.Invariant($"Yearbook {Day.Year} · {Style} · {Support}/{Total} · required {Required}");
        return new(id,Day,Evidence,text,[Owner.Value,Source.Value,..Payment is { } p ? new[]{p} : Array.Empty<Guid>()])
            {RestrictedTo=[Owner],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial class WorldState
{
    public List<YearbookImprint> Imprints {get;}=[];
    public YearbookImprint? GroupEdition(OrganizationId owner,int year)=>Imprints.FirstOrDefault(e=>
        e.Owner==owner && e.Day.Year==year && e.Accepted());
}
