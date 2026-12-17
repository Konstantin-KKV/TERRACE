using System.Text.Json;

namespace Terrace.Application;

/// <summary>Local wording at the display boundary. Saved terms and votes use the
/// original strings. Unknown text belongs to its author and stays intact.</summary>
public static class RegionalPrinciples
{
    private static readonly IReadOnlyDictionary<string,string> Russian=Load("principles");
    private static readonly IReadOnlyDictionary<string,string> Places=Load("seats");

    public static string MeetingPlace(string original,bool russian) =>
        russian && Places.TryGetValue(original,out var name) ? name : original;

    private static Dictionary<string,string> Load(string kind)
    {
        using var stream=typeof(RegionalPrinciples).Assembly
            .GetManifestResourceStream($"Terrace.Content.regional-{kind}-ru.json")
            ?? throw new InvalidDataException($"Missing translations for {kind}.");
        using var doc=JsonDocument.Parse(stream);
        var terms=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var term in doc.RootElement.EnumerateObject())
        {
            var label=term.Value.GetString();
            if(string.IsNullOrWhiteSpace(term.Name) || string.IsNullOrWhiteSpace(label) ||
                label.Any(char.IsControl) || !terms.TryAdd(term.Name,label))
                throw new InvalidDataException($"Invalid or repeated translation for {kind}.");
        }
        return terms;
    }

    public static string Render(string original,bool russian) =>
        russian && Russian.TryGetValue(original,out var text) ? text : original;

    public static string RenderList(string original,bool russian)
    {
        if(!russian || !original.Contains(", ",StringComparison.Ordinal)) return Render(original,russian);
        // Older dossier entries join several terms in one field. Avoid treating
        // commas inside an authored sentence as boundaries between principles.
        var terms=original.Split(", ");
        return terms.All(Russian.ContainsKey) ? string.Join(", ",terms.Select(t=>Russian[t])) : original;
    }
}
