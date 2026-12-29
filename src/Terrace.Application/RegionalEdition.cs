using Terrace.Core;

namespace Terrace.Application;

/// <summary>Counts at the opening draw, independent of subsequent promotion or a particular save.</summary>
public sealed record RegionalEdition(string Key, string CountryRu, string Top, string Feeder, int Clubs,
    int Cities, DateOnly FirstRound, DateOnly LastRound)
{
    public static RegionalEdition Read(string key)
    {
        var book = CircuitRegister.For(key);
        if (book.Key != key || book.Schedule is not { } season || book.Regions.Count != 1)
            throw new InvalidDataException("This register has no standalone calendar.");
        var area = book.Regions.Single();
        var dates = season.TopDates.Concat(season.FeederDates);
        return new(key, area.CountryRu, season.TopName, season.FeederName,
            area.Memberships.Where(m => m.Covers(book.Epoch)).Select(m => m.Club).Distinct().Count(),
            area.Cities.Count, dates.Min(), dates.Max());
    }
}
