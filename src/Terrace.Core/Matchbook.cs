using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

// Reference-only geography. A campaign never enrolls a club or relocates a
// person by consulting this index. Keys refer to places, not political units.
public sealed record BookTown(int Key, string Name, string Local, string Ru, string Alias, double Latitude, double Longitude)
{
    public CityId Id => new(new Guid(FormattableString.Invariant($"cb7a23c1-07aa-478d-b06f-{Key:D12}")));
    public bool Named(string text) => new[] { Name, Local, Ru, Alias }.Contains(text, StringComparer.OrdinalIgnoreCase);
}
public sealed record BookRegion(int City, string Region, string RegionRu, string Recognition, DateOnly RecognisedOn,
    string Administration, DateOnly ObservedOn);
public sealed record BookClub(string Key, int City, string Name, string Local, string Ru, string Association, string League,
    string Edition, DateOnly ListedOn);
public sealed record BookMatch(int Number, DateOnly On, string Home, string Away, int Venue, string Ground, string GroundRu)
{
    public Guid Id => new(FormattableString.Invariant($"15d72f9b-437b-40cb-b910-{Number:D12}"));
    public IReadOnlyList<Guid> Links(CharacterId who, Guid invoice, Matchbook book) =>
        [who.Value, invoice, Id, book.City(book.Team(Home).City).Id.Value, book.City(Venue).Id.Value];
}
public sealed record Matchbook(int Version, DateOnly Released, IReadOnlyList<BookTown> Places, IReadOnlyList<BookRegion> Regions,
    IReadOnlyList<BookClub> Clubs, IReadOnlyList<BookMatch> Reports)
{
    // Each released edition remains immutable. Never correct a historical
    // training exercise by looking up a present-day club address.
    private static readonly Lazy<Matchbook> Edition = new(() =>
    {
        using var stream = typeof(Matchbook).Assembly.GetManifestResourceStream("Terrace.Core.Content.matchbooks-v1.json")
            ?? throw new InvalidDataException("Missing matchbook.");
        var data = JsonSerializer.Deserialize<Matchbook>(stream, new JsonSerializerOptions {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow }) ?? throw new InvalidDataException("No matchbook.");
        data.Validate();
        return data with { Places = Array.AsReadOnly(data.Places.ToArray()), Regions = Array.AsReadOnly(data.Regions.ToArray()),
            Clubs = Array.AsReadOnly(data.Clubs.ToArray()), Reports = Array.AsReadOnly(data.Reports.ToArray()) };
    });
    public static Matchbook First => Edition.Value;
    public BookTown City(int key) => Places.Single(p => p.Key == key);
    public BookClub Team(string key) => Clubs.Single(c => c.Key == key);
    public BookMatch? Sheet(int number) => Reports.SingleOrDefault(r => r.Number == number);
    public void Validate()
    {
        if (Version != 1 || Released != new DateOnly(2026,6,26) || Places.Count != 4 || Regions.Count != 2 ||
            Clubs.Count != 2 || Reports.Count != 2 || Places.Select(p => p.Key).Distinct().Count() != Places.Count ||
            Places.Any(p => p.Key <= 0 || p.Latitude is < -90 or > 90 || p.Longitude is < -180 or > 180 ||
                !double.IsFinite(p.Latitude) || !double.IsFinite(p.Longitude) ||
                new[] {p.Name,p.Local,p.Ru,p.Alias}.Any(string.IsNullOrWhiteSpace)) ||
            Regions.Select(r => r.City).Distinct().Count() != Regions.Count ||
            Regions.Any(r => !Places.Any(p => p.Key == r.City) || r.Recognition != "UA" || r.RecognisedOn > Released ||
                r.Administration != "partial-occupation-RF" || r.ObservedOn > Released) ||
            Clubs.Select(c => c.Key).Distinct().Count() != Clubs.Count ||
            Clubs.Any(c => !Regions.Any(r => r.City == c.City) || c.Association != "UAF" || c.League != "UPL" ||
                c.Edition != "2026/27" || c.ListedOn != Released) ||
            Reports.Select(r => r.Number).Distinct().Count() != Reports.Count ||
            Reports.Any(r => r.Number <= 0 || r.On >= Released || r.Home == r.Away || !Clubs.Any(c => c.Key == r.Home) ||
                !Clubs.Any(c => c.Key == r.Away) || !Places.Any(p => p.Key == r.Venue) || string.IsNullOrWhiteSpace(r.Ground)))
            throw new InvalidDataException("Invalid matchbook references.");
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore] public bool HasMatchbook => Activities.Any(a => a.ReportNumber != null)
        || Descriptions?.Any(d => d.Description?.BirthCity != null) == true;
}
