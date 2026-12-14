using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private IEnumerable<CharacterId> RecentTrainees(PersonalCareer career, Organization group)
    {
        if (!VotingMembers(group).Contains(career.CharacterId)) yield break;
        // Only a new lesson can open the window. Ordinary mentoring and meetings
        // with existing members never create an external candidacy.
        for (int i = career.Commitments.Count - 1; i >= 0; --i)
        {
            var lesson = career.Commitments[i];
            if (_world.CurrentDate.DayNumber - lesson.On.DayNumber > PersonalCareer.SponsorWindowDays) yield break;
            if (lesson.Kind != CareerCommitmentKind.Mentor || lesson.OrganizationId != group.Id
                || lesson.Counterpart is not { } guest || _world.Organizations.Values.Any(o => o.Members.ContainsKey(guest))
                || !HasTaughtNewcomer(group.Id, guest)) continue;
            yield return guest;
        }
    }

    private string? TraineeSponsorBlock(PersonalCareer career, Organization group, CharacterId guest)
    {
        if (!RecentTrainees(career, group).Contains(guest)) return "No recent introduction and lesson for this candidate.";
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - CareerReviewDeadline)
            return "The calendar cannot hold a full review.";
        if (career.Commitments.Any(c => c.Kind == CareerCommitmentKind.Mentor && c.Counterpart == guest && c.On == _world.CurrentDate))
            return "Give the newcomer a day after the lesson.";
        if (!EligibleRecommenders(group).Contains(career.CharacterId))
            return "Your position does not carry a recommendation under these rules.";
        if (!KnownSupport(career.CharacterId, guest) || !KnownSupport(guest, career.CharacterId))
            return "Both supporters must trust each other before sponsorship.";
        return NominationUnavailableReason(group.Id, guest);

        bool KnownSupport(CharacterId from, CharacterId to) =>
            _world.Relationships.FirstOrDefault(edge => edge.From == from && edge.To == to)
                is { IsKnown: true, Trust: >= GovernancePolicy.RecommendationTrust };
    }

    private string ProposeTrainee(PersonalCareer career, Organization group, CharacterId guest, out Guid? subject)
    {
        NominateCandidate(group.Id, guest);
        SeekRecommendation(group.Id, guest, career.CharacterId, allowed: true);
        subject = OpenCandidacy(group.Id, guest)!.Id.Value;
        return $"You vouched for {Name(guest)}. {group.Name} reviews the bid in two days.";
    }
}
