using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Local index over existing passport marks, with no synthetic visits or persisted selection.</summary>
public sealed class VisitArchive
{
    public sealed record Leaf(PassportEntry Visit, LeagueSeason? Season, string Competition,
        int NumberHere, DateOnly FirstHere, ChoreographyResult? Display, int Print, string Searchable);

    public IReadOnlyList<Leaf> Pages { get; }

    public VisitArchive(IEnumerable<PassportEntry> tickets, IEnumerable<LeagueSeason> seasons,
        IReadOnlyDictionary<FixtureId, ChoreographyResult> displays, Func<PassportEntry,string> localDescription,
        Func<FixtureId,string> outsideLeague)
    {
        var dates = tickets.OrderBy(t => t.Date).ToArray();
        var wanted = dates.Select(t => t.FixtureId).ToHashSet();
        var byGame = new Dictionary<FixtureId, LeagueSeason>();
        foreach (var season in seasons)
            foreach (var game in season.FixtureIds)
                if (wanted.Contains(game)) byGame.TryAdd(game, season);

        var visits = new Dictionary<(string City, string Ground), (int Count, DateOnly Date)>();
        var pages = new List<Leaf>(dates.Length);
        foreach (var ticket in dates)
        {
            var id = ticket.FixtureId;
            var at = (ticket.City,ticket.Ground);
            var (previous, date) = visits.GetValueOrDefault(at,(0,ticket.Date));
            visits[at] = (previous+1,date);
            var season = byGame.GetValueOrDefault(id);
            string competition = season?.CompetitionName ?? outsideLeague(id);
            ChoreographyResult? display = displays.TryGetValue(id,out var shown) ? shown : null;
            var words = string.Join(" ",ticket.Match,localDescription(ticket),ticket.City,ticket.Ground,
                ticket.Score,ticket.Country,competition,season?.Name,ticket.Date.ToString("yyyy-MM-dd"));
            pages.Add(new(ticket,season,competition,previous+1,date,display,PrintKey(ticket,display),words));
        }
        pages.Reverse();
        Pages = pages;
    }

    // Use fixed byte order and a stable hash. An unrelated ticket, filter or language
    // change must not change the print chosen for a historical fixture.
    private static int PrintKey(PassportEntry ticket, ChoreographyResult? display)
    {
        uint h = (uint)ticket.Date.Month;
        foreach (var b in ticket.FixtureId.Value.ToByteArray()) h = unchecked(h*16777619u ^ b);
        if (ticket.OrganizationId is { } group)
            foreach (var b in group.Value.ToByteArray()) h = unchecked(h*16777619u ^ b);
        foreach (var c in ticket.Score ?? "") h = unchecked(h*16777619u ^ c);
        if (display is { } result) h = unchecked(h*16777619u ^ ((uint)result+1));
        return (int)(h & int.MaxValue);
    }

    public IEnumerable<Leaf> Find(int? year = null, string? season = null, string? competition = null,
        string? venue = null, MatchdayVenue? end = null, bool first = false, bool shows = false, string? query = null)
    {
        var terms = (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Pages.Where(p => (year == null || p.Visit.Date.Year == year)
            && (season == null || p.Season?.DisplayName == season)
            && (competition == null || p.Competition == competition)
            && (venue == null || p.Visit.Ground == venue)
            && (end == null || p.Visit.Venue == end)
            && (!first || p.NumberHere == 1) && (!shows || p.Display != null)
            && terms.All(word => p.Searchable.Contains(word,StringComparison.OrdinalIgnoreCase)));
    }
}
