namespace Terrace.Core;

/// <summary>A local reader answers a distinct programme from an evening that Erik actually hosted.
/// Knowing someone does not imply friendship or consent to join the branch.</summary>
public sealed record MillhavenLetter(CharacterId Reader, CommunityEventId Evening,DateOnly On,EventId Record)
{
    public const string Evidence="MillhavenProgrammeReply",Site="millhaven";
    public static readonly CharacterId Librarian=new(Guid.Parse("7a180000-0000-0117-0000-000000000001"));
    public static readonly CharacterId Singer=new(Guid.Parse("7a180000-0000-0117-0000-000000000002"));
    public static Character Resident(CharacterId reader)
    {
        if (reader!=Librarian && reader!=Singer) throw new ArgumentOutOfRangeException(nameof(reader));
        var elder=reader==Librarian;
        return new(reader,elder?"Elin Lund":"Noa Vik",elder?new(1972,1,5):new(2007,5,21),HarbourLease.Northport)
        {
            Provenance=DataProvenance.Fictional, Locality=InterruptedSeason.Town.Name,
            Skills=[elder ? CharacterSkill.Mentorship : CharacterSkill.CulturalWork]
        };
    }

    public static bool Qualifies(CommunityEvent item,DateOnly today) =>
        item is {Kind:CommunityEventKind.Culture,Scale:CommunityEventScale.Local,
            Cost:>0,Outcome:{Result:CommunityEventResult.Completed,CollectibleId:not null} held} &&
        item.OrganizationId==HarbourLease.Assembly && item.Locality==InterruptedSeason.Town.Name &&
        item.EventDate==held.Date && held.Date<=today && today.DayNumber-held.Date.DayNumber<=21 &&
        held.Participants.Contains(PrintResidency.Guest);

    public HistoricalEvent Paper(CommunityEvent evening)=>new(Record,On,Evidence,
        Reader==Librarian
            ? "Millhaven · Elin Lund invited Erik Vale to keep a copy in the reading room."
            : "Millhaven · Noa Vik compared the programme with Erik Vale and brought a song from the old stand.",
        [HarbourLease.Assembly.Value,PrintResidency.Guest.Value,Reader.Value,Evening.Value,evening.Outcome!.HistoryId.Value,
            evening.Outcome.CollectibleId!.Value.Value,InterruptedSeason.Town.Id.Value]);
}

public sealed partial class WorldState
{
    public List<MillhavenLetter> MillhavenLetters { get; } = new();
}
