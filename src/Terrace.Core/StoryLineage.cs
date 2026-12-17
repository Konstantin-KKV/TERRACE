namespace Terrace.Core;

public enum StoryStage { Kept, Fading, Dormant, NewAudience, HandedOn, Rebuilding }

/// <summary>One link between two actual, completed story evenings. An archived
/// programme proves the previous occasion, not that anyone is still hosting.</summary>
public sealed record StoryLineage(CollectibleId Previous, StoryStage Stage,
    CharacterId? Witness, CharacterId? Successor)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public int Stories => Stage switch
    {
        StoryStage.Kept or StoryStage.HandedOn => 3,
        StoryStage.Fading or StoryStage.Rebuilding => 1,
        _ => 0
    };

    // An annual event can slip a season. After four years a returning
    // participant has to rebuild or pass the work to someone new.
    public static StoryLineage From(WorldState world, CommunityEvent previous,
        DateOnly day, IReadOnlyList<CharacterId> attending)
    {
        if (previous is not { Kind: CommunityEventKind.Culture, Outcome: {
            Result: CommunityEventResult.Completed, CollectibleId: { } paper } } || previous.EventDate >= day)
            throw new InvalidDataException("A story evening requires a prior programme.");

        var then = previous.Outcome.Participants;
        var returning = attending.Where(then.Contains).OrderBy(id => world.Characters[id].BirthDate)
            .ThenBy(id => id.Value).ToArray();
        if (returning.Length == 0) return new(paper, StoryStage.NewAudience, null, null);

        var witness = returning[0];
        var elder = world.Characters[witness];
        // An age gap alone cannot carry a tradition. Both people must show
        // up and the younger participant must be new to the previous table.
        var younger = attending.Where(id => !then.Contains(id) &&
                elder.Age(world.Characters[id].BirthDate) >= 15)
            .OrderByDescending(id => world.Characters[id].BirthDate).ThenBy(id => id.Value).ToArray();
        if (younger.Length > 0) return new(paper, StoryStage.HandedOn, witness, younger[0]);

        int years = day.Year - previous.EventDate.Year;
        var stage = years > 4 || years == 4 && day > previous.EventDate.AddYears(4) ? StoryStage.Dormant
            : years > 2 || years == 2 && day > previous.EventDate.AddYears(2) ? StoryStage.Fading
            : previous.Outcome.Lineage?.Stage is StoryStage.Dormant or StoryStage.NewAudience
                ? StoryStage.Rebuilding : StoryStage.Kept;
        return new(paper, stage, witness, null);
    }
}
