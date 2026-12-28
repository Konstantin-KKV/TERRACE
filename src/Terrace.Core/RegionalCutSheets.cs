using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Terrace.Core;

/// <summary>Local cutting patterns extend the two original workshop sheets. Only the
/// edited layers and their stable source IDs belong to a campaign.</summary>
public sealed class RegionalCutSheets
{
    private sealed record First(int Schema,string[] Ids);
    private sealed record Supplement(int Schema,int From,string[] Retain,Sheet[] Editions);
    private sealed record Sheet(string Id,string Circuit,string En,string Ru,string Ink,string Search,Part[] Cuts);
    private sealed record Part(string En,string Ru,int[] Box,string Form,string Stock,string Tone);

    private static readonly Lazy<RegionalCutSheets> Shipped=new(() => Upgrade(
        Resource("cut-sheets-v1.json"), Resource("cut-sheets-v2.json")));
    public static RegionalCutSheets Installed => Shipped.Value;
    private readonly FrozenDictionary<string,Sheet> _sheets;
    private readonly FrozenDictionary<string,string> _local;

    private RegionalCutSheets(Sheet[] editions)
    {
        _sheets=editions.ToFrozenDictionary(e=>e.Id,StringComparer.Ordinal);
        _local=editions.ToFrozenDictionary(e=>e.Circuit,e=>e.Id,StringComparer.Ordinal);
    }

    public string? ForCircuit(string? key) => key==null ? null : _local.GetValueOrDefault(key);
    public bool Contains(string id) => _sheets.ContainsKey(id);
    public string Title(string id,bool ru) => ru ? _sheets[id].Ru : _sheets[id].En;
    public string Search(string id)
    {
        var sheet=_sheets[id];
        var terms=sheet.Cuts.SelectMany(p=>new[]{p.En,p.Ru,p.Stock,p.Form,p.Stock switch
        {
            "Card"=>"картон","Paper"=>"бумага","Foil"=>"фольга","HeavyFabric"=>"плотная ткань",_=>"ткань"
        },p.Form switch
        {
            "Flags"=>"флаги","Cards"=>"карточки","Banner"=>"баннер",_=>"фигура"
        }});
        return sheet.Search+" "+string.Join(" ",terms.Distinct());
    }
    public int Count(string id) => _sheets[id].Cuts.Length;
    public DesignColour Ink(string id) => Enum.Parse<DesignColour>(_sheets[id].Ink);

    private static byte[] Resource(string name)
    {
        using var stream=typeof(RegionalCutSheets).Assembly.GetManifestResourceStream("Terrace.Core.Content."+name)
            ?? throw new InvalidDataException("Missing workshop sheet index.");
        using var buffer=new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static T Read<T>(byte[] bytes) where T:class
    {
        if (bytes.Length is 0 or > 524288) throw new InvalidDataException("Workshop file size is invalid.");
        try
        {
            using var json=JsonDocument.Parse(bytes);
            CircuitRegister.CheckKeys(json.RootElement);
            return json.RootElement.Deserialize<T>(new JsonSerializerOptions
            {
                PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
            }) ?? throw new InvalidDataException("Empty workshop file.");
        }
        catch(JsonException error) { throw new InvalidDataException("Malformed workshop file.",error); }
    }

    public static RegionalCutSheets Upgrade(byte[] original,byte[] extension)
    {
        var old=Read<First>(original);
        var next=Read<Supplement>(extension);
        if (old is not {Schema:1,Ids:[StandPrintTemplates.Station,StandPrintTemplates.Floodlights]} ||
            next is not {Schema:2,From:1,Retain:not null,Editions.Length:>0 and <=128} ||
            !old.Ids.SequenceEqual(next.Retain))
            throw new InvalidDataException("The workshop supplement must retain the original sources.");

        var ids=old.Ids.ToHashSet(StringComparer.Ordinal);
        var areas=new HashSet<string>(StringComparer.Ordinal);
        static bool Label(string? s)=>!string.IsNullOrWhiteSpace(s) && StandDesignGeometry.ValidLayerName(s);
        foreach (var sheet in next.Editions)
        {
            if (sheet is not {Cuts.Length:>=2 and <=8,Id.Length:>0 and <=40,Search.Length:>0 and <=100} ||
                !Regex.IsMatch(sheet.Id,@"\Acut-[a-z]+(?:-[a-z]+)*-v[1-9][0-9]*\z") || !ids.Add(sheet.Id) ||
                !Label(sheet.En) || !Label(sheet.Ru) || sheet.En==sheet.Ru || string.IsNullOrWhiteSpace(sheet.Search) ||
                sheet.Search.Any(char.IsControl) || sheet.Circuit==null || !areas.Add(sheet.Circuit) ||
                CircuitRegister.For(sheet.Circuit).Schedule==null ||
                !Enum.GetNames<DesignColour>().Contains(sheet.Ink))
                throw new InvalidDataException("Unknown, duplicated or invalid local workshop sheet.");
            foreach (var part in sheet.Cuts)
            {
                if (part is not {Box.Length:4} || !Label(part.En) || !Label(part.Ru) ||
                    part.Box is not [>=0 and <12,>=0 and <4,>=1 and <=12,>=1 and <=4] ||
                    part.Box[0]+part.Box[2]>12 || part.Box[1]+part.Box[3]>4 ||
                    part.Tone is not ("Ink" or "Paper" or "Light") || !StockFits(part.Form,part.Stock))
                    throw new InvalidDataException("Invalid cut on "+sheet.Id);
            }
        }
        return new RegionalCutSheets(next.Editions);
    }

    private static bool StockFits(string form,string stock) => form switch
    {
        "Flags" => stock is "Cloth" or "Foil" or "Paper",
        "Cards" => stock is "Card" or "Paper" or "Foil",
        "Banner" => stock is "Cloth" or "HeavyFabric",
        "Triangle" or "Diamond" or "Ellipse" or "Rectangle" => stock is "Cloth" or "Card" or "Paper" or "Foil",
        _ => false
    };

    // Scale shared edges once per coordinate to avoid gaps on a 16 by 6 stand.
    internal DesignElement[] Build(string id,int rows,int columns,DesignColour ink,DesignColour paper,bool ru)
    {
        int X(int x)=>x*columns/12;
        int Y(int y)=>y*rows/4;
        return _sheets[id].Cuts.Select(part=>
        {
            var box=part.Box;
            var kind=part.Form switch
            {
                "Flags"=>DesignElementKind.Flags,"Cards"=>DesignElementKind.Cards,
                "Banner"=>DesignElementKind.FabricBanner,_=>DesignElementKind.Shape
            };
            var colour=part.Tone switch
            {
                "Ink"=>ink,"Paper"=>paper,_=>ink==DesignColour.Yellow ? DesignColour.Orange : DesignColour.Yellow
            };
            return new DesignElement(kind,Y(box[1]),X(box[0]),Y(box[1]+box[3])-Y(box[1]),
                X(box[0]+box[2])-X(box[0]),colour,Enum.Parse<DesignMaterial>(part.Stock))
            {
                LayerId=Guid.NewGuid(),LayerName=ru ? part.Ru : part.En,StencilId=id,
                Shape=kind==DesignElementKind.Shape ? Enum.Parse<DesignShape>(part.Form) : null,
                SecondaryColour=kind is DesignElementKind.Flags or DesignElementKind.Cards
                    ? colour==ink ? paper : ink : null
            };
        }).ToArray();
    }
}
