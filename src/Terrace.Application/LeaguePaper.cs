using Terrace.Core;

namespace Terrace.Application;

public sealed record LocalScore(Fixture Match,EventId Record);
public sealed record LocalEdition(SeasonId Season,string Year,int Round,DateOnly Published,
    LocalScore Lead,LocalScore Other);

/// <summary>One issue per completed round in a declared fictional competition.
/// The founding editor's club receives the lead. Played scores and dates come from
/// the public fixture records. No generated quotes or contemporary roster lookups.</summary>
public sealed record LeaguePaper(Guid Id,LocalPublication Title,string League,CharacterId Editor,
    string FoundingEditor,IReadOnlyList<LocalEdition> Editions)
{
    public static LeaguePaper? Read(WorldState world,OrganizationId observer)
    {
        if (world.Sandbox == null || !world.Organizations.TryGetValue(observer,out var group)) return null;
        var country = world.Sandbox.Countries.SingleOrDefault(c =>
            c.Ends.Any(t => c.Key("club",t.Number) == group.ClubId.Value));
        if (country?.Publication is not { } title || country.Register is not { } register) return null;
        var end = country.Ends.Single(t => t.Number == title.EditorEnd);
        var club = new ClubId(country.Key("club",end.Number));
        var editor = new CharacterId(country.Key("partner",end.Number));
        var fixtures = world.Fixtures.ToDictionary(f => f.Id);
        var sources = world.History.Where(h => h.Type == "FixtureResult" && h.RestrictedTo == null &&
            h.Date <= world.CurrentDate && h.RelatedEntityIds.Count == 3).ToLookup(h => h.RelatedEntityIds.First());
        var editions = new List<LocalEdition>();
        foreach (var season in world.Seasons.Where(s => s.CompetitionId.Value == register.Competition))
        {
            if (!season.Participants.Contains(club) || season.FixtureIds.Any(id => !fixtures.ContainsKey(id))) continue;
            var dates = season.FixtureIds.Select(id => fixtures[id]).GroupBy(f => f.Date).OrderBy(g => g.Key);
            int round = 0;
            foreach (var games in dates)
            {
                round++;
                if (games.Key > world.CurrentDate || games.Count() != 2 || games.Any(f => f.Result == null) ||
                    !games.SelectMany(f => new[] { f.HomeClubId,f.AwayClubId }).ToHashSet().SetEquals(season.Participants)) continue;
                var scores = games.OrderByDescending(g => g.HomeClubId == club || g.AwayClubId == club).Select(g =>
                {
                    var proof = sources[g.Id.Value].Where(e => e.Date == g.Date &&
                        e.RelatedEntityIds.SequenceEqual([g.Id.Value,g.HomeClubId.Value,g.AwayClubId.Value])).Take(2).ToArray();
                    return proof.Length == 1 ? new LocalScore(g,proof[0].Id) : null;
                }).ToArray();
                if (scores[0] is { } lead && scores[1] is { } other)
                    editions.Add(new(season.Id,season.Name,round,games.Key,lead,other));
            }
        }
        return new(country.Key("publication"),title,country.League,editor,end.Partner,
            editions.OrderByDescending(e => e.Published).ToArray());
    }
}
