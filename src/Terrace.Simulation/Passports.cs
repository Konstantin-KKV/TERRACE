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
    public VenueId? GroundId { get; init; }
    public GroundKey Site=>GroundKey.Of(GroundId,City,Ground);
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

    /// <summary>Return only the reader's own attendance evidence behind a private guest meeting.</summary>
    public PassportStamp? PersonalMeetingStamp(EventId id, CharacterId reader)
    {
        if (_world.Career is not { } career || career.CharacterId != reader ||
            career.Commitments.FirstOrDefault(c => c.RecordId == id) is not
                { Kind: CareerCommitmentKind.MeetSupporter, Subject: { } game, Counterpart: { } guest, OrganizationId: { } group } meeting ||
            _world.History.FirstOrDefault(h => h.Id == id) is not
                { Type: GuestConversation.Evidence, RestrictedTo.Count: 0, RelatedEntityIds.Count: 6 or 7 } note ||
            note.Date != meeting.On || !_world.GuestSectors.ContainsKey(new FixtureId(game))) return null;
        var mine = _world.PassportStamps.FirstOrDefault(s => s.FixtureId.Value == game && s.CharacterId == reader);
        var theirs = _world.PassportStamps.FirstOrDefault(s => s.FixtureId.Value == game && s.CharacterId == guest);
        if (mine is not { Venue: MatchdayVenue.Away } || theirs is not { Venue: MatchdayVenue.Away } ||
            theirs.OrganizationId != group || mine.Date != theirs.Date) return null;
        var proof = new GuestConversation(mine, theirs,
            note.RelatedEntityIds.Count == 7 ? new EventId(note.RelatedEntityIds.Last()) : null);
        return proof.Receipt(meeting.On) == id && note.RelatedEntityIds.SequenceEqual(proof.References()) ? mine : null;
    }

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
        // Index only the requested matches. A personal passport still counts
        // everyone who travelled with the holder, including other members.
        var groups = matches.ToList();
        var parties = groups.Where(g => g.Key.OrganizationId.HasValue)
            .ToDictionary(g => g.Key, _ => 0);
        if (parties.Count != 0)
            foreach (var stamp in _world.PassportStamps)
            {
                var key = (stamp.FixtureId, stamp.OrganizationId);
                if (parties.TryGetValue(key, out var count)) parties[key] = count + 1;
            }
        var wanted = groups.Select(g => g.Key.FixtureId).ToHashSet();
        var fixtures = new Dictionary<FixtureId, Fixture>();
        if (wanted.Count != 0)
            foreach (var fixture in _world.Fixtures)
                if (wanted.Contains(fixture.Id)) fixtures.Add(fixture.Id, fixture);

        var entries = groups
            .Select(match =>
            {
                var stamp = match.First();
                var fixture = fixtures.GetValueOrDefault(stamp.FixtureId);
                var party = parties.GetValueOrDefault(match.Key, 1);
                return new PassportEntry(stamp.FixtureId, stamp.Date, fixture is null ? "an unrecorded match" : FixtureLabel(fixture),
                    fixture?.Result is { } score ? $"{score.HomeGoals}-{score.AwayGoals}" : null, stamp.Venue, stamp.Ground, stamp.City,
                    stamp.OrganizationId, stamp.OrganizationId is { } group ? OrganizationNameOf(group) : "Independent", party)
                    { Country = stamp.Country, GroundId=fixture==null ? null : _world.GroundIdOf(fixture) };
            })
            .OrderBy(entry => entry.Date)
            .ThenBy(entry => entry.FixtureId.Value)
            .ToList();
        var away = entries.Where(entry => entry.Venue == MatchdayVenue.Away).ToList();
        return new PassportView(holder, entries.Count, entries.Count - away.Count, away.Count,
            entries.DistinctBy(entry=>entry.Site).Select(entry => entry.Ground).ToList(),
            entries.Select(entry => entry.City).Distinct(StringComparer.Ordinal).ToList(),
            entries.Count > 0 ? entries[0].Date : null, away.Count > 0 ? away[0].Date : null, entries)
        {
            Countries = entries.Select(entry => entry.Country).OfType<string>().Distinct(StringComparer.Ordinal).ToList()
        };
    }
}
