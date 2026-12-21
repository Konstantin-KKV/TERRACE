using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum WireScope { National, Regional, City, Club, Independent }

// A dated issue is an index into the public record. The desk can set a different
// emphasis but never supplies its own result, quote, turnout or venue.
public sealed record WireIssue(WireScope Scope, int Number, DateOnly Published, EventId Source,
    FixtureId? Fixture, EventId? Context, int Readers, int Budget, int Credibility, int Reputation,
    int Independence, int Cost, int Receipts, Guid Evidence)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WireCredits? Credits { get; init; }
}

public sealed partial class WorldState
{
    public PressWire? Wire { get; private set; }

    public void OpenWire()
    {
        if (!PressWire.Available(this)) throw new InvalidOperationException("The pilot press district is unavailable.");
        Wire ??= PressWire.Begin(this);
    }

    public void RestoreWire(PressWire archive)
    {
        if (Wire != null || !PressWire.Available(this))
            throw new InvalidDataException("This campaign has no pilot press district.");
        Wire = archive.Check(this);
    }
}

public sealed partial class PressWire(DateOnly started)
{
    public DateOnly Started { get; } = started;
    public Guid Opening { get; init; }
    public List<WireIssue> Issues { get; init; } = [];
    public List<WireScope> Muted { get; init; } = [];

    public IEnumerable<WireIssue> Feed() =>
        Issues.AsEnumerable().Reverse().Where(i => !Muted.Contains(i.Scope)).DistinctBy(i => i.Scope)
            .OrderByDescending(i => i.Published).ThenBy(i => i.Scope);

    private static readonly CountryId Domestic = new(new Guid("71000000-0000-0000-0000-000000000001"));
    private static readonly CityId Capital = DepotPlacement.Destination;
    private static readonly CityId North = new(new Guid("72000000-0000-0000-0000-000000000002"));
    private static readonly ClubId Stars = DepotPlacement.Club;
    private static readonly SeasonId Founding = new(new Guid("51000000-0000-0000-0000-000000000001"));
    private static readonly CompetitionId League = new(new Guid("50000000-0000-0000-0000-000000000001"));

    public static bool Available(WorldState w) =>
        w.Countries.ContainsKey(Domestic) &&
        w.History.Any(e => e.Type == "CampaignStarted" && e.Date <= w.CurrentDate) &&
        w.Cities.TryGetValue(Capital, out var home) && home.CountryId == Domestic &&
        w.Cities.TryGetValue(North, out var second) && second.CountryId == Domestic &&
        w.Clubs.TryGetValue(Stars, out var club) && club.City == home.Name &&
        w.Seasons.Any(s => s.Id == Founding && s.CompetitionId == League && s.Participants.Contains(Stars));

    private static Guid Receipt(WorldState w, DateOnly opened)
    {
        var launch = w.History.First(e => e.Type == "CampaignStarted");
        return new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { launch.Id, launch.Date, opened, District = Founding })).AsSpan(0,16));
    }

    internal static PressWire Begin(WorldState w) =>
        new(w.CurrentDate) { Opening = Receipt(w,w.CurrentDate), _cursor = w.History.Count };

    // The monthly close scans the new journal tail only. The cursor is local
    // to the current process; restore reconstructs it from dated evidence.
    private int _cursor;
    private static int Month(DateOnly day) => (day.Year - 1) * 12 + day.Month;
    private bool Candidate(HistoricalEvent e) => e.Date > Started && e.RestrictedTo == null &&
        e.Type is "FixtureResult" or "ChoreographyOutcome" or "ChantPerformance" or "CommunityEventResolved";

    public void CloseMonth(WorldState w)
    {
        var day = w.CurrentDate;
        if (day.Day != 1 || day <= Started || Issues.LastOrDefault()?.Published == day) return;
        var last = Month(day) - 1;
        var items = w.History.Skip(_cursor).Where(e => Candidate(e) && Month(e.Date) == last).ToList();
        _cursor = w.History.Count;
        if (items.Count > 0) Print(w, day, Gather(w, items));
    }

    internal PressWire Check(WorldState w)
    {
        if (Started > w.CurrentDate || !w.History.Any(e => e.Type == "CampaignStarted" && e.Date <= Started) ||
            Opening != Receipt(w,Started) || Issues == null || Muted == null || Muted.Count > Desks.Length || Muted.Distinct().Count() != Muted.Count ||
            Muted.Any(s => !Enum.IsDefined(s)))
            throw new InvalidDataException("Invalid press opening day or subscription.");

        var now = Month(w.CurrentDate);
        var replay = new PressWire(Started) { Opening = Opening };
        if (Staffed is { } began)
        {
            if (began < Started || began > w.CurrentDate || Contract != StaffKey(began,"staff"))
                throw new InvalidDataException("Invalid newsroom opening.");
            replay.OpenNewsrooms(began);
        }
        else if (Contract != null)
            throw new InvalidDataException("Missing newsroom.");
        var ids = Issues.SelectMany(i => i == null ? Array.Empty<EventId>() :
            i.Context is { } c ? new[] { i.Source, c } : new[] { i.Source }).ToHashSet();
        var journal = new List<HistoricalEvent>();
        var seen = new HashSet<EventId>();
        replay._cursor = w.History.Count;
        for (int i = 0; i < w.History.Count; i++)
        {
            var entry = w.History[i];
            if (ids.Contains(entry.Id) && !seen.Add(entry.Id)) throw new InvalidDataException("Ambiguous news citation.");
            if (!Candidate(entry)) continue;
            if (Month(entry.Date) < now) journal.Add(entry);
            else replay._cursor = Math.Min(i, replay._cursor);
        }
        foreach (var batch in Gather(w, journal).GroupBy(t => Month(t.Source.Date)).OrderBy(g => g.Key))
            replay.Print(w, new DateOnly(batch.Key / 12 + 1, batch.Key % 12 + 1, 1), batch);
        if (!replay.Issues.SequenceEqual(Issues)) throw new InvalidDataException("Press issues disagree with public evidence.");
        replay.Muted.AddRange(Muted);
        return replay;
    }

    private sealed record Story(HistoricalEvent Source, Fixture? Game, WorldVenue? Ground,
        CityId City, HistoricalEvent? Context, int Goals, int Margin, int Interest);

    private static IEnumerable<Story> Gather(WorldState w, List<HistoricalEvent> items)
    {
        if (items.Count == 0) yield break;
        var refs = items.ToLookup(e => e.Id);
        var scores = items.Where(e => e.Type == "FixtureResult" && e.RelatedEntityIds.Count == 3)
            .ToLookup(e => e.RelatedEntityIds.First());
        var stand = new Dictionary<FixtureId, List<(HistoricalEvent Entry, int Count)>>();
        void Link(FixtureId game, EventId receipt, Guid asset, OrganizationId owner, DateOnly date, int count, string type)
        {
            if (refs[receipt].ToArray() is not [var report] || report.Type != type || report.Date != date ||
                scores[game.Value].ToArray() is not [var score] || score.Date != date ||
                !report.RelatedEntityIds.Take(4).SequenceEqual(new[] {asset,owner.Value,game.Value,score.Id.Value})) return;
            if (!stand.TryGetValue(game,out var list)) stand[game] = list = [];
            list.Add((report,count));
        }

        foreach (var art in w.Choreographies)
            if (art.Outcome is { } outturn)
                Link(art.FixtureId,outturn.HistoryId,art.Id.Value,art.OrganizationId,outturn.ResolvedOn,
                    outturn.Participants,"ChoreographyOutcome");
        foreach (var song in w.ChantPlans)
            if (song.Outcome is { } performance)
                Link(song.FixtureId,performance.HistoryId,song.Id.Value,song.OrganizationId,performance.PerformedOn,
                    performance.Voices.Count,"ChantPerformance");

        foreach (var game in w.Fixtures)
        {
            if (game.Result is not { } result || !scores.Contains(game.Id.Value) ||
                scores[game.Id.Value].ToArray() is not [var source] || source.Date != game.Date ||
                !source.RelatedEntityIds.SequenceEqual(new[] {game.Id.Value,game.HomeClubId.Value,game.AwayClubId.Value}) ||
                w.GroundIdOf(game) is not { } location || !w.Venues.TryGetValue(location, out var ground) ||
                w.CountryOf(location)?.Id != Domestic ||
                !w.Clubs.TryGetValue(game.HomeClubId,out var host) || !w.Clubs.TryGetValue(game.AwayClubId,out var visitors) ||
                source.Description != $"{host.Name} v {visitors.Name}: {result.HomeGoals}-{result.AwayGoals}") continue;
            var context = stand.TryGetValue(game.Id,out var ties) ?
                ties.OrderByDescending(x => x.Entry.Type == "ChoreographyOutcome").ThenByDescending(x => x.Count)
                    .ThenBy(x => x.Entry.Id.Value).First() : default;
            yield return new Story(source,game,ground,ground.CityId,context.Entry,result.HomeGoals+result.AwayGoals,
                Math.Abs(result.HomeGoals-result.AwayGoals),context.Count);
        }
        foreach (var project in w.CommunityEvents)
        {
            if (project.Outcome is not { } outcome || refs[outcome.HistoryId].ToArray() is not [var source] ||
                source.Type != "CommunityEventResolved" || source.Date != project.EventDate || source.Date != outcome.Date ||
                !source.RelatedEntityIds.Take(2).SequenceEqual(new[] {project.Id.Value,project.OrganizationId.Value})) continue;
            var place = w.Cities.Values.FirstOrDefault(c => c.CountryId == Domestic && c.Name == project.Locality);
            if (place != null) yield return new Story(source,null,null,place.Id,null,0,0,outcome.Participants.Count);
        }
    }

    // Starting circulations and costs are fictional game terms, not estimates
    // of real readership. The account is separate from all player treasuries.
    private sealed record Desk(WireScope Scope, int Base, int Reserve, int Print, int Trust, int Independence);
    private static readonly Desk[] Desks =
    [
        new(WireScope.National, 9600, 100, 34, 72, 65),
        new(WireScope.Regional, 3200, 66, 23, 68, 79),
        new(WireScope.City, 1600, 46, 16, 65, 77),
        new(WireScope.Club, 2100, 53, 18, 54, 18),
        new(WireScope.Independent, 460, 28, 10, 58, 96)
    ];

    private static int Priority(WireScope scope,Story s) => scope switch
    {
        WireScope.National when s.Game != null => 10 + s.Goals,
        WireScope.Regional when s.Game != null && (s.City == Capital || s.City == North) => 20 - Math.Min(15,s.Margin),
        WireScope.City when s.City == Capital => s.Game == null ? 30 : s.Context != null ? 20 : 10,
        WireScope.Club when s.Game?.HomeClubId == Stars || s.Game?.AwayClubId == Stars =>
            s.Game?.HomeClubId == Stars ? 10 : 20,
        WireScope.Independent => s.Context?.Type == "ChoreographyOutcome" ? 40 : s.Context != null ? 30 :
            s.Game == null ? 20 : 10,
        _ => 0
    };

    private void Print(WorldState world, DateOnly day, IEnumerable<Story> leads)
    {
        var stories = leads.ToArray();
        foreach (var desk in Desks)
        {
            var last = Issues.LastOrDefault(i => i.Scope == desk.Scope);
            var prior = last?.Published ?? Started;
            var budget = Math.Min(2 * desk.Reserve,(last?.Budget ?? desk.Reserve) +
                Math.Max(0,Month(day)-Month(prior)-1)*(desk.Print / 3));
            if (budget < desk.Print) continue;
            var shift = Shift(desk.Scope,day);
            var pick = stories.Where(s => Priority(desk.Scope,s) > 0)
                .Select(s => (Lead:s, Letter:Correspondence(world,desk.Scope,day,s)))
                .OrderByDescending(t => t.Letter != null)
                .ThenByDescending(t => Priority(desk.Scope,t.Lead) + Preference(shift?.Editor,t.Lead))
                .ThenByDescending(t => Preference(shift?.Reporter,t.Lead))
                .ThenByDescending(t => t.Lead.Interest)
                .ThenByDescending(t => t.Lead.Source.Date).ThenBy(t => t.Lead.Source.Id.Value).FirstOrDefault();
            if (pick.Lead is not { } story) continue;
            if (shift != null && pick.Letter != null) shift = shift with { Letter = pick.Letter };
            int plate = shift?.Photographer.Beat == WireBeat.Terraces ? 1 : 2;
            var context = budget >= desk.Print+plate ? story.Context : null;
            // The existing print fee includes the regular staff. Preparing
            // an extra plate incurs a smaller cost with a stand specialist.
            var cost = desk.Print + (context == null ? 0 : plate);
            var quality = context != null ? 12 : story.Game != null ? 5 : 2;
            int trust = last?.Credibility ?? desk.Trust;
            trust += Math.Sign(desk.Trust + quality - trust);
            if (pick.Letter is { } letter)
            {
                // A clarification is disclosed with the observation. It is
                // evidence of follow-up, never another score or another fee.
                trust = Math.Min(100,trust + (letter.Correction != null ? 2 : 1));
            }
            var pull = Math.Min(14,story.Goals + (story.Game == null || context != null ? Math.Min(8,story.Interest) : 0));
            if (pick.Letter != null) pull += 2;
            int reputation = last?.Reputation ?? 50;
            reputation += Math.Sign(trust + pull - 8 - reputation);
            int target = desk.Base * (100 + 2 * pull + reputation - 58) / 100;
            var readers = ((last?.Readers ?? desk.Base) * 3 + target) / 4;
            int receipts = (desk.Print * readers + desk.Base / 2) / desk.Base;
            var citation = new { Started, story.Source.Id, story.Source.Date, story.Source.Description,
                story.City, Venue = story.Ground?.Id, Note = context?.Description };
            var seal = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(citation)).AsSpan(0,16));
            Issues.Add(new WireIssue(desk.Scope,(last?.Number ?? 0)+1,day,story.Source.Id,story.Game?.Id,
                context?.Id,readers,budget-cost+receipts,trust,reputation,desk.Independence,cost,receipts,seal) { Credits = shift });
        }
    }
}
