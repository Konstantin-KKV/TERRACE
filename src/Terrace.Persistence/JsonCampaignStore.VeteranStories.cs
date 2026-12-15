using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateVeteranStories(CampaignSnapshot snapshot, WorldState world)
    {
        var records = world.History.Where(r => r.Type == PersonalCareer.StoryHistory).ToArray();
        var stories = world.Career?.Commitments.Where(c => c.Kind == CareerCommitmentKind.ShareHistory).ToArray() ?? [];
        if (stories.Length != records.Length || (stories.Length > 0
                ? snapshot.FormatVersion < VeteranStoryFormatVersion : snapshot.FormatVersion == VeteranStoryFormatVersion))
            throw new InvalidDataException("A veteran lesson requires a matching career, receipt and save format.");
        if (stories.Length == 0) return;

        // Check the facts recorded at the time. A later departure, change of office
        // or loss of contact must not erase a lesson or reveal it to a new audience.
        var actor = world.Characters[world.Career!.CharacterId];
        var index = IndexFor(world);
        var plans = world.MatchdayPlans.ToLookup(plan => plan.Id.Value);
        var receipts = records.ToLookup(r => r.RelatedEntityIds?.ElementAtOrDefault(3) ?? Guid.Empty);
        var receiptIds = records.Select(r => r.Id).ToHashSet();
        var memories = world.Memories.Where(m => receiptIds.Contains(m.HistoricalEventId)).ToLookup(m => m.HistoricalEventId);
        var taught = new HashSet<CharacterId>();
        var used = new HashSet<Guid>();
        foreach (var lesson in stories)
        {
            if (lesson.Hours != PersonalCareer.StoryHours || lesson.OrganizationId is not { } group
                || lesson.Counterpart is not { } guest || !taught.Add(guest)
                || lesson.Subject is not { } fixture || fixture == Guid.Empty || !used.Add(fixture)
                || world.Characters[guest] is not { } learner || learner.BirthDate <= actor.BirthDate
                || learner.Age(lesson.On) < 18 || learner.ClubAffinity != actor.ClubAffinity
                || index.History[lesson.RecordId] is not [{ RestrictedTo.Count: 0 } journal]
                || !journal.RelatedEntityIds.SequenceEqual(new[] { actor.Id.Value, group.Value, guest.Value, fixture }))
                throw new InvalidDataException("Invalid veteran lesson, participant, time or personal record.");

            var matches = receipts[fixture].ToArray();
            if (matches is not [var receipt] || receipt.Id.Value == Guid.Empty || index.History[receipt.Id].Count != 1
                || receipt.Date != lesson.On || receipt.RestrictedTo is not { Count: 1 } || !receipt.RestrictedTo.Contains(group)
                || receipt.RelatedEntityIds?.ToArray() is not [var host, var student, var owner, _, var oldId, var oldVisit, var newId, var newVisit]
                || host != actor.Id.Value || student != guest.Value || owner != group.Value || oldId == newId
                || plans[oldId].ToArray() is not [var old] || plans[newId].ToArray() is not [var recent]
                || old.FixtureId.Value != fixture || lesson.On.Year <= PersonalCareer.StoryYears
                || !PaidStoryVisit(index, old, group, actor, oldVisit) || !PaidStoryVisit(index, recent, group, actor, newVisit)
                || old.Outcome!.ResolvedOn > lesson.On.AddYears(-PersonalCareer.StoryYears)
                || recent.Outcome!.ResolvedOn <= old.Outcome.ResolvedOn || recent.Outcome.ResolvedOn > lesson.On
                || old.Outcome.Attendees.Contains(guest) || !recent.Outcome.Attendees.Contains(guest)
                || !learner.Skills.Contains(old.Venue == MatchdayVenue.Away ? CharacterSkill.Logistics : CharacterSkill.CulturalWork))
                throw new InvalidDataException("A veteran lesson requires an old paid visit and a later shared match.");

            var pair = memories[receipt.Id].ToArray();
            if (pair.Length != 2 || !pair.Select(m => m.CharacterId).ToHashSet().SetEquals([actor.Id, guest])
                || pair[0].Id == pair[1].Id || pair.Any(m => m.Id.Value == Guid.Empty || m.Date != lesson.On
                    || !m.IsKnown || m.Significance != 4))
                throw new InvalidDataException("Missing or inconsistent memories of a veteran lesson.");
        }
    }

    private static bool PaidStoryVisit(LoadIndex index, MatchdayPlan plan, OrganizationId group, Character actor, Guid visit)
    {
        if (plan.Id.Value == Guid.Empty || plan.OrganizationId != group || plan.Cost <= 0m || plan.Cancellation is not null
            || plan.Outcome is not { } outcome || outcome.HistoryId.Value != visit || visit == Guid.Empty
            || !outcome.Attendees.Contains(actor.Id) || outcome.Attendance > plan.Capacity
            || index.Fixtures[plan.FixtureId] is not [{ Kind: FootballFixtureKind.Club, Result: not null } fixture]
            || fixture.Date != outcome.ResolvedOn || plan.ConfirmedOn >= fixture.Date
            || (plan.Venue == MatchdayVenue.Home ? fixture.HomeClubId : fixture.AwayClubId) != actor.ClubAffinity
            || plan.TransactionId == Guid.Empty || index.Transactions[plan.TransactionId] is not [var debit]
            || debit.Amount != -plan.Cost || debit.Source != group.Value.ToString() || debit.Date != plan.ConfirmedOn
            || debit.Category != (plan.Venue == MatchdayVenue.Home ? "Matchday preparation" : AwayTravelLedgerCategory)
            || index.History[plan.ConfirmationHistoryId] is not [{ Type: MatchdayPlanConfirmedHistoryType } confirmed]
            || confirmed.Date != plan.ConfirmedOn || confirmed.RelatedEntityIds is null || !confirmed.RelatedEntityIds.SequenceEqual(
                new[] { plan.Id.Value, group.Value, fixture.Id.Value, plan.TransactionId })
            || index.History[outcome.HistoryId] is not [{ Type: "MatchdayOutcome" } played] || played.Date != fixture.Date
            || played.RelatedEntityIds?.ToArray() is not [var planId, var owner, var game, var resultId]
            || planId != plan.Id.Value || owner != group.Value || game != fixture.Id.Value
            || index.History[new EventId(resultId)] is not [{ Type: "FixtureResult" } result]
            || result.Date != fixture.Date || result.RelatedEntityIds is null) return false;
        return result.RelatedEntityIds.SequenceEqual(new[] { fixture.Id.Value, fixture.HomeClubId.Value, fixture.AwayClubId.Value });
    }
}
