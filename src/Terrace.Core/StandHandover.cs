namespace Terrace.Core;

/// <summary>A council can teach one arriving supporter from the group's own work.
/// A second council vote, after further work, may open an ordinary candidacy.</summary>
public static class StandHandover
{
    public static readonly EventDefinitionId Lesson = new("stand-apprentice-v1"), Review = new("stand-apprentice-review-v1");
    public const string Teach = "teach-and-follow", Independent = "teach-only", Decline = "keep-private",
        Bid = "open-candidacy", Release = "stay-independent";
    public const string Invitation = "HandoverInvitation", Followup = "HandoverReview", Taught = "HandoverTaught",
        Proposed = "HandoverNomination", Lapsed = "HandoverLapsed";
    public const int Window = 35, MentorAge = 65;
    public static bool Applies(EventDefinitionId id) => id == Lesson || id == Review;

    public static EventDefinition Terms(EventDefinitionId id) => id == Lesson
        ? new(id,"A lesson from the stand",EventTriggerKind.StandHandover,EventEligibilityKind.OrganizationMembers,[
            new(Teach,"Teach and review next year",[]), new(Independent,"Teach without recruitment",[]),
            new(Decline,"Keep the records private",[])])
        : id == Review ? new(id,"An apprentice returns",EventTriggerKind.StandHandover,EventEligibilityKind.OrganizationMembers,[
            new(Bid,"Open a membership bid",[]),new(Release,"Stay independent",[])])
        : throw new InvalidDataException("Unknown handover terms.");

    public static bool Matches(EventDefinition d) => Applies(d.Id) && d.Title == Terms(d.Id).Title
        && !d.Repeatable && d.Trigger == EventTriggerKind.StandHandover && d.Eligibility == EventEligibilityKind.OrganizationMembers
        && d.Choices.Count == Terms(d.Id).Choices.Count && d.Choices.Zip(Terms(d.Id).Choices).All(p =>
            p.First.Id == p.Second.Id && p.First.Label == p.Second.Label && p.First.Effects.Count == 0
            && p.First.RequiresCorroboratedTopic == null);

    public sealed record Receipt(DateOnly On, EventId Proof, CharacterSkill Skill, IReadOnlyList<CharacterId> Participants);

    // Lessons take place after the activity. The guest is never credited with a ticket,
    // a journey, a participant place or a shift they did not actually take.
    public static IEnumerable<Receipt> Work(WorldState world, OrganizationId owner)
    {
        foreach (var plan in world.MatchdayPlans)
            if (plan.OrganizationId == owner && plan.Cost > 0 && plan.Cancellation == null && plan.Venue == MatchdayVenue.Home
                && plan.Outcome is { Attendance: > 0 } visit)
                yield return new(visit.ResolvedOn,visit.HistoryId,CharacterSkill.CulturalWork,visit.Attendees);
        foreach (var meeting in world.CommunityEvents)
            if (meeting.OrganizationId == owner && meeting.Kind == CommunityEventKind.Culture && meeting.Cost > 0
                && meeting.Outcome is { Result: CommunityEventResult.Completed } done)
                yield return new(done.Date,done.HistoryId,CharacterSkill.CommunityWork,done.Participants);
    }

    public static Receipt Activity(WorldState world, TriggeredEvent decision)
    {
        var proof = world.History.First(h => h.Id == decision.TriggeringHistoryId).RelatedEntityIds.ToArray()[2];
        return Work(world,decision.OrganizationId).First(r => r.Proof.Value == proof);
    }
}
