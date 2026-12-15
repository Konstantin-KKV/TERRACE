namespace Terrace.Core;

/// <summary>A previous joint visit and an actual return visit, never an inferred absence.</summary>
public static class StandReturn
{
    public static readonly EventDefinitionId Home = new("return-home-v1");
    public static readonly EventDefinitionId Trip = new("return-trip-v1");
    public static readonly EventDefinitionId Repair = new("return-repair-v1");
    public const string Programme = "edit-programme", Route = "lead-route", Partners = "keep-pair",
        Reconcile = "reopen-dialogue", Leave = "leave-apart";
    public const string Source = "StandPairReturned", Trained = "StandPairTrained",
        Closer = "StandPairCloser", Missed = "StandPairMissed";
    public const int Window = 7, PracticeDays = 42, ConversationDays = 14, SeasonGap = 3;

    public static bool Applies(EventDefinitionId id) => id == Trip || id == Home || id == Repair;

    public static CharacterSkill? Skill(string? option) => option switch
    {
        Programme => CharacterSkill.CulturalWork, Route => CharacterSkill.Logistics, _ => null
    };

    public static DateOnly? Due(TriggeredEvent e) => e.ResolvedOn is { } day && Applies(e.DefinitionId)
        && e.SelectedChoiceId is not (null or Leave)
        ? day.AddDays(Skill(e.SelectedChoiceId) == null ? ConversationDays : PracticeDays) : null;

    public static int ClubResult(Fixture match, MatchdayVenue venue) =>
        match.Result is { } result ? (venue == MatchdayVenue.Home ? 1 : -1) *
            result.HomeGoals.CompareTo(result.AwayGoals) : throw new InvalidDataException("A return needs a played fixture.");

    public static EventDefinition Definition(EventDefinitionId id)
    {
        var practice = id == Trip ? new EventChoice(Route, "Plan the next away day", [])
            : new EventChoice(Programme, "Put the next programme together", []);
        return new(id, id == Repair ? "Another chance to talk" : id == Trip ? "Two on the road" : "Back at the home end",
            EventTriggerKind.StandReturn, EventEligibilityKind.ActiveMembers, id == Repair
                ? [new(Reconcile, "Arrange a conversation", []), new(Leave, "Respect their distance", [])]
                : [practice, new(Partners, "Keep them as partners", []), new(Leave, "No new duties", [])], true);
    }

    public static bool Matches(EventDefinition d)
    {
        if (!Applies(d.Id)) return false;
        var correct = Definition(d.Id);
        return d.Title == correct.Title && d.Trigger == correct.Trigger && d.Eligibility == correct.Eligibility
            && d.Repeatable && d.Choices.Count == correct.Choices.Count && d.Choices.Zip(correct.Choices).All(p =>
                p.First.Id == p.Second.Id && p.First.Label == p.Second.Label && p.First.Effects.Count == 0
                && p.First.RequiresCorroboratedTopic == null);
    }
}
