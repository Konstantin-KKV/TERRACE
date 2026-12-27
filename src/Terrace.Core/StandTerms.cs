using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Optional local wording. Only the fictional interviews are checked
/// against this vocabulary. The player can still write their own description.</summary>
public sealed class StandTerms
{
    private sealed record Shelf(int Schema,Dictionary<string,string> Labels,Entry[] Circuits);
    private sealed record Entry(string Circuit,string Book,string[] Languages,string[] Cultures,
        string[] Statements,[property:JsonRequired] bool Campaigning,Dictionary<int,string> Offers);
    private sealed record Index(FrozenDictionary<string,string> Labels,FrozenDictionary<string,StandTerms> Rows);
    private static readonly Lazy<Index> Data=new(Read);

    public string Circuit {get;}
    internal string Book {get;}
    public IReadOnlyList<string> Languages {get;}
    public IReadOnlyList<string> Cultures {get;}
    internal IReadOnlyList<string> Statements {get;}
    internal bool Campaigning {get;}
    internal IReadOnlyDictionary<int,OralEdition> Offers {get;}

    private StandTerms(Entry row)
    {
        Circuit=row.Circuit;
        Book=row.Book;
        Languages=Array.AsReadOnly(row.Languages);
        Cultures=Array.AsReadOnly(row.Cultures);
        Statements=Array.AsReadOnly(row.Statements);
        Campaigning=row.Campaigning;
        Offers=row.Offers.ToFrozenDictionary(p=>p.Key,p=>
            Enum.TryParse<OralEdition>(p.Value,out var edition) && edition.ToString()==p.Value && OralLeaf.Local(edition)
                ? edition : throw new InvalidDataException("Unknown local edition."));
    }

    public static IEnumerable<StandTerms> All => Data.Value.Rows.Values;
    public static StandTerms? For(string? key) => key==null ? null : Data.Value.Rows.GetValueOrDefault(key);
    public static string Label(string term,bool russian) =>
        russian && Data.Value.Labels.TryGetValue(term,out var word) ? word : term;

    private static Index Read()
    {
        const string prefix="Terrace.Core.Content.";
        var assembly=typeof(StandTerms).Assembly;
        using var stream=assembly.GetManifestResourceStream(prefix+"stand-terms-v1.json")
            ?? throw new InvalidDataException("Missing local wording.");
        using var json=JsonDocument.Parse(stream);
        CircuitRegister.CheckKeys(json.RootElement);
        var shelf=json.RootElement.Deserialize<Shelf>(new JsonSerializerOptions
        {
            PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
        });
        static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=60 && s==s.Trim() &&
            !s.Contains(';') && !s.Any(char.IsControl);
        static bool Words(string[]? values)=>values!=null && values.All(Text) &&
            values.Distinct(StringComparer.OrdinalIgnoreCase).Count()==values.Length;
        if(shelf is not {Schema:1,Labels.Count:>0,Circuits.Length:>0} || !shelf.Labels.Values.All(Text))
            throw new InvalidDataException("Invalid wording shelf.");
        var books=assembly.GetManifestResourceNames().Where(name=>name.StartsWith(prefix+"neighbourhoods-",StringComparison.Ordinal)
            && name.EndsWith("-v1.json",StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        var rows=new Dictionary<string,StandTerms>(StringComparer.Ordinal);
        foreach(var row in shelf.Circuits)
        {
            if(row==null || !Text(row.Circuit) || !books.Remove(prefix+row.Book) || row.Offers==null ||
                !Words(row.Languages) || !Words(row.Cultures) || !Words(row.Statements) ||
                row.Cultures.Length==0 || row.Cultures.Any(t=>!shelf.Labels.ContainsKey(t)) ||
                !rows.TryAdd(row.Circuit,new StandTerms(row)))
                throw new InvalidDataException("Missing or repeated local wording.");
        }
        if(books.Count!=0 || shelf.Labels.Keys.Except(rows.Values.SelectMany(r=>r.Cultures)).Any())
            throw new InvalidDataException("Unbound local wording.");
        return new Index(shelf.Labels.ToFrozenDictionary(StringComparer.Ordinal),rows.ToFrozenDictionary(StringComparer.Ordinal));
    }
}
