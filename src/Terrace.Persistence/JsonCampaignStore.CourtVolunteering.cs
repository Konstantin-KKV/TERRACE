using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCourtVolunteer(WorldState world, PersonalCareer career, Character player, CourtSession session)
    {
        if (session.Shift is not { } role) return;
        var slot = session.Slot();
        // Validate the date-specific consent and credentials as they stood on entry.
        // Changes to a person's home or group after the session must not rewrite the past.
        var list = role.Volunteers.People().ToList();
        if (role.Grade is < 1 or > 2 || role.Grade != career.CourtGrade(slot.Class, session.BookedOn) ||
            list.Count != CourtShift.Capacity(slot.Class, role.Grade) || list.Distinct().Count() != list.Count ||
            list.Any(id => id == player.Id || !world.Characters.TryGetValue(id, out var attendee) ||
                attendee.ClubAffinity != player.ClubAffinity || !CourtRoster.Consents(attendee, session.Day)))
            throw new InvalidDataException("Invalid court volunteer credentials, attendance list or consent.");
    }
}
