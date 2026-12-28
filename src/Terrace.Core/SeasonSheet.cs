namespace Terrace.Core;

public enum ProgrammeTheme { Opening, DoubleRound, Break, International, Review }

/// <summary>One optional supplement to an actual story evening. The dates belong
/// to the club's competition, including calendars that cross the new year.</summary>
public sealed record SeasonSheet(ProgrammeTheme Theme, SeasonId? Season, FixtureId First,
    FixtureId? Second = null, EventId? Source = null)
{
    public decimal Price() => Theme switch
    {
        ProgrammeTheme.Opening => 5, ProgrammeTheme.DoubleRound => 11,
        ProgrammeTheme.Break => 4, ProgrammeTheme.International => 9, ProgrammeTheme.Review => 8,
        _ => throw new InvalidDataException("Unknown programme theme.")
    };

    public int Stories() => Theme switch
    {
        ProgrammeTheme.Break => 4, ProgrammeTheme.Review => 6, ProgrammeTheme.International => 5, _ => 3
    };

    public IEnumerable<Guid> Sources()
    {
        yield return First.Value;
        if (Second is { } second) yield return second.Value;
        if (Season is { } season) yield return season.Value;
        if (Source is { } source) yield return source.Value;
    }

    // Reconstruct against the named programme on load. A later agreement or a new
    // competition can add a choice, but must never displace a prior paid order.
    public static IEnumerable<SeasonSheet> Available(WorldState w, OrganizationId owner,
        DateOnly signed, DateOnly due, IReadOnlyDictionary<FixtureId,Fixture>? fixtures=null)
    {
        if (due <= signed || !w.Organizations.TryGetValue(owner,out var group)) yield break;
        var club = group.ClubId;
        fixtures ??= w.Fixtures.ToDictionary(m => m.Id);
        foreach (var agreement in w.InternationalPrograms)
        {
            if (agreement.OrganizerId != owner || agreement.AgreedOn > signed ||
                !fixtures.TryGetValue(agreement.FixtureId,out var match) || match.Date==due ||
                Math.Abs(match.Date.DayNumber-due.DayNumber)>5) continue;
            yield return new(ProgrammeTheme.International,null,match.Id,Source:agreement.AgreementHistoryId);
        }

        foreach (var season in w.Seasons)
        {
            if (!season.Participants.Contains(club) || season.CompletedOn is { } done &&
                due.DayNumber-done.DayNumber>28) continue;
            var dates = season.FixtureIds.Select(id => fixtures[id])
                .Where(m => m.Kind == FootballFixtureKind.Club && (m.HomeClubId==club || m.AwayClubId==club))
                .OrderBy(m=>m.Date).ToArray();
            if (dates.Length<4) continue;
            var opening=dates[0];
            if (opening.Date.DayNumber-due.DayNumber is >=1 and <=35)
                yield return new(ProgrammeTheme.Opening,season.Id,opening.Id);
            if (season.CompletedOn is { } closed && closed<=signed && season.CompletionHistoryId is { } proof &&
                due.DayNumber-closed.DayNumber is >=1 and <=28 && dates[^1].Result!=null)
                yield return new(ProgrammeTheme.Review,season.Id,opening.Id,dates[^1].Id,proof);
            for (int i=1;i<dates.Length;i++)
            {
                var a=dates[i-1];
                var b=dates[i];
                if (a.Date>=due || b.Date<=due) continue;
                int gap=b.Date.DayNumber-a.Date.DayNumber;
                if (gap<=4) yield return new(ProgrammeTheme.DoubleRound,season.Id,a.Id,b.Id);
                if (gap>=21) yield return new(ProgrammeTheme.Break,season.Id,a.Id,b.Id);
                break;
            }
        }
    }
}
