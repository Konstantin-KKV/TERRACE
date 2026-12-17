namespace Terrace.Core;

/// <summary>A home-and-away tie between one incumbent and one challenger.</summary>
public sealed record DivisionTie(ClubId Incumbent, ClubId Challenger, Fixture First, Fixture Return,
    ClubId? Winner, bool OnKicks)
{
    public bool Changed => Winner == Challenger;
    public bool AwayGoalsDecided => Winner.HasValue && !OnKicks &&
        LeagueCalendar.IsZellijGame(Return) && Aggregate is { } total && total.Scored==total.Against;

    // Goals in winner-first order. Kicks decide progression but never add to this score.
    public (int Scored,int Against)? Aggregate
    {
        get
        {
            if (Winner is not { } winner || First.Result is not { } a || Return.Result is not { } b) return null;
            int home=a.HomeGoals+b.AwayGoals, away=a.AwayGoals+b.HomeGoals;
            return winner==First.HomeClubId ? (home,away) : (away,home);
        }
    }
}

public sealed record DivisionChallenge(DateOnly DrawnOn, DivisionTie Fourth, DivisionTie Third, bool Seeded=false)
{
    public bool Complete => Fourth.Winner.HasValue && Third.Winner.HasValue;
    public DateOnly Decision => Third.Return.Date;
    public DivisionTie[] Ties => [Fourth, Third];
    public PromotionRound Round => new(Seeded ? "4–5 / 3–6" : "13–4 / 14–3", DrawnOn,
        [Fourth.First, Third.First, Fourth.Return, Third.Return]);
}

public sealed partial record LeagueCalendar
{
    public const string Vatra = "terrace-vatra";
    public const string Zellij = "terrace-zellij";
    public bool UseAwayGoals => Code == 16;
    public bool CrossDivision => Code is 12 or 16;
    public const int ReturnOffset = 9;
    public static bool IsZellijGame(Fixture game) =>
        game.Id.Value.ToString("N").StartsWith("8e100000", StringComparison.Ordinal);
    public static bool IsChallengeGame(Fixture game) =>
        game.Id.Value.ToString("N").StartsWith("8e0c0000", StringComparison.Ordinal) || IsZellijGame(game);

    public DivisionChallenge? Challenge(WorldState world, LeagueSeason upper, LeagueSeason lower)
    {
        if (!CrossDivision || upper.CompetitionId != Upper || lower.CompetitionId != Second ||
            lower.CompletedOn is not { } end || upper.CompletedOn != end) return null;
        int year = end.Year-1;
        if (year < Epoch || end != LastLower(year) || upper.Id != Id(year,true) || lower.Id != Id(year,false))
            throw new InvalidDataException("A division challenge needs two tables from the same season.");
        var ids = upper.FixtureIds.Concat(lower.FixtureIds).ToHashSet();
        var games = world.Fixtures.Where(g => ids.Contains(g.Id)).ToList();
        var a = Places(upper,games);
        var b = Places(lower,games);
        Fixture Leg(int index, ClubId host, ClubId visitor, int offset)
        {
            var id = new FixtureId(new Guid($"8e{Code:x2}0000-0000-{Code:x4}-{year:x4}-{index:x12}"));
            var expected = new Fixture(id,host,visitor,end.AddDays(offset)) { Provenance=DataProvenance.Simulated };
            var game = world.Fixtures.FirstOrDefault(g => g.Id == id);
            if (game == null && expected.Date > world.CurrentDate) return expected;
            if (game == null || game with {Result=null} != expected ||
                game.Result.HasValue != (game.Date <= world.CurrentDate))
                throw new InvalidDataException("Invalid challenge leg, participants, date or result.");
            return game;
        }
        DivisionTie Pair(int number, ClubId holder, ClubId visitor, bool holderFirst)
        {
            var (home,away) = holderFirst ? (holder,visitor) : (visitor,holder);
            var first = Leg(number,home,away,5);
            var last = Leg(number+2,away,home,ReturnOffset);
            bool kicks=false;
            ClubId? winner = last.Result == null ? null : Decider(world.RandomSeed,last,first,out kicks);
            return new(holder,visitor,first,last,winner,kicks);
        }
        return new(end, Pair(1,a[12],b[3],false), Pair(2,a[13],b[2],!UseAwayGoals));
    }

    private (LeagueSeason Owner,PromotionRound Draw)? DrawChallenge(WorldState world, DateOnly day)
    {
        if (day.Year <= Epoch || day != LastLower(day.Year-1)) return null;
        var a = world.Seasons.Last(s => s.CompetitionId == Upper);
        var b = world.Seasons.Last(s => s.CompetitionId == Second);
        var draw = Challenge(world,a,b)?.Round ?? throw new InvalidOperationException("Both leagues must finish first.");
        if (draw.Games.Any(game => world.Fixtures.Any(f => f.Id == game.Id)))
            throw new InvalidOperationException("A division challenge is already scheduled.");
        world.Fixtures.AddRange(draw.Games);
        return (b,draw);
    }
}
