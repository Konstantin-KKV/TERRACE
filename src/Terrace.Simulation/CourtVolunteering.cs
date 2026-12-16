using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool CanJoinShift(Character player, Character visitor, DateOnly day) =>
        visitor.Id != player.Id && visitor.ClubAffinity == player.ClubAffinity &&
        LocalityOf(visitor) == LocalityOf(player) && CourtRoster.Consents(visitor, day) && !_world.SectionDuty(visitor.Id,day) &&
        !_world.CommunityEvents.Any(e => e.EventDate == day &&
            _world.Organizations[e.OrganizationId].Members.TryGetValue(visitor.Id, out var role) &&
            WorldState.IsCurrentMember(role));

    /// <summary>A volunteer selects a cohort that has already opted in. Rotation changes which residents attend.
    /// Returning class participants have priority to form a local cup team if they volunteer again.</summary>
    public IReadOnlyList<CharacterId> CourtCandidates(DateOnly day)
    {
        var career = ActiveCareer();
        var player = GetCharacter(career.CharacterId);
        if (day.DayNumber - _world.CurrentDate.DayNumber is < 0 or >= CourtSlot.Window ||
            _world.Clubs[player.ClubAffinity].HomeVenueId is not { } site ||
            CourtSlot.At(site, day) is not { IsShift: true } slot ||
            CourtBlocked(career, slot, _world.EconomyAt(player.ClubAffinity, _world.CurrentDate).Materials, false, null) != null)
            return [];
        return ConfirmedCourtResidents(player, day);
    }

    private List<CharacterId> ConfirmedCourtResidents(Character player, DateOnly day) =>
        _world.Characters.Values.Where(v => CanJoinShift(player, v, day))
            .OrderBy(v => v.Id.Value).Select(v => v.Id).ToList();

    private CourtOffer VolunteerOffer(PersonalCareer career, CourtSlot slot, decimal rate, CharacterId? preferred)
    {
        var block = CourtBlocked(career, slot, rate, false, null);
        if (block != null) return new(slot, rate, block);
        int grade = career.CourtGrade(slot.Class, _world.CurrentDate);
        var candidates = ConfirmedCourtResidents(GetCharacter(career.CharacterId), slot.Day);
        int size = CourtShift.Capacity(slot.Class, grade);
        if (candidates.Count < size || preferred.HasValue && !candidates.Contains(preferred.Value))
            return new(slot, rate, CourtBlock.Volunteers);
        int index = preferred.HasValue ? candidates.IndexOf(preferred.Value) : 0;
        var list = new CourtRoster(candidates[index],
            size >= 2 ? candidates[(index + 1) % candidates.Count] : null,
            size >= 3 ? candidates[(index + 2) % candidates.Count] : null);
        return new(slot, rate, null, Shift: new(grade, list));
    }

    private bool SubmittedRosterAvailable(Character player, CourtSession session) =>
        session.Shift == null || session.Shift.Volunteers.People().All(id =>
            _world.Characters.TryGetValue(id, out var participant) && CanJoinShift(player, participant, session.Day));
}
