using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Facts available before kickoff. Interest is an estimate, never a turnstile count.</summary>
public sealed record SportingOutlook(int RecentMatches, int RecentPoints, int ExpectedPoints, int Meetings,
    int TightMeetings, int JointDisplays, bool SharedCity, int InterestChange)
{
    public int SharedBenches { get; init; }
    public int PublicCut { get; init; }
    public bool CardOnly { get; init; }
    public bool Identification { get; init; }
    public FixturePressure Stakes { get; init; }
    public int PriceResponse => Math.Clamp(PublicCut / 2,0,3);
    // Forecast bands are separate from the observed attendance ledger.
    // The stand already handles the gate and the fixture stakes independently.
    public int ExpectedInterest => Math.Clamp(InterestChange + PriceResponse - (Identification ? 3 : 0) +
        (Stakes switch
        {
            FixturePressure.Boycott => -4,
            FixturePressure.League => 0,
            FixturePressure.Return => 1,
            FixturePressure.Promotion or FixturePressure.Title or FixturePressure.Survival => 4,
            FixturePressure.TopSix or FixturePressure.Anniversary or FixturePressure.Joint => 3,
            _ => 2
        }), -12, 12);
    public bool HasDerbyHistory => SharedCity && Meetings >= 2 && (TightMeetings > 0 || JointDisplays > 0 || SharedBenches > 0);
    public bool KeepTravelBuffer => RecentMatches == 5 && InterestChange <= -4 && !SharedCity && JointDisplays == 0;
}

public sealed partial class CampaignSimulator
{
    public SportingOutlook? OutlookFor(OrganizationId id, FixtureId match) =>
        ReadOutlook(GetOrganization(id), GetFixture(match));

    private SportingOutlook? ReadOutlook(Organization group, Fixture game, FixturePressure? stakes=null)
    {
        var club = group.ClubId;
        if (game.Kind!=FootballFixtureKind.Club || game.HomeClubId!=club && game.AwayClubId!=club) return null;
        var gate=_world.StadiumIdentificationOn(game)!=null;
        var atHome=game.HomeClubId==club;
        var asOf=_world.CurrentDate<game.Date ? _world.CurrentDate : game.Date;
        int cut=atHome ? _world.HomeReduction(game.Id,asOf) : 0;
        bool card=atHome && cut==0 && _world.HomeReduction(game.Id,asOf,true)>0;
        if (!gate && cut==0 && !card && _world.RegisterFor(club)?.Schedule==null) return null;
        var pressure=stakes ?? PressureFor(group,game,ChoreographyFor(group.Id,game.Id));
        if (LeagueCalendar.IsTurnaFinal(game) && pressure!=FixturePressure.Boycott)
            pressure=FixturePressure.Promotion;
        var rival = game.HomeClubId == club ? game.AwayClubId : game.HomeClubId;
        bool Pair(Fixture f) => f.HomeClubId == rival || f.AwayClubId == rival;
        var games = _world.Fixtures.Where(f => f.Date < game.Date && f.Result.HasValue &&
                f.Kind == FootballFixtureKind.Club && (f.HomeClubId == club || f.AwayClubId == club))
            .OrderByDescending(f => f.Date).ThenBy(f => f.Id.Value).ToList();
        var meetings = games.Where(Pair).ToList();
        var city = _world.Clubs[club].HomeVenueId is { } home && _world.Clubs[rival].HomeVenueId is { } other &&
            _world.Venues[home].CityId == _world.Venues[other].CityId;
        var close = meetings.Take(5).Count(f => Math.Abs(f.Result!.Value.HomeGoals-f.Result.Value.AwayGoals) <= 1);
        // Use the two actual signatories and a delivered display. Do not expose a third party's opinion.
        var joint = _world.Choreographies.Count(work => work.Partner != null &&
            work.Outcome is { Result: not ChoreographyResult.NotDisplayed } result && result.ResolvedOn < game.Date
            && meetings.Any(f => f.Id == work.FixtureId)
            && (work.OrganizationId == group.Id && _world.Organizations[work.Partner.OrganizationId].ClubId == rival ||
                work.Partner.OrganizationId == group.Id && _world.Organizations[work.OrganizationId].ClubId == rival));

        int Points(Fixture fixture)
        {
            var (h,a) = fixture.Result!.Value;
            return h == a ? 1 : (fixture.HomeClubId == club) == (h > a) ? 3 : 0;
        }
        // Five games against the preceding ten. Four neutral games soften a new season or a thin file.
        var recent = games.Take(5).ToList();
        var earlier = games.Skip(5).Take(10).ToList();
        var earned = recent.Sum(Points);
        var expected = (int)Math.Round((earlier.Sum(Points) + 6d) * recent.Count / (earlier.Count + 4));
        int form = Math.Clamp(earned - expected,-7,7);
        // Count only completed meetings in this pairing. Do not infer a
        // standing alliance, or project a later report into an older preview.
        int benches = city && _world.CircuitOrigin?.Key==LeagueCalendar.Varzea
            ? _world.Career?.OralHistory?.Count(p=>p.Edition==OralEdition.BenchInvitation &&
                meetings.Any(m=>m.Id==p.Derby) && p.BenchReport(_world) is { Met:true }) ?? 0 : 0;
        int history = Math.Min(4, (city && meetings.Count >= 2 ? 1 : 0) + Math.Min(2,close) +
            Math.Min(joint,2) + Math.Min(benches,1));
        return new SportingOutlook(recent.Count,earned,expected,meetings.Count,close,joint,city,form + history)
            { SharedBenches=benches, PublicCut=cut, CardOnly=card, Identification=gate, Stakes=pressure };
    }

    // Only a marginal, discretionary away trip can be put on hold. Do not alter a
    // paid order, a travel mandate, or an organization's ordinary liquidity floor.
    private decimal AwayBuffer(Organization group, Fixture fixture, decimal available)
    {
        if (available <= 0 || _world.RegisterFor(group.ClubId)?.Schedule == null || SavingForTrip(group)
            || ReadOutlook(group,fixture,FixturePressure.League) is not { KeepTravelBuffer: true } outlook) return 0m;
        if (PressureFor(group,fixture,ChoreographyFor(group.Id,fixture.Id)) != FixturePressure.League) return 0m;
        return Math.Min(-outlook.InterestChange * 2m, _world.MonthlyDues(group,_world.CurrentDate) / 2m);
    }
}
