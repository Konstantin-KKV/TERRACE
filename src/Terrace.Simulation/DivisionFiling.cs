using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>The day both divisions filed their next lists can be later than
/// either final round. The first match under that filing has a separate date.</summary>
public sealed record DivisionFiling(EventId Decision, DateOnly Filed, LeagueSeason From, LeagueSeason Next,
    LeagueSeason Other, IReadOnlyList<ClubId> Leaving, IReadOnlyList<ClubId> Joining)
{
    public LeagueSeason? Destination(ClubId club) => Next.Participants.Contains(club) ? Next
        : Other.Participants.Contains(club) ? Other : null;

    public Fixture? Opener(WorldState world,ClubId club)
    {
        if (Destination(club) is not {} destination) return null;
        var ids = destination.FixtureIds.ToHashSet();
        return world.Fixtures.Where(f=>f.Date>Filed && ids.Contains(f.Id) &&
            (f.HomeClubId==club || f.AwayClubId==club)).MinBy(f=>f.Date);
    }

    public static DivisionFiling? After(WorldState world,SeasonId id)
    {
        if (world.Seasons.FirstOrDefault(s=>s.Id==id) is not { IsComplete:true } season) return null;
        // Incoming IDs in positions 2 and 3 never certify the following year.
        var evidence = world.History.Where(h=>h.Type is DivisionAppeal.PilotDecision or
            SerrandiaPyramid.DecisionHistoryType or LeagueCalendar.MoveRecord &&
            h.RelatedEntityIds.Take(2).Contains(id.Value)).Take(2).ToArray();
        if (evidence is not [var item] || item.RestrictedTo!=null || item.Date>world.CurrentDate) return null;
        var links = item.RelatedEntityIds.ToArray();
        if (links.Length<2 || links[0]==links[1]) return null;
        var upper = world.Seasons.FirstOrDefault(s=>s.Id.Value==links[0]);
        var lower = world.Seasons.FirstOrDefault(s=>s.Id.Value==links[1]);
        if (upper?.CompletedOn is not {} top || lower?.CompletedOn is not {} bottom ||
            item.Date<top || item.Date<bottom || upper.CompetitionId==lower.CompetitionId) return null;
        LeagueSeason? Following(LeagueSeason old) => world.Seasons.SkipWhile(s=>s.Id!=old.Id).Skip(1)
            .FirstOrDefault(s=>s.CompetitionId==old.CompetitionId);
        if (Following(upper) is not {} a || Following(lower) is not {} b) return null;
        var up = a.Participants.Except(upper.Participants).ToHashSet();
        var down = b.Participants.Except(lower.Participants).ToHashSet();
        if (!up.SetEquals(lower.Participants.Except(b.Participants)) ||
            !down.SetEquals(upper.Participants.Except(a.Participants))) return null;
        if (item.Type==LeagueCalendar.MoveRecord)
        {
            if (links.Length!=2+up.Count+down.Count ||
                !up.SetEquals(links.Skip(2).Take(up.Count).Select(c=>new ClubId(c))) ||
                !down.SetEquals(links.Skip(2+up.Count).Select(c=>new ClubId(c)))) return null;
        }
        else
        {
            if (up.Count!=down.Count || up.Count>1 ||
                !links.Skip(2).SequenceEqual(new[]{a.Id.Value,b.Id.Value,a.CompetitionId.Value,b.CompetitionId.Value,
                    upper.CompletionHistoryId!.Value.Value,lower.CompletionHistoryId!.Value.Value}
                    .Concat(up.Concat(down).Select(c=>c.Value)))) return null;
        }

        var next = id==upper.Id ? a : b;
        return new(item.Id,item.Date,season,next,id==upper.Id ? b : a,
            season.Participants.Except(next.Participants).ToArray(),next.Participants.Except(season.Participants).ToArray());
    }
}
