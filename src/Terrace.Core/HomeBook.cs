using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>One non-transferable place per listed regular home fixture. Dates and
/// original grounds stay printed on the book even if the club changes ground.</summary>
public sealed record HomePlace(FixtureId Game, DateOnly Day, VenueId Ground);
public sealed record SeasonPurchase(DateOnly On, Guid Payment, decimal Cost, HomePlace[] Places);
public sealed record HomeBook(CharacterId Holder, ClubId Club, SeasonId Season, SeasonPurchase Membership,
    SeasonPurchase? Pass=null)
{
    public const string Joined="ClubCardIssued", Upgraded="SeasonBookIssued";
    public const string CardPayment="Club supporter card", PassPayment="Home season book";
    public const int MinimumGames=4;
    public const decimal Single=22m, MemberPrice=20m, CardCost=6m, SeasonRate=13m;

    public HistoricalEvent Evidence(bool upgrade)
    {
        var item=upgrade ? Pass! : Membership;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {Holder,Club,Season,Membership.Payment,upgrade,item});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,item.On,upgrade ? Upgraded : Joined,
            upgrade ? PassPayment : CardPayment,[Holder.Value,Club.Value,Season.Value,item.Payment])
            {RestrictedTo=[]};
    }

    // The short founding pyramid only publishes three home fixtures per club.
    private static readonly CompetitionId First=new(new Guid("50000000-0000-0000-0000-000000000001"));
    private static readonly CompetitionId Second=new(new Guid("50000000-0000-0000-0000-000000000002"));
    public static bool Includes(WorldState w,LeagueCalendar? rules,LeagueSeason season) =>
        rules!=null ? rules.Includes(season.CompetitionId) :
        w.CircuitOrigin==null && GroundTransfer.Pilot(w) && (season.CompetitionId==First || season.CompetitionId==Second);
    public static int Required(LeagueCalendar? rules) => rules==null ? 3 : MinimumGames;

    public static HomePlace[] Calendar(WorldState world,LeagueCalendar? rules,LeagueSeason season,
        ClubId club,DateOnly from,Func<FixtureId,Fixture>? fixture=null,int? saleOrder=null)
    {
        if(!Includes(world,rules,season) || !season.Participants.Contains(club)) return [];
        // Never sell speculative matches from a second-stage draw.
        int count=rules?.UsesPools(season)==true ? rules.RegularGames(season) : season.FixtureIds.Count;
        var keys=season.FixtureIds.Take(count).ToHashSet();
        var matches=fixture==null ? world.Fixtures.Where(f=>keys.Contains(f.Id)) : keys.Select(fixture);
        var move=world.OldEnd;
        var before=move!=null && (from<move.Filed || from==move.Filed && saleOrder is { } pos &&
            pos<world.History.FindIndex(h=>h.Id==move.Notice));
        VenueId Ground(Fixture f)=>before && GroundTransfer.Home(f) ? GroundTransfer.Bank : world.GroundIdOf(f)!.Value;
        return matches
            .Where(m=>m.Date>from && m.Kind==FootballFixtureKind.Club && m.HomeClubId==club &&
                world.GroundIdOf(m).HasValue)
            .OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value)
            .Select(f=>new HomePlace(f.Id,f.Date,Ground(f))).ToArray();
    }

    public static decimal Price(WorldState w,ClubId club,DateOnly day,bool upgrade,int matches) =>
        w.EconomyAt(club,day).Quote(upgrade ? SeasonRate : CardCost,false)*(upgrade ? matches : 1);

    // Registration and actual entry are separate. A paid game still needs
    // a personal reservation, available hours and permission on the day.
    public static bool Covers(SeasonPurchase purchase,WorldState world,Fixture f) =>
        purchase.Places.Any(p=>p.Game==f.Id && p.Day==f.Date && (p.Ground==world.GroundIdOf(f) ||
            p.Ground==GroundTransfer.Bank && GroundTransfer.Home(f) && world.GroundIdOf(f)==GroundTransfer.Wharf.Id));
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<HomeBook>? HomeBooks {get;set;}

    public HomeBook? CurrentCard(WorldState world,Fixture fixture) =>
        HomeBooks?.FindLast(b=>b.Club==fixture.HomeClubId && b.Club==world.PrimaryClub(CharacterId) &&
            HomeBook.Covers(b.Membership,world,fixture));
}