using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>One attended match as a passport shows it. <see cref="Party"/> is how many of the organization's members attended.</summary>
public sealed record PassportEntry(
    FixtureId FixtureId,
    DateOnly Date,
    string Match,
    string? Score,
    MatchdayVenue Venue,
    string Ground,
    string City,
    OrganizationId? OrganizationId,
    string With,
    int Party)
{
    public string? Country { get; init; }
}

/// <summary>
/// A supporter's or an organization's passport, projected from the stored stamps. Counts are of matches, so an organization's
/// match attended by four members counts once. Grounds and cities are listed in the order first visited; entries are oldest first.
/// </summary>
public sealed record PassportView(
    string Holder,
    int Matches,
    int HomeMatches,
    int AwayMatches,
    IReadOnlyList<string> Grounds,
    IReadOnlyList<string> Cities,
    DateOnly? FirstMatch,
    DateOnly? FirstAwayMatch,
    IReadOnlyList<PassportEntry> Entries)
{
    public IReadOnlyList<string> Countries { get; init; } = Array.Empty<string>();
}

public sealed partial class CampaignSimulator
{
    /// <summary>Whether the supporter holds a stamp for the fixture, that is, was recorded as attending it.</summary>
    public bool HasAttended(CharacterId characterId, FixtureId fixtureId) =>
        _world.PassportStamps.Any(stamp => stamp.CharacterId == characterId && stamp.FixtureId == fixtureId);

    /// <summary>Whether at least one member attended the fixture with the organization.</summary>
    public bool HasAttended(OrganizationId organizationId, FixtureId fixtureId) =>
        _world.PassportStamps.Any(stamp => stamp.OrganizationId == organizationId && stamp.FixtureId == fixtureId);

    /// <summary>
    /// The supporter's own passport: every match they attended, with whichever organization they went. It stays theirs when they
    /// change status or leave.
    /// </summary>
    public PassportView IndividualPassport(CharacterId characterId)
    {
        var character = GetCharacter(characterId);
        return Passport(character.Name, _world.PassportStamps.Where(stamp => stamp.CharacterId == characterId)
            .GroupBy(stamp => (stamp.FixtureId, stamp.OrganizationId)));
    }

    /// <summary>The organization's passport: every match at least one of its members attended with it.</summary>
    public PassportView OrganizationPassport(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        return Passport(organization.Name, _world.PassportStamps.Where(stamp => stamp.OrganizationId == organizationId)
            .GroupBy(stamp => (stamp.FixtureId, stamp.OrganizationId)));
    }

    private PassportView Passport(string holder, IEnumerable<IGrouping<(FixtureId FixtureId, OrganizationId? OrganizationId), PassportStamp>> matches)
    {
        var entries = matches
            .Select(match =>
            {
                var stamp = match.First();
                var fixture = _world.Fixtures.SingleOrDefault(item => item.Id == stamp.FixtureId);
                var party = stamp.OrganizationId is { } id
                    ? _world.PassportStamps.Count(item => item.FixtureId == stamp.FixtureId && item.OrganizationId == id)
                    : 1;
                return new PassportEntry(stamp.FixtureId, stamp.Date, fixture is null ? "an unrecorded match" : FixtureLabel(fixture),
                    fixture?.Result is { } score ? $"{score.HomeGoals}-{score.AwayGoals}" : null, stamp.Venue, stamp.Ground, stamp.City,
                    stamp.OrganizationId, stamp.OrganizationId is { } group ? OrganizationNameOf(group) : "Independent", party) { Country = stamp.Country };
            })
            .OrderBy(entry => entry.Date)
            .ThenBy(entry => entry.FixtureId.Value)
            .ToList();
        var away = entries.Where(entry => entry.Venue == MatchdayVenue.Away).ToList();
        return new PassportView(holder, entries.Count, entries.Count - away.Count, away.Count,
            entries.Select(entry => entry.Ground).Distinct(StringComparer.Ordinal).ToList(),
            entries.Select(entry => entry.City).Distinct(StringComparer.Ordinal).ToList(),
            entries.Count > 0 ? entries[0].Date : null, away.Count > 0 ? away[0].Date : null, entries)
        {
            Countries = entries.Select(entry => entry.Country).OfType<string>().Distinct(StringComparer.Ordinal).ToList()
        };
    }
}
