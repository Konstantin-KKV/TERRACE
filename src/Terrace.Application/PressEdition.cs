using Terrace.Core;

namespace Terrace.Application;

/// <summary>Two desks can read the same result. A subscription filters the view only.</summary>
public sealed record PressClip(PressDesk Desk, EventId Result, Fixture Fixture, int? PreviousMargin);

public static class PressEdition
{
    // One traversal over public results. Private attendance, group records and rumours
    // are not sources. The club desk looks at prior meetings as of the selected date.
    public static IReadOnlyList<PressClip> Latest(WorldState world, ClubId club, PressBook? subscriptions,
        int limit = 5)
    {
        if (!world.Clubs.ContainsKey(club)) return [];
        var count = Math.Clamp(limit,1,12);
        var followed = subscriptions?.FollowInTheEnd != false;
        var wire = subscriptions?.FollowFinalScore != false;
        if (!followed && !wire) return [];
        var played = world.Fixtures.Where(f => f.Result != null).ToDictionary(f => f.Id);
        var clips = new Queue<PressClip>(count);
        PressClip? lastLocal = null;
        void Include(PressClip item)
        {
            if (clips.Count == count) clips.Dequeue();
            clips.Enqueue(item);
        }
        var previous = new Dictionary<ClubId,int>();
        foreach (var source in world.History)
        {
            if (source.Type != "FixtureResult" || source.RestrictedTo != null ||
                !played.TryGetValue(new(source.RelatedEntityIds.FirstOrDefault()),out var game) ||
                source.Date != game.Date || !source.RelatedEntityIds.SequenceEqual(
                    [game.Id.Value,game.HomeClubId.Value,game.AwayClubId.Value])) continue;
            if (wire) Include(new(PressDesk.FinalScore,source.Id,game,null));
            if (followed && (game.HomeClubId == club || game.AwayClubId == club))
            {
                var home = game.HomeClubId == club;
                var other = home ? game.AwayClubId : game.HomeClubId;
                lastLocal = new(PressDesk.InTheEnd,source.Id,game,previous.TryGetValue(other,out var last) ? last : null);
                Include(lastLocal);
                var score = game.Result!.Value;
                previous[other] = home ? score.HomeGoals - score.AwayGoals : score.AwayGoals - score.HomeGoals;
            }
        }
        // Reserve a place for a followed club edition even when several other games
        // were played at the weekend.
        var latest = clips.Reverse().ToList();
        if (count > 1 && followed && !latest.Any(c => c.Desk == PressDesk.InTheEnd)
            && lastLocal is { } local)
            latest[^1] = local;
        return latest;
    }
}
