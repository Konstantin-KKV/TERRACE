using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public sealed record PromotionRound(string Stage,DateOnly DrawnOn,Fixture[] Games);
public sealed record TurnaBracket(ClubId[] LeagueOrder,PromotionRound[] Rounds,ClubId? Winner,FixtureId[] Shootouts);

public sealed partial record LeagueCalendar
{
    public const string Turna="terrace-turna";
    // A group can send one person when the short playoff window opens.
    // A single costs more per head than sharing the four-seat block.
    public const string PlayoffSeat = "playoff-seat";
    public const string PlayoffFare = "One bus seat for the stand";
    public static decimal BusBlock(int kilometres) => 32m + kilometres * .38m;
    public static decimal SingleSeat(int kilometres) => BusBlock(kilometres) * .30m;
    public const string PlayoffRecord="PromotionPlayoffDraw";
    public bool TurnaPlayoff=>Code==11;

    private static FixtureId PlayoffId(int year,int index) =>
        new(new Guid($"8e0b0000-0000-000b-{year:x4}-{index:x12}"));
    public static bool IsTurnaFinal(Fixture f) => f.Date.Year>2026 && f.Id==PlayoffId(f.Date.Year-1,5);
    public static bool IsPlayoffGame(Fixture f) => f.Id.Value.ToString("N").StartsWith("8e0b0000",StringComparison.Ordinal);

    // Shootouts draw no campaign identifiers. The match score remains the score before kicks.
    // With two matches the aggregate also resolves all unequal point
    // totals. Only Zellij then compares away goals, before penalties.
    public static ClubId Decider(int seed,Fixture last,Fixture? first,out bool kicks)
    {
        if(last.Result is not { } end || first!=null && (first.Result==null ||
            first.AwayClubId!=last.HomeClubId || first.HomeClubId!=last.AwayClubId))
            throw new InvalidOperationException("The tie needs both results in the right order.");
        var margin=end.HomeGoals-end.AwayGoals;
        if(first?.Result is { } start)
        {
            margin+=start.AwayGoals-start.HomeGoals;
            if(margin==0 && IsZellijGame(last)) margin=start.AwayGoals-end.AwayGoals;
        }
        kicks=margin==0;
        if(kicks)
        {
            var series=IsZellijGame(last) ? "zellij" : IsItalianTie(last) ? "filigrana" : IsChallengeGame(last) ? "vatra" : "turna";
            var key=FormattableString.Invariant($"{series}/1/{seed}/{last.Id.Value:N}/{last.HomeClubId.Value:N}/{last.AwayClubId.Value:N}");
            margin=(SHA256.HashData(Encoding.UTF8.GetBytes(key))[0]&1)==1 ? 1 : -1;
        }
        return margin>0 ? last.HomeClubId : last.AwayClubId;
    }

    private DateOnly LastLower(int year)=>FirstRound(year,false).AddDays(FeederDates[^1].DayNumber-FeederDates[0].DayNumber);

    // The initial two games, the two legs and the neutral final remain outside
    // both tables. Rebuild only as far as the dated results permit.
    public TurnaBracket? Playoff(WorldState world,LeagueSeason season)
    {
        if(!TurnaPlayoff || season.CompetitionId!=Second || season.CompletedOn is not { } end ||
            end.Year<2027 || end!=LastLower(end.Year-1)) return null;
        int year=end.Year-1;
        var ids=season.FixtureIds.ToHashSet();
        var order=Places(season,world.Fixtures.Where(f=>ids.Contains(f.Id)));
        var rounds=new List<PromotionRound>();
        var penalties=new List<FixtureId>();
        TurnaBracket State(ClubId? winner=null)=>new(order,rounds.ToArray(),winner,penalties.ToArray());
        Fixture Game(int index,ClubId host,ClubId away,int offset,VenueId? neutral=null)
        {
            var wanted=new Fixture(PlayoffId(year,index),host,away,end.AddDays(offset))
                {Provenance=DataProvenance.Simulated,VenueId=neutral};
            var actual=world.Fixtures.FirstOrDefault(f=>f.Id==wanted.Id);
            if(actual==null && wanted.Date>world.CurrentDate) return wanted;
            if(actual==null || actual with { Result=null }!=wanted || actual.Result.HasValue!=(wanted.Date<=world.CurrentDate))
                throw new InvalidDataException("A playoff game lost its draw, ground, date or result.");
            return actual;
        }
        ClubId Through(Fixture game,Fixture? opener=null)
        {
            var winner=Decider(world.RandomSeed,game,opener,out var kicks);
            if(kicks) penalties.Add(game.Id);
            return winner;
        }
        var a=Game(1,order[3],order[6],4);
        var b=Game(2,order[4],order[5],4);
        rounds.Add(new("4–7 / 5–6",end,[a,b]));
        if(a.Result==null || b.Result==null) return State();
        var left=Through(a);
        var right=Through(b);
        var (better,lower)=left==order[3] ? (left,right) : (right,left);
        var first=Game(3,lower,better,7);
        var second=Game(4,better,lower,11);
        rounds.Add(new("I + II",a.Date,[first,second]));
        if(second.Result==null) return State();
        var other=Through(second,first);
        var stadium=world.Clubs[order[0]].HomeVenueId ?? throw new InvalidDataException("The neutral venue is missing.");
        var final=Game(5,order[2],other,15,stadium);
        rounds.Add(new("Final",second.Date,[final]));
        return final.Result==null ? State() : State(Through(final));
    }

    public (LeagueSeason Owner,PromotionRound Draw)? DrawPlayoff(WorldState world,DateOnly on)
    {
        if(ItalianPlayoff) return DrawItalianPlayoff(world,on);
        if(VarzeaPlayoff) return DrawVarzeaPlayoff(world,on);
        if(CrossDivision) return DrawChallenge(world,on);
        if(!TurnaPlayoff || on.Year<2027 || on.Month!=5 && on.Month!=6 ||
            on.DayNumber-LastLower(on.Year-1).DayNumber is not (0 or 4 or 11)) return null;
        var season=world.Seasons.Last(s=>s.CompetitionId==Second);
        if(Playoff(world,season)?.Rounds.LastOrDefault() is not { } draw || draw.DrawnOn!=on) return null;
        if(draw.Games.Any(g=>world.Fixtures.Any(f=>f.Id==g.Id)))
            throw new InvalidOperationException("This playoff round is already on the calendar.");
        world.Fixtures.AddRange(draw.Games);
        return (season,draw);
    }
}
