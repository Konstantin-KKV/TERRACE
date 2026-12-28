using Terrace.Core;

namespace Terrace.Simulation;

// Only the Harbour Cup has this two-game table. There is no away-goal
// tiebreaker. Two wins of equal size or two draws give a shared title.
public sealed record HarbourTie(SeasonId Season,FixtureId First,FixtureId Second,
    EventId? Report,int? Difference,EventId? Decision,bool? Winner,bool Shared)
{
    public FixturePressure Stakes(FixtureId game) => game==First ? FixturePressure.CupOpening
        : Difference switch
        {
            null => FixturePressure.CupReturn,
            <0 => FixturePressure.CupChase,
            >0 => FixturePressure.CupDefence,
            _ => FixturePressure.CupLevel
        };
}

public sealed record DivisionResponse(EventId Decision,bool Promoted,int Game,EventId? Project)
{
    public int Support => (Promoted ? 1 : -1)*(5-Game) +
        (Project==null ? 0 : Promoted ? 1 : 2);
}

/// <summary>Facts available before kickoff. Interest is an estimate, never a turnstile count.</summary>
public sealed record SportingOutlook(int RecentMatches, int RecentPoints, int ExpectedPoints, int Meetings,
    int TightMeetings, int JointDisplays, bool SharedCity, int InterestChange)
{
    public DivisionResponse? Division { get; init; }
    public int SharedBenches { get; init; }
    public int PublicCut { get; init; }
    public bool CardOnly { get; init; }
    public bool Identification { get; init; }
    public FixturePressure Stakes { get; init; }
    public int PriceResponse => Math.Clamp(PublicCut / 2,0,3);
    // Forecast bands are separate from the observed attendance ledger.
    // The stand already handles the gate and the fixture stakes independently.
    public int ExpectedInterest => Math.Clamp(InterestChange + (Division?.Support ?? 0) + PriceResponse - (Identification ? 3 : 0) +
        (Stakes switch
        {
            FixturePressure.Boycott => -4,
            FixturePressure.League => 0,
            FixturePressure.Return => 1,
            FixturePressure.CupChase or FixturePressure.CupLevel => 4,
            FixturePressure.CupDefence or FixturePressure.CupReturn => 3,
            FixturePressure.Promotion or FixturePressure.Title or FixturePressure.Survival => 4,
            FixturePressure.TopSix or FixturePressure.Anniversary or FixturePressure.Joint => 3,
            _ => 2
        }), -12, 12);
    public bool HasDerbyHistory => SharedCity && Meetings >= 2 && (TightMeetings > 0 || JointDisplays > 0 || SharedBenches > 0);
    public bool KeepTravelBuffer => RecentMatches == 5 && InterestChange <= -4 && !SharedCity && JointDisplays == 0;
}

public sealed partial class CampaignSimulator
{
    public HarbourTie? HarbourRound(OrganizationId id,FixtureId game)
    {
        if(game!=InterruptedSeason.First && game!=InterruptedSeason.Second &&
            game!=HarbourReturn.Home && game!=HarbourReturn.Away) return null;
        var club=GetOrganization(id).ClubId;
        var season=_world.Seasons.FirstOrDefault(s=>s.CompetitionId==InterruptedSeason.Cup &&
            s.Participants.Contains(club) && s.FixtureIds.Contains(game));
        if(season is not {FixtureIds.Count:2,Participants.Count:2}) return null;
        var first=GetFixture(season.FixtureIds[0]);
        var second=GetFixture(season.FixtureIds[1]);
        if(first.Date>=second.Date || first.HomeClubId!=second.AwayClubId || first.AwayClubId!=second.HomeClubId)
            return null;
        // No later score, including in an archived opening-leg preview.
        var tie=new HarbourTie(season.Id,first.Id,second.Id,null,null,null,null,false);
        if(game==first.Id || first.Result is not {} score || ResultSource(first) is not {} report)
            return tie;
        var margin=(score.HomeGoals-score.AwayGoals)*(first.HomeClubId==club?1:-1);
        tie=tie with { Report=report.Id,Difference=margin };
        if(!season.IsComplete || second.Result==null) return tie;
        var leaders=LeagueTable.Leaders(LeagueTable.Project(season,[first,second]));
        return tie with {Decision=season.CompletionHistoryId,Winner=leaders.Contains(club),Shared=leaders.Count>1};
    }

    public SportingOutlook? OutlookFor(OrganizationId id, FixtureId match) =>
        ReadOutlook(GetOrganization(id), GetFixture(match));

    private SportingOutlook? ReadOutlook(Organization group, Fixture game, FixturePressure? stakes=null, bool includeDivision=true)
    {
        var club = group.ClubId;
        if (game.Kind!=FootballFixtureKind.Club || game.HomeClubId!=club && game.AwayClubId!=club) return null;
        var gate=_world.StadiumIdentificationOn(game)!=null;
        var atHome=game.HomeClubId==club;
        var asOf=_world.CurrentDate<game.Date ? _world.CurrentDate : game.Date;
        int cut=atHome ? _world.HomeReduction(game.Id,asOf) : 0;
        bool card=atHome && cut==0 && _world.HomeReduction(game.Id,asOf,true)>0;
        var division=includeDivision ? FirstWeeks(group,game) : null;
        bool trackForm=gate || cut>0 || card || _world.RegisterFor(club)?.Schedule!=null;
        if (!trackForm && division==null && HarbourRound(group.Id,game.Id)==null) return null;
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
        return new SportingOutlook(recent.Count,earned,expected,meetings.Count,close,joint,city,trackForm ? form + history : 0)
            { Division=division, SharedBenches=benches, PublicCut=cut, CardOnly=card, Identification=gate, Stakes=pressure };
    }

    // The effect lasts for this club's first three league dates only. Count
    // scheduled fixtures even when previewing a whole year before it starts.
    private DivisionResponse? FirstWeeks(Organization group,Fixture game)
    {
        var club=group.ClubId;
        if (_world.Seasons.Count<4) return null;
        var season=_world.Seasons.LastOrDefault(s=>s.Participants.Contains(club) && s.FixtureIds.Contains(game.Id));
        if (season==null) return null;
        var previous=_world.Seasons.Where(s=>s.CompetitionId==season.CompetitionId && s.CompletedOn<game.Date)
            .MaxBy(s=>s.CompletedOn);
        if (previous==null || previous.Participants.Contains(club)) return null;
        var movement=_world.History.LastOrDefault(h=>h.Date>=previous.CompletedOn && h.Date<game.Date &&
            (h.Type==LeagueCalendar.MoveRecord && h.RelatedEntityIds.Take(2).Contains(previous.Id.Value) ||
             h.Type is DivisionAppeal.PilotDecision or SerrandiaPyramid.DecisionHistoryType &&
                h.RelatedEntityIds.Skip(2).Take(2).Contains(season.Id.Value)));
        if(movement==null || DivisionAppeal.Direction(_world,movement,club) is not { } up) return null;
        var ids=season.FixtureIds.ToHashSet();
        int ordinal=1;
        foreach(var f in _world.Fixtures)
            if (f.Date<game.Date && (f.HomeClubId==club || f.AwayClubId==club) && ids.Contains(f.Id) &&
                ++ordinal>3) return null;
        // Prepaid supplies alone do not count. The photographer or dispatcher must
        // actually work at the qualifying event before the day of the match.
        var delivered=_world.CommunityEvents.Find(e=>e.OrganizationId==group.Id && e.EventDate<game.Date &&
            e.Outcome is {Result:CommunityEventResult.Completed, Impact:>0} result &&
            e.Team?.Jobs.Any(j=>j.Appeal?.Decision==movement.Id && result.Participants.Contains(j.Worker))==true);
        return new(movement.Id,up,ordinal,delivered?.Outcome?.HistoryId);
    }

    // Only a marginal, discretionary away trip can be put on hold. Do not alter a
    // paid order, a travel mandate, or an organization's ordinary liquidity floor.
    private decimal AwayBuffer(Organization group, Fixture fixture, decimal available)
    {
        if (available <= 0 || _world.RegisterFor(group.ClubId)?.Schedule == null || SavingForTrip(group)
            || ReadOutlook(group,fixture,FixturePressure.League,includeDivision:false) is not { KeepTravelBuffer: true } outlook) return 0m;
        if (PressureFor(group,fixture,ChoreographyFor(group.Id,fixture.Id)) != FixturePressure.League) return 0m;
        return Math.Min(-outlook.InterestChange * 2m, _world.MonthlyDues(group,_world.CurrentDate) / 2m);
    }
}
