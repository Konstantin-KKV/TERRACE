using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum SymbolBasis { OriginalArt, CountryReference, RegionalReference, HistoricalReference }
public enum SymbolRights { Pending }
public enum SymbolDistribution { Hold }
public enum SymbolScope { Internal }

/// <summary>This register describes an internal build. No reviewed entry confers
/// a commercial licence. A different venue decision cannot lift the hold.</summary>
public sealed record SymbolFile(string Id,SymbolKind Kind,SymbolBasis Basis,string Source,DateOnly Recorded,
    DateOnly SourceChecked,SymbolRights CreativeRights,SymbolDistribution Distribution,SymbolScope Scope)
{
    public bool Matches(SymbolRecord item)=>Id==item.Id && Kind==item.Kind &&
        Scope==SymbolScope.Internal && Distribution==SymbolDistribution.Hold &&
        CreativeRights==SymbolRights.Pending && item.Review==SymbolReview.OriginalInternal &&
        SourceChecked!=default && Recorded>=SourceChecked && !string.IsNullOrWhiteSpace(Source) &&
        (Basis switch
        {
            SymbolBasis.OriginalArt => Source=="src/Terrace.Core/SymbolRegistry.cs" &&
                item.Attribution.StartsWith("TERRACE",StringComparison.Ordinal) &&
                item.Id is not (SymbolRegistry.HeritageFlag or SymbolRegistry.StateFlag),
            SymbolBasis.CountryReference => Kind==SymbolKind.Country &&
                Id is SymbolRegistry.StateFlag or SymbolRegistry.SpanishFlag,
            SymbolBasis.RegionalReference => Kind==SymbolKind.Regional &&
                Id is SymbolRegistry.Senyera or SymbolRegistry.Ikurrina,
            SymbolBasis.HistoricalReference => Kind==SymbolKind.Historical && Id==SymbolRegistry.HeritageFlag,
            _ => false
        });

    public string Explanation(bool russian) => Basis switch
    {
        SymbolBasis.HistoricalReference=>russian?"Исторический контекст · требуется проверка использования":"Historical context · use under review",
        SymbolBasis.RegionalReference=>russian?"Региональный знак · только для справки":"Regional mark · reference only",
        SymbolBasis.CountryReference=>russian?"Условное обозначение страны":"Simplified country reference",
        _=>russian?"Вымышленный рисунок · внутренняя версия":"Original fictional artwork · internal build"
    };
}

public static partial class SymbolRegistry
{
    private sealed record FileSet(int Revision,Dictionary<string,string> SourceDigests,SymbolFile[] Plates);
    private static readonly Lazy<Dictionary<string,SymbolFile>> ReviewIndex=new(ReadReviews);

    private static Dictionary<string,SymbolFile> ReadReviews()
    {
        using var stream=typeof(SymbolRegistry).Assembly.GetManifestResourceStream("Terrace.Core.Content.symbol-review-v1.json")
            ?? throw new InvalidDataException("Missing symbol review register.");
        var options=new JsonSerializerOptions{UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues:false));
        var set=JsonSerializer.Deserialize<FileSet>(stream,options);
        if(set?.Revision!=1 || set.Plates.Length!=Plates.Count || set.SourceDigests.Count!=2)
            throw new InvalidDataException("Missing symbol review or unexpected register edition.");
        var all=set.Plates.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        foreach (var plate in Plates)
            if(!all.TryGetValue(plate.Id,out var record) || !record.Matches(plate))
                throw new InvalidDataException("Unreviewed symbol edition "+plate.Id);
        return all;
    }

    public static SymbolFile ReviewOf(SymbolRecord item) =>
        Resolve(item.Id)==item && ReviewIndex.Value.TryGetValue(item.Id,out var entry)
            ? entry : throw new InvalidDataException("Unregistered symbol artwork.");
}
