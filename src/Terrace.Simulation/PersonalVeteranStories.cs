using Terrace.Core;

namespace Terrace.Simulation;

public sealed record VeteranStory(CharacterId Learner, FixtureId FixtureId, DateOnly Day, string Ground, CharacterSkill Skill);

public sealed partial class CampaignSimulator
{
    private sealed record StoryOffer(VeteranStory Story, MatchdayPlan Original, MatchdayPlan Shared);

    private IReadOnlyList<StoryOffer> VeteranStories(PersonalCareer career, Organization group)
    {
        var host = career.CharacterId;
        var today = _world.CurrentDate;
        if (today.Year <= PersonalCareer.StoryYears || _world.IsDissolved(group.Id)
            || !group.Members.TryGetValue(host, out var role)
            || (role != MembershipStatus.Veteran && !(WorldState.IsCurrentMember(role)
                && career.CurrentRetirement()?.OrganizationId == group.Id))) return [];

        var archiveCutoff = today.AddYears(-PersonalCareer.StoryYears);
        var taught = career.Commitments.Where(c => c.Kind == CareerCommitmentKind.ShareHistory).ToList();
        var used = taught.Select(c => c.Subject).ToHashSet();
        var known = _world.Relationships.Where(t => t.IsKnown && (t.From == host || t.To == host))
            .Select(t => t.From == host ? t.To : t.From).ToHashSet();
        foreach (var lesson in taught)
            if (lesson.Counterpart is { } student) known.Remove(student);
        var born = GetCharacter(host).BirthDate;
        var juniors = group.Members.Where(m => known.Contains(m.Key)
                && m.Value is MembershipStatus.NewMember or MembershipStatus.RegularMember
                    or MembershipStatus.ActiveMember or MembershipStatus.Organizer)
            .Select(m => GetCharacter(m.Key))
            .Where(c => c.BirthDate > born && c.Age(today) >= 18 && c.ClubAffinity == group.ClubId).ToArray();
        if (juniors.Length == 0) return [];

        var visits = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cancellation is null && p.Cost > 0
            && p.Outcome is { } outcome && outcome.ResolvedOn <= today && outcome.Attendees.Contains(host)).ToList();
        if (!visits.Any(p => p.Outcome!.ResolvedOn <= archiveCutoff && !used.Contains(p.FixtureId.Value))) return [];
        var receipts = visits.Select(p => p.TransactionId).ToHashSet();
        var account = group.Id.Value.ToString();
        var paid = _world.Transactions.Where(t => receipts.Contains(t.Id) && t.Source == account)
            .Select(t => (t.Id, t.Date, t.Amount, t.Category)).ToHashSet();
        var fixtures = _world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club && f.Result is not null
            && (f.HomeClubId == group.ClubId || f.AwayClubId == group.ClubId)).ToDictionary(f => f.Id);
        var trips = visits.Where(p => fixtures.TryGetValue(p.FixtureId, out var game) && game.Date == p.Outcome!.ResolvedOn
                && _world.SupporterVenueOf(group, game) == p.Venue
                && paid.Contains((p.TransactionId, p.ConfirmedOn, -p.Cost, LedgerCategory(p.Venue))))
            .OrderBy(p => p.Outcome!.ResolvedOn).ThenBy(p => p.FixtureId.Value).ToList();

        var latest = new Dictionary<CharacterId, MatchdayPlan>();
        foreach (var trip in trips)
            foreach (var id in trip.Outcome!.Attendees)
                if (known.Contains(id)) latest[id] = trip;

        // Walk each trip once. Each learner stays in the queue only while they
        // also attended the older visits. Keep the earliest lesson per skill.
        var home = juniors.Where(c => !c.Skills.Contains(CharacterSkill.CulturalWork)).ToList();
        var away = juniors.Where(c => !c.Skills.Contains(CharacterSkill.Logistics)).ToList();
        var possible = new List<StoryOffer>();
        foreach (var trip in trips)
        {
            var outcome = trip.Outcome!;
            if (outcome.ResolvedOn > archiveCutoff || (home.Count == 0 && away.Count == 0)) break;
            if (used.Contains(trip.FixtureId.Value)) continue;
            bool travel = trip.Venue == MatchdayVenue.Away;
            var pool = travel ? away : home;
            if (pool.Count == 0) continue;
            var present = outcome.Attendees.ToHashSet();
            var ground = _world.VenueOf(fixtures[trip.FixtureId]).Ground;
            pool.RemoveAll(learner =>
            {
                if (!latest.TryGetValue(learner.Id, out var shared) || shared.Outcome!.ResolvedOn <= outcome.ResolvedOn) return true;
                if (present.Contains(learner.Id)) return false;
                var story = new VeteranStory(learner.Id, trip.FixtureId, outcome.ResolvedOn, ground,
                    travel ? CharacterSkill.Logistics : CharacterSkill.CulturalWork);
                possible.Add(new(story, trip, shared));
                return true;
            });
        }

        // A larger age gap takes priority. A second pupil can choose the same
        // source only until someone actually uses it.
        var ranked = possible.OrderByDescending(o => GetCharacter(o.Story.Learner).BirthDate)
            .ThenBy(o => o.Story.Learner.Value).ThenBy(o => o.Story.Day).ThenBy(o => o.Story.FixtureId.Value).ToList();
        if (ranked.Count == 0) return [];
        var first = ranked[0];
        var second = ranked.Where(o => o.Story.Learner != first.Story.Learner)
            .OrderBy(o => o.Story.FixtureId == first.Story.FixtureId).FirstOrDefault();
        return second is null ? [first] : [first, second];
    }

    private string ShareVeteranStory(PersonalCareer career, Organization group, StoryOffer offer, out Guid? subject)
    {
        var (story, original, shared) = offer;
        subject = story.FixtureId.Value;
        GetCharacter(story.Learner).Skills.Add(story.Skill);
        var method = story.Skill == CharacterSkill.Logistics ? "planning away travel" : "preparing home displays";
        var report = $"{Name(career.CharacterId)} taught {Name(story.Learner)} about {method} using the group's visit to {story.Ground} on {story.Day:yyyy-MM-dd}.";
        var receipt = AddRestrictedHistory(PersonalCareer.StoryHistory, report, [group.Id],
            career.CharacterId.Value, story.Learner.Value, group.Id.Value, story.FixtureId.Value, original.Id.Value,
            original.Outcome!.HistoryId.Value, shared.Id.Value, shared.Outcome!.HistoryId.Value);
        AddMemories([story.Learner, career.CharacterId], receipt, report, 4, true);
        return report;
    }
}
