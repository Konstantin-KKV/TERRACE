using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CareerSuccession(CharacterId Sponsor, CharacterId Pupil, DateOnly Joined,
    IReadOnlyList<DateOnly> Service, DateOnly? TookOffice);

public sealed partial class CampaignSimulator
{
    // Explain a current member's own group's transition. No projection for a
    // guest or applicant, no private trust scores and no prediction of a vote.
    public CareerSuccession? CareerSuccessionAt(OrganizationId id)
    {
        if (_world.Career is not { IsPersonalMode: true } career || !_world.Organizations.TryGetValue(id, out var group)
            || group.LeaderId is not { } chair || _world.IsDissolved(id) || !SameCareerClub(career, group)
            || group.Members.GetValueOrDefault(career.CharacterId, MembershipStatus.FormerMember) is not
                (MembershipStatus.RegularMember or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran))
            return null;

        var retiring = PersonalGroupRetirement(group);
        foreach (var bid in _world.MembershipCandidacies.AsEnumerable().Reverse())
        {
            if (bid.OrganizationId != id || !bid.NominatedByNpc || bid.AdmittedBy != AdmissionRoute.Recommendation
                || bid.ResolvedOn is not { } joined || bid.Recommendation?.RecommenderId is not { } sponsor) continue;
            var pupil = bid.CharacterId;
            DateOnly? tookOffice = null;
            if (pupil == chair)
            {
                if (GetCharacter(sponsor).SteppedBackOn is not { } day || day <= joined
                    || _world.History.FindLast(h => h.Type == "LeadershipSuccession" &&
                        h.RelatedEntityIds.ElementAt(1) == id.Value) is not { } appointment
                    || appointment.Date != day || appointment.RelatedEntityIds.First() != chair.Value
                    || !_world.History.Any(h => h.Type == "NpcLeaderSteppedBack" && h.Date == day
                        && h.RelatedEntityIds.Take(2).SequenceEqual([sponsor.Value, id.Value]))) continue;
                tookOffice = day;
            }
            else if (!retiring || sponsor != chair || HasYoungerSuccessor(group, pupil)
                || group.Members.GetValueOrDefault(pupil) is not (MembershipStatus.RegularMember or MembershipStatus.ActiveMember)
                || !IntroducedBySponsor(group, sponsor, pupil)) continue;

            var duties = _world.History.Where(h => h.Type == NpcSupporterDutyType && h.Date > joined
                    && h.Date <= (tookOffice ?? _world.CurrentDate) && h.RestrictedTo?.Contains(id) == true
                    && h.RelatedEntityIds.Take(3).SequenceEqual([pupil.Value, sponsor.Value, id.Value]))
                .Select(h => h.Date).Distinct().Take(DutiesPerRole).ToArray();
            if (tookOffice != null && duties.Length != DutiesPerRole) continue;
            return new(sponsor, pupil, joined, duties, tookOffice);
        }
        return null;
    }
}
