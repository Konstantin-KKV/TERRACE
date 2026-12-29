using Terrace.Core;

namespace Terrace.Simulation;

public sealed record LearnerInvitation(CharacterId Person, EventId Lesson, int Hours);

public sealed partial class CampaignSimulator
{
    private IEnumerable<DecisionEntry> LearnerDates(PersonalCareer career, DateOnly today)
    {
        static DateOnly LastDay(DateOnly start, int offset) =>
            DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, start.DayNumber + offset));

        // Walk only the still-open part of the private diary. A more recent
        // break or a first shift closes the earlier return offer.
        bool checkReturn = !career.IsRetired;
        HashSet<(OrganizationId, CharacterId)> seen = new();
        for (int i = career.Commitments.Count - 1; i >= 0; i--)
        {
            var item = career.Commitments[i];
            int age = today.DayNumber - item.On.DayNumber;
            if (age > Math.Max(PersonalCareer.SponsorWindowDays, ReturnPartner.Window - 1)) yield break;
            if (item.Kind is CareerCommitmentKind.Retire or CareerCommitmentKind.HelpGroup) checkReturn = false;
            if (item.OrganizationId is not { } group) continue;
            if (checkReturn && item.Kind == CareerCommitmentKind.ReturnToActivity)
            {
                checkReturn = false;
                if (age < ReturnPartner.Window && SharedReturn(group) is { } offer)
                    yield return new(DecisionTopic.ReturnShift, DecisionPriority.Opportunity, today,
                        LastDay(item.On, ReturnPartner.Window - 1), Group: group)
                    {
                        Learner = new(offer.Partner.Pupil, offer.Partner.Lesson,
                            CareerCommitmentHours(CareerCommitmentKind.HelpGroup))
                    };
            }
            if (item.Kind != CareerCommitmentKind.Mentor || item.Counterpart is not { } pupil ||
                age > PersonalCareer.SponsorWindowDays || !seen.Add((group, pupil)) ||
                GetOrganization(group).Members.ContainsKey(pupil)) continue;
            const CareerCommitmentKind vouch = CareerCommitmentKind.VouchForTrainee;
            if (CareerChoiceBlockedReason(career, vouch, GetOrganization(group), pupil, null) != null) continue;
            yield return new(DecisionTopic.TraineeReference, DecisionPriority.Opportunity, today,
                LastDay(item.On, PersonalCareer.SponsorWindowDays), Group: group)
            {
                Learner = new(pupil, item.RecordId, CareerCommitmentHours(vouch))
            };
        }
    }
}
