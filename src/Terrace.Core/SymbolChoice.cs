using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum SymbolContext { Notebook, Yearbook }

/// <summary>Owner-only marginalia. The intensity belongs to this use alone. Zero clears an earlier choice.</summary>
public sealed record SymbolChoice(int Sequence,DateOnly Day,string Plate,SymbolContext Context,int Strength)
{
    public const string Evidence = "PrivateSymbolChoice";
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var key = FormattableString.Invariant($"symbols/{career.StartedId.Value:D}/{Sequence}/{Day.DayNumber}/{Plate}/{(int)Context}/{Strength}");
        var id = new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16)));
        return new(id,Day,Evidence,"Personal notebook updated.",[career.CharacterId.Value])
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SymbolChoice>? SymbolChoices { get; set; }
    public int SymbolStrength(string plate,SymbolContext context) =>
        SymbolChoices?.FindLast(c => c.Context == context && c.Plate == plate)?.Strength ?? 0;
    public SymbolRecord? PersonalMark(SymbolContext context,DateOnly asOf) =>
        SymbolChoices?.Where(c => c.Day <= asOf && c.Context == context)
            .GroupBy(c => c.Plate).Select(g => g.Last()).Where(c => c.Strength > 0)
            .OrderByDescending(c => c.Strength).ThenByDescending(c => c.Sequence)
            .Select(c => SymbolRegistry.Resolve(c.Plate)).FirstOrDefault();
}
