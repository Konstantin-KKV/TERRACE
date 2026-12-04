using System.Text.Json;
using Terrace.Core;

namespace Terrace.Application;

public sealed record VerifiedGround(string Region, string Country, string City, string Ground, string Club,
    double Latitude, double Longitude, string Source);

/// <summary>Offline reference geography. City points locate the city, never a stand or supporter group.</summary>
public static class VerifiedFootballDirectory
{
    private sealed record SourceRow(Guid ClubId, string Region, double Latitude, double Longitude, string Source);
    private static readonly Lazy<IReadOnlyList<VerifiedGround>> Directory = new(ReadDirectory);

    public static IReadOnlyList<VerifiedGround> Entries => Directory.Value;

    private static IReadOnlyList<VerifiedGround> ReadDirectory()
    {
        using var pack = Resource("verified-ground-directory");
        using var provenance = Resource("verified-ground-sources");
        var catalogue = new WorldState(DateOnly.MinValue, 0);
        var ids = FootballContentImporter.Import(catalogue, pack);
        var sources = (JsonSerializer.Deserialize<SourceRow[]>(provenance)
            ?? throw new InvalidDataException("Missing geographic sources.")).ToDictionary(row => new ClubId(row.ClubId));
        if (sources.Count != ids.Count) throw new InvalidDataException("Geographic source count differs from the club count.");

        var entries = new List<VerifiedGround>(ids.Count);
        foreach (var id in ids)
        {
            var club = catalogue.Clubs[id];
            var venue = catalogue.Venues[club.HomeVenueId!.Value];
            var city = catalogue.Cities[venue.CityId];
            var country = catalogue.Countries[city.CountryId];
            if (!sources.TryGetValue(id, out var source) || string.IsNullOrWhiteSpace(source.Region)
                || !double.IsFinite(source.Latitude) || Math.Abs(source.Latitude) > 90
                || !double.IsFinite(source.Longitude) || Math.Abs(source.Longitude) > 180
                || !Uri.TryCreate(source.Source, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException($"Missing or invalid geographic reference for {club.Name}.");
            entries.Add(new(source.Region, country.Name, city.Name, venue.Name, club.Name,
                source.Latitude, source.Longitude, source.Source));
        }
        return entries.OrderBy(item => item.Country, StringComparer.Ordinal).ThenBy(item => item.Club, StringComparer.Ordinal)
            .ToList().AsReadOnly();
    }

    private static Stream Resource(string name) =>
        typeof(VerifiedFootballDirectory).Assembly.GetManifestResourceStream($"Terrace.Content.{name}.json")
        ?? throw new InvalidDataException($"Missing bundled {name} resource.");
}
