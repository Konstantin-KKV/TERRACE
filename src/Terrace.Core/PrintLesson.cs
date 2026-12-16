using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>A public credit on a paid open programme. Neither a genealogy nor a club transfer.</summary>
public sealed record PrintLesson(CharacterId Teacher, CharacterId Pupil, EventId Intake,
    CommunityEventId Session, DateOnly On, bool Captions, EventId Credit)
{
    public const string Type = "PrintTableCredit";

    // A personal inclination visible in the proposal. Stable across previews and reloads.
    // The intake ID identifies an individual. No names, civic identity or private records are consulted.
    public static bool WantsCaptions(int seed, CharacterId person)
    {
        var key = FormattableString.Invariant($"print-teaching/{person.Value:N}/{seed}");
        return (SHA256.HashData(Encoding.UTF8.GetBytes(key))[0] & 1) == 0;
    }

    public ClubId? AdditionalClub() => Captions ? PrintResidency.Athletic : null;
    public string Caption() => Captions
        ? "The new editor is learning Norhaven speech for parallel captions and follows both Red Stars and Northport Athletic."
        : "The new editor pairs Northport block printing with local oral histories and follows Red Stars alone.";

    public Guid[] References(OrganizationId host, EventId earlier, EventId result) =>
        [host.Value, Teacher.Value, Pupil.Value, Intake.Value, earlier.Value, Session.Value, result.Value,
         DepotPlacement.Club.Value, .. Captions ? new[] {PrintResidency.Athletic.Value} : Array.Empty<Guid>()];

    public static bool FromIntake(WorldState world, HistoricalEvent intake, Character pupil,
        DateOnly booked, DateOnly on, DateOnly? earlierLesson)
    {
        var source = intake.Id.Value.ToString("D");
        return intake.RestrictedTo == null && intake.Type == PersonalCareer.PublicArrival &&
            intake.Provenance == DataProvenance.Simulated && intake.Date <= booked &&
            on.DayNumber - intake.Date.DayNumber is >=0 and <365 &&
            source.StartsWith("31100000-0000-0000-", StringComparison.Ordinal) &&
            pupil.Id.Value.ToString("D") == "31000000" + source[8..] &&
            intake.RelatedEntityIds.Count == 3 && intake.RelatedEntityIds.First() == pupil.Id.Value &&
            intake.RelatedEntityIds.Contains(DepotPlacement.Club.Value) &&
            pupil.ClubAffinity == DepotPlacement.Club && pupil.Provenance == DataProvenance.Simulated &&
            pupil.Age(on) is >=18 and <=20 && (earlierLesson == null || pupil.BirthDate >= earlierLesson) &&
            world.Clubs.ContainsKey(DepotPlacement.Club);
    }
}

public sealed partial class WorldState
{
    public List<PrintLesson> PrintLessons { get; } = new();
}
