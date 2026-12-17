namespace Terrace.Core;

/// <summary>A fictional change of club ownership. The evidence is limited to already completed league seasons.</summary>
public sealed record RegionalReview(EventId PreviousDrop, EventId LatestDrop, int Relegations, int HomeVisits,
    int HomeBookings, AccessClimate Climate)
{
    public const string Trust = "Local members' trust";
    public const string Cooperative = "Ground share cooperative";
    public const string Consortium = "Stadium operating partnership";
    public const int NoticeDays = 10;
    public string Owner() => HomeBookings > 0 && HomeVisits >= 3 * HomeBookings ? Cooperative : Consortium;
    public string Announcement(string club, DateOnly transfer) =>
        $"Fictional club file · {club} · {Relegations} relegations in six seasons. " +
        $"{HomeVisits} attendances on {HomeBookings} paid home bookings last season. " +
        $"{Owner()} takes over on {transfer:yyyy-MM-dd}. The association has opened a separate review of admission rules.";
}

public sealed partial class WorldState
{
    // One summer window per active two-division calendar. Examine the actual relegated clubs,
    // never the selected group, its nationality, or today's table when replaying an old case.
    public (ClubId Club, RegionalReview File)? RegionalOpening(LeagueCalendar calendar, DateOnly day)
    {
        if (day.Month != 7 || day.Day != 25 || day.Year < 2030 || !AccessInquiry.CanOpen(day)) return null;
        var upper = Seasons.Where(s => s.CompetitionId == calendar.Upper && s.CompletedOn < day)
            .Select(s => s.Id.Value).ToHashSet();
        if (upper.Count < 4) return null;
        var movements = History.Where(h => h.Type == LeagueCalendar.MoveRecord &&
                h.Date < day && h.Date > day.AddYears(-6) && upper.Contains(h.RelatedEntityIds.FirstOrDefault()))
            .OrderByDescending(h => h.Date).ToArray();
        if (movements.Length < 2 || movements[0].Date.Year != day.Year) return null;
        // Vatra trades two, three or four clubs. Movement links list both season IDs,
        // followed by the promoted and then relegated clubs. Other leagues can shrink.
        IEnumerable<Guid> Relegated(HistoricalEvent h) => h.RelatedEntityIds.Skip(2 +
            (calendar.CrossDivision ? (h.RelatedEntityIds.Count-2)/2 : calendar.Up));
        var candidates = Relegated(movements[0]).Select(id => (Club: new ClubId(id),
            Drops: movements.Where(h => Relegated(h).Contains(id)).ToArray()))
            .Where(item => item.Drops.Length >= 2).OrderByDescending(item => item.Drops.Length)
            .ThenBy(item => item.Club.Value);
        foreach (var (club, drops) in candidates)
        {
            if (CountryOf(club) is not { } country || !Organizations.Values.Any(o => o.ClubId == club))
                continue;
            var home = Fixtures.Where(f => f.HomeClubId == club && f.Date < day && f.Date >= day.AddYears(-1)
                    && f.Kind == FootballFixtureKind.Club && f.Result != null).Select(f => f.Id).ToHashSet();
            var bookings = MatchdayPlans.Where(p => p.Outcome != null && p.Venue == MatchdayVenue.Home &&
                p.Cost > 0 && home.Contains(p.FixtureId)).ToList();
            int visits = bookings.Sum(p => p.Outcome!.Attendance);
            // Pressure rises with repeat drops. A well attended local circuit can sustain the incumbent.
            int strain = bookings.Count == 0 ? 10 : visits < bookings.Count * 2 ? 20 : 0;
            int chance = Math.Min(90, 43 + 17 * (drops.Length - 2) + strain);
            var draw = AccessReview.Draw(RandomSeed, country.Id, day, 5401, 100);
            if (draw >= chance) return null;
            var climate = drops.Length > 2 || strain == 20 ? AccessClimate.Volatile :
                bookings.Count > 0 && visits >= bookings.Count * 4 ? AccessClimate.Deliberate : AccessClimate.Standard;
            return (club, new RegionalReview(drops[1].Id, drops[0].Id, drops.Length, visits, bookings.Count, climate));
        }
        return null;
    }
}
