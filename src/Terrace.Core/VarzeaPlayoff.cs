namespace Terrace.Core;

public sealed partial record LeagueCalendar
{
    public const string Varzea="terrace-varzea";
    public bool VarzeaPlayoff=>Code==15;
    private static readonly CompetitionId VarzeaA=new(new Guid("77000000-0000-0008-000f-000000000001"));
    private static readonly CompetitionId VarzeaB=new(new Guid("77000000-0000-0008-000f-000000000002"));
    public static bool BrazilianTable(CompetitionId id)=>id==VarzeaA || id==VarzeaB;
    public static bool IsVarzeaGame(Fixture game)=>game.Id.Value.ToString("N").StartsWith("8e0f0000",StringComparison.Ordinal);

    private static DateOnly VarzeaStart(int year,bool upper)
    {
        var day=new DateOnly(year,upper ? 1 : 3,upper ? 24 : 15);
        var anchor=upper ? DayOfWeek.Sunday : DayOfWeek.Saturday;
        return day.AddDays(((int)anchor-(int)day.DayOfWeek+7)%7);
    }

    // One introductory half-season in July. Later draws run entirely inside
    // a calendar year. Both play-off legs must precede the last Sunday in A.
    private static DateOnly[] VarzeaDates(int year,bool upper)
    {
        var start=VarzeaStart(year,upper);
        if(upper)
            return Enumerable.Range(0,46).Where(w=>w is not (7 or 13 or 19 or 20 or 21 or 29 or 36 or 41))
                .Select(w=>start.AddDays(7*w)).ToArray();
        return Enumerable.Range(0,35).Select(w=>start.AddDays(7*w))
            .Concat(new[]{6,15,25}.Select(w=>start.AddDays(7*w+4))).Order().ToArray();
    }

    public static ClubId HigherSeedTie(Fixture first,Fixture second)
    {
        if(first.Result is not { } a || second.Result is not { } b ||
            first.AwayClubId!=second.HomeClubId || first.HomeClubId!=second.AwayClubId)
            throw new InvalidOperationException("The tie needs both home and away results.");
        // Points, then aggregate, then the better regular-season position.
        int points=Math.Sign(a.AwayGoals-a.HomeGoals)+Math.Sign(b.HomeGoals-b.AwayGoals);
        int goals=a.AwayGoals+b.HomeGoals-a.HomeGoals-b.AwayGoals;
        return points>0 || points==0 && goals>=0 ? second.HomeClubId : first.HomeClubId;
    }

    private DateOnly VarzeaCut(int year) => year==Epoch ? FeederDates[^1] : VarzeaStart(year,false).AddDays(34*7);

    public DivisionChallenge? VarzeaDraw(WorldState world,LeagueSeason lower)
    {
        if(!VarzeaPlayoff || lower.CompetitionId!=Second || lower.CompletedOn is not { } end) return null;
        int year=end.Year;
        if(year<Epoch || end!=VarzeaCut(year) || lower.Id!=Id(year,false))
            throw new InvalidDataException("The promotion draw needs the final B table.");
        var clubs=Places(lower,world.Fixtures);
        Fixture Leg(int index,ClubId host,ClubId visitor,int offset)
        {
            var id=new FixtureId(new Guid($"8e0f0000-0000-000f-{year:x4}-{index:x12}"));
            var expected=new Fixture(id,host,visitor,end.AddDays(offset)){Provenance=DataProvenance.Simulated};
            var saved=world.Fixtures.FirstOrDefault(g=>g.Id==id);
            if(saved==null && expected.Date>world.CurrentDate) return expected;
            if(saved==null || saved with {Result=null}!=expected || saved.Result.HasValue!=(expected.Date<=world.CurrentDate))
                throw new InvalidDataException("Inconsistent Várzea match, host or result date.");
            return saved;
        }
        DivisionTie Tie(int id,ClubId seed,ClubId visitor)
        {
            var first=Leg(id,visitor,seed,7);
            var second=Leg(id+2,seed,visitor,14);
            return new(seed,visitor,first,second,second.Result==null ? null : HigherSeedTie(first,second),false);
        }
        return new(end,Tie(1,clubs[3],clubs[4]),Tie(2,clubs[2],clubs[5]),true);
    }

    private (LeagueSeason Owner,PromotionRound Draw)? DrawVarzeaPlayoff(WorldState world,DateOnly day)
    {
        if(day!=VarzeaCut(day.Year))return null;
        var lower=world.Seasons.Last(s=>s.CompetitionId==Second);
        var draw=VarzeaDraw(world,lower)?.Round ?? throw new InvalidOperationException("Missing lower table.");
        if(draw.Games.Any(game=>world.Fixtures.Any(f=>f.Id==game.Id)))
            throw new InvalidOperationException("A promotion draw already exists.");
        world.Fixtures.AddRange(draw.Games);
        return (lower,draw);
    }
}
