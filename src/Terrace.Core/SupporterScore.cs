namespace Terrace.Core;

/// <summary>Goals are the recorded football score. A neutral decider affects
/// the response after full time without adding a goal to either end.</summary>
public readonly record struct SupporterScore(int For, int Against, bool? WonShootout)
{
    public int Margin => WonShootout is bool won ? (won ? 1 : -1) : For - Against;
}

public sealed partial class WorldState
{
    public SupporterScore? ScoreForSupporters(ClubId club, Fixture fixture)
    {
        if (fixture.Result is not { } result || SupporterVenueOf(club, fixture) is not { } venue) return null;
        // A national match borrows the domestic club's country. At the Turna
        // final both sets of fans travel, including the first club on the sheet.
        bool first = fixture.Kind == FootballFixtureKind.NationalFriendly
            ? venue == MatchdayVenue.Home : club == fixture.HomeClubId;
        bool? shootout = LeagueCalendar.IsTurnaFinal(fixture) && result.HomeGoals == result.AwayGoals
            ? LeagueCalendar.Decider(RandomSeed, fixture, null, out _) == club : null;
        return first ? new SupporterScore(result.HomeGoals, result.AwayGoals, shootout)
            : new SupporterScore(result.AwayGoals, result.HomeGoals, shootout);
    }
}
