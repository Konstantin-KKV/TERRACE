namespace Terrace.Core;

public enum TieBreak { Score, Standings, Kicks }
public sealed record FiligranaBracket(ClubId[] LeagueOrder,int Gap,PromotionRound[] Rounds,
    ClubId? Winner, IReadOnlyDictionary<FixtureId,TieBreak> Decisions)
{
    public bool Direct => Gap>14;
}

public sealed partial record LeagueCalendar
{
    public const string Filigrana="terrace-filigrana";
    public bool ItalianPlayoff=>Code==13;
    internal static bool ItalianSecond(CompetitionId id) =>
        id.Value==new Guid("77000000-0000-0008-000d-000000000002");

    private static FixtureId ItalianId(int year,int index) =>
        new(new Guid($"8e0d0000-0000-000d-{year:x4}-{index:x12}"));
    public static bool IsItalianTie(Fixture game) =>
        game.Id.Value.ToString("N").StartsWith("8e0d0000",StringComparison.Ordinal);

    public static bool DirectThird(int points,int fourth) => points-fourth>14;

    // The higher seed hosts the deciding match. Over two legs, a win and a draw
    // always beat a draw and a loss. Aggregate goals break split wins. Only an
    // exact deadlock in a final between teams level in the league can go to kicks.
    public static (ClubId Club,TieBreak Method) ItalianWinner(int seed,Fixture last,Fixture? first=null,
        bool levelFinal=false)
    {
        if(levelFinal && first==null) throw new InvalidOperationException("The final has two legs.");
        var winner=Decider(seed,last,first,out bool tied);
        if(!tied) return (winner,TieBreak.Score);
        return levelFinal ? (winner,TieBreak.Kicks) : (last.HomeClubId,TieBreak.Standings);
    }

    public FiligranaBracket? ItalianDraw(WorldState world,LeagueSeason season)
    {
        if(!ItalianPlayoff || season.CompetitionId!=Second || season.CompletedOn is not { } end ||
            end.Year<2027 || end!=LastLower(end.Year-1)) return null;
        int year=end.Year-1;
        var ids=season.FixtureIds.ToHashSet();
        var played=world.Fixtures.Where(f=>ids.Contains(f.Id)).ToArray();
        var table=LeagueTable.Project(season,played);
        var order=OrderedPlaces(season,table);
        var scores=table.ToDictionary(r=>r.ClubId,r=>r.Points);
        var rounds=new List<PromotionRound>();
        var decisions=new Dictionary<FixtureId,TieBreak>();
        FiligranaBracket State(ClubId? winner=null) =>
            new(order,scores[order[2]]-scores[order[3]],rounds.ToArray(),winner,decisions);
        if(DirectThird(scores[order[2]],scores[order[3]])) return State(order[2]);

        Fixture Game(int index,ClubId home,ClubId away,int offset)
        {
            var id=ItalianId(year,index);
            var expected=new Fixture(id,home,away,end.AddDays(offset)){Provenance=DataProvenance.Simulated};
            var game=world.Fixtures.FirstOrDefault(f=>f.Id==id);
            if(game==null && expected.Date>world.CurrentDate) return expected;
            if(game==null || game with {Result=null}!=expected || game.Result.HasValue!=(expected.Date<=world.CurrentDate))
                throw new InvalidDataException("A Filigrana tie has a wrong date, host, challenger or result.");
            return game;
        }
        ClubId Winner(Fixture last,Fixture? first=null,bool final=false)
        {
            var result=ItalianWinner(world.RandomSeed,last,first,
                final && scores[last.HomeClubId]==scores[last.AwayClubId]);
            decisions.Add(last.Id,result.Method);
            return result.Club;
        }

        var five=Game(1,order[4],order[7],4);
        var six=Game(2,order[5],order[6],4);
        rounds.Add(new("5–8 / 6–7",end,[five,six]));
        if(five.Result==null || six.Result==null) return State();
        var toThird=Winner(six);
        var toFourth=Winner(five);
        var a=Game(3,toThird,order[2],8);
        var b=Game(4,toFourth,order[3],8);
        var c=Game(5,order[2],toThird,12);
        var d=Game(6,order[3],toFourth,12);
        rounds.Add(new("Semifinali",five.Date,[a,b,c,d]));
        if(c.Result==null || d.Result==null) return State();
        var left=Winner(c,a);
        var right=Winner(d,b);
        var (better,other)=Array.IndexOf(order,left)<Array.IndexOf(order,right) ? (left,right) : (right,left);
        var first=Game(7,other,better,16);
        var last=Game(8,better,other,22);
        rounds.Add(new("Finale",c.Date,[first,last]));
        return last.Result==null ? State() : State(Winner(last,first,true));
    }

    private (LeagueSeason Owner,PromotionRound Draw)? DrawItalianPlayoff(WorldState world,DateOnly date)
    {
        if(date.Year<2027 || date.DayNumber-LastLower(date.Year-1).DayNumber is not (0 or 4 or 12)) return null;
        var season=world.Seasons.Last(s=>s.CompetitionId==Second);
        if(ItalianDraw(world,season)?.Rounds.LastOrDefault() is not { } draw || draw.DrawnOn!=date) return null;
        if(draw.Games.Any(g=>world.Fixtures.Any(f=>f.Id==g.Id)))
            throw new InvalidOperationException("The Italian playoff round was already drawn.");
        world.Fixtures.AddRange(draw.Games);
        return (season,draw);
    }
}
