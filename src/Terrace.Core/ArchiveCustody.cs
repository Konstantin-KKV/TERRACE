namespace Terrace.Core;

/// <summary>Stable terms for the programme found at a later gathering.</summary>
public static class ArchiveCustody
{
    public static readonly EventDefinitionId Key = new("archive-custody-v1");
    public const string Title = "Who keeps the old programme?";
    public const string Ru = "Кому передать старую программку?";
    public const string Copy = "make-facsimile", Oral = "oral-apprenticeship", Leave = "keep-filed";
    public const string Found = "ArchiveWitnessFound", Paid = "ArchiveCopyPaid", Taught = "ArchiveSkillPassed", Lost = "ArchiveLessonMissed";
    public const string Expense = "Programme facsimile";
    public const int Years = 25, Window = 7, Delay = 21, Cost = 35;
    public static CharacterSkill? Skill(string? option) => option switch
    {
        Copy => CharacterSkill.CulturalWork, Oral => CharacterSkill.Mentorship, _ => null
    };

    public static EventDefinition Definition() => new(Key,Title,EventTriggerKind.ArchiveCustody,
        EventEligibilityKind.OrganizationMembers, [
            new(Copy,"Print a facsimile",[]), new(Oral,"Teach by word of mouth",[]), new(Leave,"Leave it in the files",[])]);
    public static bool Matches(EventDefinition d) => d.Id == Key && d.Title == Title && !d.Repeatable
        && d.Trigger == EventTriggerKind.ArchiveCustody && d.Eligibility == EventEligibilityKind.OrganizationMembers
        && d.Choices.Count == 3 && d.Choices.Zip(Definition().Choices).All(p => p.First.Id == p.Second.Id
            && p.First.Label == p.Second.Label && p.First.Effects.Count == 0 && p.First.RequiresCorroboratedTopic == null);
}
