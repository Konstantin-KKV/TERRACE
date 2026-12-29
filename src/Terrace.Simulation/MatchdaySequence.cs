using Terrace.Core;

namespace Terrace.Simulation;

public enum StandMoment { Arrival, Entrance, Display, Play, Interval, Tension, OurGoals, TheirGoals, Whistle, Response }
public enum FixturePressure { League, SharedCity, Return, Title, Promotion, Survival, International, Anniversary, Joint, Boycott, TopSix,
    CupOpening, CupReturn, CupChase, CupDefence, CupLevel, Shield, Nations, NationsFinal }
[Flags]
public enum StandLayers { None = 0, Glow = 1, Smoke = 2, Paper = 4, Streamers = 8, Scarves = 16, Flags = 32, Lamps = 64, Haze = 128 }
public readonly record struct StandBeat(StandMoment Moment, StandLayers Layers, int Mood, float Strength, float Seconds);

// These numbers describe distinct observed actions in this end. They do
// not estimate the stadium gate, turnout in other groups or unrecorded seats.
public readonly record struct StandGate(int? Group,int Independent,int Unused,int Returned,int Protest,int Signatures)
{
    public float ProtestFraction => Signatures==0 ? 0f : Math.Clamp((float)Protest/Signatures,0f,1f);
    public bool HasTicket => Independent+Unused+Returned>0;
    public HomeSection? IndividualSection { get; init; }
    public HomeSection? GroupSection { get; init; }
    public int KnownEntries => (Group ?? 0) + Independent;
    // A group exchange covers ONE attendee already included in the group. The
    // unallocated remainder has no recorded block. Never infer one from a sprite.
    public int InSection(HomeSection end) =>
        (GroupSection==end && Group>0 ? 1 : 0) + (IndividualSection==end ? Independent : 0);
    public int Unallocated => KnownEntries - InSection(HomeSection.Gallery)
        - InSection(HomeSection.Public) - InSection(HomeSection.Level);
}

/// <summary>Supporter-oriented highlights, never a clock or a claim about when a goal was scored.</summary>
public sealed record MatchdaySequence(FixturePressure Pressure, bool Away, int OurGoals, int TheirGoals,
    StandTradition Tradition, float PublicStudy, IReadOnlyList<StandBeat> Beats)
{
    public const float PlaySeconds = 3.2f;
    public bool? WonShootout { get; init; }
    public StandGate? Gate { get; init; }
    public StandRegister? Register { get; init; }
    public StandConditions Conditions { get; init; }
    public EventId? ResultRecord { get; init; }
    public static StandLayers LayersFor(StandProgramme programme) => programme switch
    {
        StandProgramme.Colours => StandLayers.Scarves | StandLayers.Flags,
        StandProgramme.Paper => StandLayers.Scarves | StandLayers.Flags | StandLayers.Paper | StandLayers.Streamers,
        StandProgramme.Lights => StandLayers.Scarves | StandLayers.Lamps,
        StandProgramme.Panorama => StandLayers.Scarves | StandLayers.Flags | StandLayers.Paper | StandLayers.Streamers
            | StandLayers.Glow | StandLayers.Smoke | StandLayers.Haze | StandLayers.Lamps,
        _ => throw new ArgumentOutOfRangeException(nameof(programme))
    };
}

public sealed partial class CampaignSimulator
{
    // A race for sixth is a separate reason to travel. Never look at a
    // post-split allocation when reconstructing the atmosphere for an old game.
    public (int Rank,int Gap,int Rounds)? TopSixRace(OrganizationId id,FixtureId match)
    {
        var org=GetOrganization(id);
        var game=GetFixture(match);
        if(game.HomeClubId!=org.ClubId && game.AwayClubId!=org.ClubId) return null;
        var season=_world.Seasons.FirstOrDefault(s=>s.FixtureIds.Contains(game.Id));
        return season==null ? null : TopSixRace(org.ClubId,season,game,
            _world.RegisterFor(org.ClubId)?.Schedule,_world.Fixtures);
    }

    private static (int Rank,int Gap,int Rounds)? TopSixRace(ClubId club,LeagueSeason season,
        Fixture game,LeagueCalendar? rules,IEnumerable<Fixture> matches)
    {
        if(rules is not {TopCount:12 or 10 or 14,Split:6} || rules.FeederPools(season) || !rules.UsesPools(season)) return null;
        int n=rules.RegularGames();
        if(!season.FixtureIds.Skip(n-rules.TopCount).Take(rules.TopCount).Contains(game.Id)) return null;
        var regular=season with {FixtureIds=season.FixtureIds.Take(n).ToArray()};
        var ids=regular.FixtureIds.ToHashSet();
        var earlier=matches.Where(f=>f.Date<game.Date && ids.Contains(f.Id)).ToList();
        if(earlier.Any(f=>f.Result==null)) return null;
        var rows=LeagueTable.Project(regular,earlier);
        int index=rows.ToList().FindIndex(r=>r.ClubId==club);
        if(index<0) return null;
        int rounds=rules.RegularRounds()-rows[index].Played;
        int diff=rows[index].Points-rows[index<6?6:5].Points;
        if(rounds is <1 or >2 || Math.Abs(diff)>LeagueTable.PointsForWin*rounds) return null;
        return (index+1,diff,rounds);
    }

    private FixturePressure PressureFor(Organization group, Fixture game, Choreography? display)
    {
        if (_world.StadiumIdentificationOn(game)?.Boycotts.Any(b => b.Approved && b.OrganizationId == group.Id && b.FixtureId == game.Id) == true)
            return FixturePressure.Boycott;
        if (game.Kind==FootballFixtureKind.InternationalClubFriendly &&
            _world.InternationalPrograms.Exists(p=>p.FixtureId==game.Id && p.Shield!=null))
            return FixturePressure.Shield;
        if (_world.Nations?.Includes(game.Id)==true)
            return game.Id==NationsCup.Third ? FixturePressure.NationsFinal : FixturePressure.Nations;
        if (game.Kind != FootballFixtureKind.Club) return FixturePressure.International;
        if (HarbourRound(group.Id,game.Id) is {} tie) return tie.Stakes(game.Id);
        // Never reconstruct a table from the standings at the time the archive is read.
        var season = _world.Seasons.FirstOrDefault(s => s.FixtureIds.Contains(game.Id));
        if (season != null)
        {
            var ids = season.FixtureIds.ToHashSet();
            var matches = _world.Fixtures.Where(f => ids.Contains(f.Id)).ToList();
            var left = matches.Count(f => f.Date >= game.Date && (f.HomeClubId == group.ClubId || f.AwayClubId == group.ClubId));
            var rules = _world.RegisterFor(group.ClubId)?.Schedule;
            if(TopSixRace(group.ClubId,season,game,rules,matches)!=null) return FixturePressure.TopSix;
            // Before the cut, the final regular round still leaves pool games ahead.
            // A review after the draw must give the same answer as the original forecast.
            if (rules?.UsesPools(season)==true && !rules.AlreadyDrawn(season)) left += rules.PoolSize(season)-1;
            var table = LeagueTable.Project(season, matches.Where(f => f.Date < game.Date));
            var us = table.FirstOrDefault(t => t.ClubId == group.ClubId);
            if (left is 1 or 2 && us is { Played: >= 2 })
            {
                if (rules != null && rules.Includes(season.CompetitionId))
                {
                    // Compare with the other side of the actual boundary, including the
                    // one-off Serbian contraction. A prior pool draw limits title eligibility.
                    var lowerTier = season.CompetitionId == rules.Second;
                    var pools = LeagueCalendar.TitlePool(season,matches.Where(f => f.Date < game.Date));
                    bool Contested(int slots)
                    {
                        if (slots < 1 || slots >= table.Count) return false;
                        var other = table[us.Position <= slots ? slots : slots-1];
                        return Math.Abs(us.Points-other.Points) <= LeagueTable.PointsForWin * left;
                    }
                    int down = season.Participants.Count == rules.TopCount ? rules.Down : rules.Up;
                    if (lowerTier && (pools==null || pools.Contains(group.ClubId)) && Contested(rules.Up)) return FixturePressure.Promotion;
                    if (!lowerTier && (pools == null || pools.Contains(group.ClubId)) && Contested(1))
                        return FixturePressure.Title;
                    if (!lowerTier && (pools == null || !pools.Contains(group.ClubId)) && Contested(table.Count-down))
                        return FixturePressure.Survival;
                }
                else
                {
                    var lower = season.CompetitionId == PilotPyramid.SecondCompetitionId || season.CompetitionId == SerrandiaPyramid.Lower;
                    var upper = (season.CompetitionId == PilotLeagueCalendar.CompetitionId && PilotPyramid.IsEnrolled(_world))
                        || (season.CompetitionId == SerrandiaPyramid.Upper && SerrandiaPyramid.IsEnrolled(_world));
                    var nearest = table.Where(t => t.ClubId != group.ClubId).ToList();
                    if (upper && Math.Abs(us.Points - nearest[^1].Points) <= 3 * left && us.Position >= table.Count - 1)
                        return FixturePressure.Survival;
                    if (Math.Abs(nearest[0].Points - us.Points) <= 3 * left)
                        return lower ? FixturePressure.Promotion : FixturePressure.Title;
                }
            }
        }
        var previous = _world.Fixtures.Where(f => f.Result != null && f.Date < game.Date &&
            (f.HomeClubId == game.HomeClubId && f.AwayClubId == game.AwayClubId ||
             f.HomeClubId == game.AwayClubId && f.AwayClubId == game.HomeClubId)).OrderByDescending(f => f.Date).ToArray();
        if (previous.Any(f => f.Date.Day == game.Date.Day && f.Date.Month == game.Date.Month &&
                game.Date.Year > f.Date.Year && (game.Date.Year - f.Date.Year) % 5 == 0)) return FixturePressure.Anniversary;
        if (display?.Partner != null && display.Cancellation == null) return FixturePressure.Joint;
        var city = _world.Clubs[game.HomeClubId].City;
        if (!string.IsNullOrWhiteSpace(city) && city == _world.Clubs[game.AwayClubId].City) return FixturePressure.SharedCity;
        if (previous.FirstOrDefault()?.Result is { } recent && Math.Abs(recent.HomeGoals - recent.AwayGoals) <= 1)
            return FixturePressure.Return;
        return FixturePressure.League;
    }

    private StandGate? ObservedGate(OrganizationId id,Fixture game,MatchdayVenue side,MatchdayOutcome? group)
    {
        if(game.Result==null) return null;
        var motion=_world.StadiumIdentificationOn(game)?.Boycotts.Find(b=>
            b.Approved && b.OrganizationId==id && b.FixtureId==game.Id && b.Result!=null);
        var ticket=_world.Career?.Trips.Find(t=>t.FixtureId==game.Id && t.Venue==side);
        int alone=0,unused=0,returned=0;
        if(ticket?.Result is { } result)
        {
            if(result==PersonalTripResult.Attended)
            {
                if(_world.PassportStamps.Any(s=>s.FixtureId==game.Id && s.PersonalTripId==ticket.Id &&
                    s.OrganizationId==null && s.Venue==side)) alone=1;
            }
            else if(result==PersonalTripResult.Cancelled) returned=1;
            else if(result!=PersonalTripResult.AttendedWithGroup) unused=1;
        }
        return new(group?.Attendance,alone,unused,returned,
            motion?.Result?.Participation.Count ?? 0,motion?.Pledged.Count ?? 0)
        {
            IndividualSection=side==MatchdayVenue.Home && ticket is { OtherSide:null, Place:{ } swap } &&
                SectionSwap.Active(ticket) && alone+unused>0 ? swap.Section : null,
            GroupSection=side==MatchdayVenue.Home && MatchdayPlanFor(id,game.Id)?.Place is { Released:null } place
                ? place.Section : null
        };
    }

    public MatchdaySequence StandSequence(OrganizationId id, FixtureId match, StandProgramme? rehearsal = null)
    {
        if (rehearsal is { } preview && EditionPermission(id, match, preview) != StandPermission.Approved)
            throw new InvalidOperationException("This programme is unavailable for rehearsal.");
        var group = GetOrganization(id);
        var fixture = GetFixture(match);
        var venue = MatchdayVenueFor(id, match) ?? throw new InvalidOperationException("The selected stand has no part in this match.");
        var away = venue == MatchdayVenue.Away;
        var display = ChoreographyFor(id, match);
        var pressure = PressureFor(group, fixture, display);
        // A neutral promotion final has no regular-season table row. Preserve
        // the booking policy but let both ends recognise what is at stake.
        if (LeagueCalendar.IsTurnaFinal(fixture) && pressure != FixturePressure.Boycott)
            pressure = FixturePressure.Promotion;
        var style = StandTradition.For(_world, fixture);
        var turnout = MatchdayPlanFor(id, match)?.Outcome;
        var chant = ChantsOf(id).FirstOrDefault(c => c.FixtureId == match)?.Outcome;
        var conditions = StandConditions.For(_world, fixture);
        var scored = fixture.Result;
        var source = scored is null ? null : ResultSource(fixture);
        var score = _world.ScoreForSupporters(group.ClubId, fixture);
        var our = score?.For ?? 0;
        var their = score?.Against ?? 0;
        var effort = display?.Outcome?.Participants ?? 0;
        var attendance = turnout?.Attendance ?? effort;
        var gate=ObservedGate(id,fixture,venue,turnout);
        var support = pressure switch
        {
            // The forecast assumes the pledge holds. A replay uses the
            // fraction who actually took part, including a complete lapse.
            FixturePressure.Boycott => -.18f * (gate?.ProtestFraction ?? 1f),
            FixturePressure.League => 0, FixturePressure.Return => .05f,
            FixturePressure.TopSix or FixturePressure.Nations => .17f,
            FixturePressure.NationsFinal => .21f,
            FixturePressure.CupOpening => .10f, FixturePressure.CupReturn => .15f,
            FixturePressure.CupChase => .21f, FixturePressure.CupDefence => .16f,
            FixturePressure.CupLevel => .19f,
            FixturePressure.Promotion or FixturePressure.Title or FixturePressure.Survival or FixturePressure.Shield => .21f,
            FixturePressure.Anniversary or FixturePressure.Joint => .15f, _ => .10f
        };
        var outlook=ReadOutlook(group,fixture,pressure);
        support += ((outlook?.InterestChange ?? 0) + (outlook?.Division?.Support ?? 0)) * .01f;
        // Cheaper public tickets affect the estimated walk-up audience. A card
        // concession changes individual charges only. Neither creates entries.
        float walkUp = (outlook?.PriceResponse ?? 0) * .01f;
        var strength = Math.Clamp(.20f + (away ? style.Away : style.Home) * .22f + support
            + (chant?.CrowdIntensity ?? 0) * .003f * style.Singing
            + (effort > 0 ? .12f : 0) + (display?.Outcome?.Quality ?? 0) * .001f
            + (attendance > 0 ? .1f : -.06f) - (turnout?.LeftBehind.Count > 0 ? .05f : 0), .1f, 1f);
        // An independent entry occupies its own ordinary place, never a share of the anonymous background.
        var fraction = Math.Clamp(style.PublicDensity * (away ? .56f : 1f) + support + conditions.WalkUp + walkUp
            - (_world.StadiumIdentificationOn(fixture) == null ? 0f : .12f), .04f, .98f);
        var layers = StandLayers.None;
        if (display is { Cancellation: null } && (scored == null || effort > 0))
        {
            if (display.LayoutId == ChoreographyCatalog.CoordinatedFlags) layers |= StandLayers.Flags;
            if (rehearsal.HasValue) layers |= MatchdaySequence.LayersFor(rehearsal.Value);
            else if (display.Edition is { } edition)
                layers |= edition.Result switch
                {
                    EditionResult.AsOrdered => MatchdaySequence.LayersFor(edition.Programme),
                    EditionResult.ClothOnly => StandLayers.Scarves,
                    null when scored == null => MatchdaySequence.LayersFor(edition.Programme),
                    _ => StandLayers.None
                };
        }
        var cloth = layers & (StandLayers.Scarves | StandLayers.Flags);
        var beats = new List<StandBeat>();
        void Beat(StandMoment moment, int mood, float gain, float seconds, StandLayers signals = StandLayers.None) =>
            beats.Add(new(moment, signals, mood, Math.Clamp(strength * gain * conditions.Response(moment), .05f, 1f), seconds));
        Beat(StandMoment.Arrival, 1, .52f, 2.8f);
        Beat(StandMoment.Entrance, 3, 1 + .22f * style.Rhythm, 2.5f, cloth);
        if (display is { Cancellation: null } && (scored == null || effort > 0))
            Beat(StandMoment.Display, layers.HasFlag(StandLayers.Scarves) ? 4 : layers.HasFlag(StandLayers.Flags) ? 5 : 3, 1.36f, 6, layers);
        if (scored != null)
        {
            Beat(StandMoment.Play, chant?.Voices.Count > 0 ? 2 : 0, 1, MatchdaySequence.PlaySeconds, cloth & StandLayers.Flags);
            Beat(StandMoment.Interval, 7, .33f, 2.3f);
            Beat(StandMoment.Tension, 1, Math.Abs(our - their) < 2 ? 1.22f : .82f, 3);
            // The archive stores totals only. Group the two ends' reactions by side.
            if (our > 0) Beat(StandMoment.OurGoals, 8, 1.8f, 3.7f, cloth);
            if (their > 0) Beat(StandMoment.TheirGoals, 6, .54f, 3);
            Beat(StandMoment.Whistle, 9, 1.2f, 2.5f);
            int margin = score!.Value.Margin;
            Beat(StandMoment.Response, margin > 0 ? 8 : margin == 0 ? 3 : 6,
                margin > 0 ? 1.4f : margin == 0 ? .86f : .52f, 4, margin >= 0 ? cloth : StandLayers.None);
        }
        return new(pressure, away, our, their, style, fraction, beats)
        {
            Register = gate.HasValue
                ? StandRegister.Read(_world, fixture, id, away, turnout, display, gate.Value) : null,
            Gate = gate, Conditions = conditions, WonShootout = score?.WonShootout,
            ResultRecord = source != null && IsHistoryVisibleTo(source, id) ? source.Id : null
        };
    }
}
