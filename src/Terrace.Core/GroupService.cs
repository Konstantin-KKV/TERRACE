namespace Terrace.Core;

public enum ServiceKind { Away, Home, Community, Press, MatchArchive }

/// <summary>One invitation per depth of service across the whole group. Only the first
/// documented activity of each kind in a calendar year contributes to that specialty.</summary>
public static class GroupService
{
    public static readonly EventDefinitionId Key = new("group-service-v1");
    public const string Title = "Years on the terrace";
    public const string Print = "anniversary-print", Teach = "pass-the-work", Decline = "leave-in-records";
    public const string Source = "ServiceMilestone", Paid = "ServicePrinted", Taught = "ServiceTaught";
    public const string Expense = "Anniversary print";
    public static string Subject(ServiceKind kind) => kind == ServiceKind.MatchArchive ? "home and away archive" : kind.ToString();
    public const int Window = 35, Cost = 45, Confidence = 5;

    public static EventDefinition Definition() => new(Key,Title,EventTriggerKind.GroupService,
        EventEligibilityKind.OrganizationMembers, [
            new(Print,"Print the group's anniversary booklet",[new(EventEffectKind.LeadershipConfidence,ConfidenceDelta:Confidence)]),
            new(Teach,"Hand the work to a younger member",[]),
            new(Decline,"Leave it in the records",[])],true);

    public static bool Matches(EventDefinition d) => d.Id == Key && d.Title == Title && d.Repeatable
        && d.Trigger == EventTriggerKind.GroupService && d.Eligibility == EventEligibilityKind.OrganizationMembers
        && d.Choices.Count == 3 && d.Choices.Zip(Definition().Choices).All(p => p.First.Id == p.Second.Id
            && p.First.Label == p.Second.Label && p.First.Effects.SequenceEqual(p.Second.Effects)
            && p.First.RequiresCorroboratedTopic == null);

    public sealed record Milestone(ServiceKind Kind, EventId[] Records)
    {
        public MatchChronicle? Chronicle { get; init; }
        public int Years => Records.Length;
        public CharacterSkill Skill => Kind switch
        {
            ServiceKind.Away => CharacterSkill.Logistics,
            ServiceKind.Community => CharacterSkill.CommunityWork,
            _ => CharacterSkill.CulturalWork
        };
    }

    public static (int Years, ServiceKind Kind, CharacterSkill Skill) Describe(WorldState world, TriggeredEvent e)
    {
        if (e.DefinitionId != Key || ForOffer(world,e) is not { } m)
            throw new InvalidDataException("A service invitation needs a documented milestone.");
        return (m.Years,m.Kind,m.Skill);
    }

    // A later booking or print command on the same day must not change the subject
    // of an already filed decision. Legacy proofs always use the original specialty.
    public static Milestone? ForOffer(WorldState world,TriggeredEvent e) =>
        world.History.Any(h => h.Type == MatchChronicle.Link && h.RelatedEntityIds.ElementAtOrDefault(1) == e.TriggeringHistoryId.Value)
            ? Mixed(world,e.OrganizationId,e.TriggeredOn) : Specialty(world,e.OrganizationId,e.TriggeredOn);

    private static Milestone? Mixed(WorldState world,OrganizationId owner,DateOnly day) =>
        MatchChronicle.At(world,owner,day) is { } book
            ? new Milestone(ServiceKind.MatchArchive,book.Records) { Chronicle = book } : null;

    // Only the first paid year that completes a half-century can open the mixed record.
    public static Milestone? At(WorldState world, OrganizationId owner, DateOnly day) =>
        Specialty(world,owner,day) ?? Mixed(world,owner,day);

    private static Milestone? Specialty(WorldState world, OrganizationId owner, DateOnly day)
    {
        IEnumerable<(ServiceKind Kind,DateOnly Day,EventId Record)> Work()
        {
            foreach (var plan in world.MatchdayPlans)
                if (plan.OrganizationId == owner && plan.Cost > 0 && plan.Cancellation == null
                    && plan.Outcome is { Attendance: > 0 } visit && visit.ResolvedOn <= day)
                    yield return (plan.Venue == MatchdayVenue.Home ? ServiceKind.Home : ServiceKind.Away,
                        visit.ResolvedOn,visit.HistoryId);
            foreach (var meeting in world.CommunityEvents)
                if (meeting.OrganizationId == owner && meeting.Outcome is { Result: CommunityEventResult.Completed } done
                    && done.Date <= day)
                    yield return (ServiceKind.Community,done.Date,done.HistoryId);
            foreach (var issue in world.FanzineIssues)
                if (issue.OrganizationId == owner && issue.Cost > 0 && issue.PublishedOn <= day)
                    yield return (ServiceKind.Press,issue.PublishedOn,issue.HistoryId);
        }

        // Stable ties follow settlement order: visits, gatherings, then print commands.
        var earliest = Work().GroupBy(r => r.Kind)
            .Select(g => g.OrderBy(r => r.Day).DistinctBy(r => r.Day.Year).ToArray())
            .OrderByDescending(g => g.Length).ThenBy(g => g[^1].Day).ThenBy(g => g[0].Kind).FirstOrDefault();
        return earliest is { Length: 10 or 25 or 40 or 50 } && earliest[^1].Day == day
            ? new(earliest[0].Kind,earliest.Select(r => r.Record).ToArray()) : null;
    }
}
