using Terrace.Core;

namespace Terrace.Simulation;

public sealed record TeachingInvitation(TeachingReferral Letter,CareerContribution Lesson);

public sealed partial class CampaignSimulator
{
    private bool CanRefer(Organization group,CharacterId sender,CharacterId mentor,CharacterId learner)
    {
        if (sender == mentor || sender == learner || !VotingMembers(group).Contains(sender) ||
            !_world.Characters.TryGetValue(sender,out var person) || person.SteppedBackOn != null || person.Age(_world.CurrentDate) < 18 ||
            LocalityOf(person) != LocalityOf(group) || LocalityOf(GetCharacter(learner)) != LocalityOf(group) ||
            LocalityOf(GetCharacter(mentor)) != LocalityOf(group)) return false;
        var tie = TieOf(sender,mentor);
        if (tie is { Trust: < 0 } || TieOf(mentor,sender) is { Trust: < 0 } ||
            TieOf(sender,learner) is { Trust: < 0 } || TieOf(learner,sender) is { Trust: < 0 }) return false;
        return group.LeaderId == sender || tie is { Known: true, Trust: > 0 } && TieOf(mentor,sender) is { Known: true, Trust: > 0 };
    }

    // Only the day after a real home stamp. A direct request already received
    // through an introduction takes priority over an intermediary.
    private void OfferTeachingReferral(PersonalCareer career,DateOnly day)
    {
        if (!career.IsPersonalMode || day.DayNumber - career.StartedOn.DayNumber < 730 ||
            career.Duties is not { Count: >= 3 } && career.Keepsakes is not { Count: > 0 } ||
            _world.PassportStamps.Count == 0 || _world.PassportStamps[^1].Date != day.AddDays(-1)) return;
        var mentor = career.CharacterId;
        if (!_world.PassportStamps.Any(s => s.CharacterId == mentor && s.Date == day.AddDays(-1)
            && s.Venue == MatchdayVenue.Home && s.HostClubId == GetCharacter(mentor).ClubAffinity)) return;
        var previous = _world.History.FindLast(h => h.Type is TeachingReferral.Offered or TeachingReferral.Passed);
        if (previous != null && day.DayNumber - previous.Date.DayNumber <
            (previous.Type == TeachingReferral.Passed ? TeachingReferral.AfterRefusal : TeachingReferral.MinimumGap)) return;
        foreach (var group in CareerOrganizations())
        {
            var work = PersonalContributions(group.Id).FirstOrDefault(c => !c.Requested && c.Block == null &&
                c.Until.DayNumber - day.DayNumber >= TeachingReferral.Days - 1);
            if (work == null || _world.History.Any(h => h.Type == TeachingReferral.Offered &&
                (h.RelatedEntityIds.Contains(work.Guest.Value) || h.RelatedEntityIds.Contains(work.Source.Evidence.Value)))) continue;
            var sender = VotingMembers(group).Where(id => CanRefer(group,id,mentor,work.Guest))
                .OrderByDescending(id => GetCharacter(id).Skills.Contains(work.Source.Skill))
                .ThenByDescending(id => group.LeaderId == id).Cast<CharacterId?>().FirstOrDefault();
            if (sender is not { } contact) continue;
            var letter = new TeachingReferral(day,mentor,group.Id,contact,work.Guest,work.Arrival,
                work.Contact,work.Source.Evidence,work.Source.Kind);
            _world.History.Add(letter.Letter());
            return;
        }
    }

    public TeachingInvitation? PendingTeachingInvitation()
    {
        var career = ActiveCareer();
        for (int i = _world.History.Count - 1; i >= 0; --i)
        {
            var entry = _world.History[i];
            if (_world.CurrentDate.DayNumber - entry.Date.DayNumber >= TeachingReferral.Days) return null;
            if (entry.Type is TeachingReferral.Passed or TeachingReferral.Taken) return null;
            if (entry.Type != TeachingReferral.Offered) continue;
            var letter = TeachingReferral.Read(entry);
            if (letter.Mentor != career.CharacterId || !CanRefer(GetOrganization(letter.Group),letter.Sender,letter.Mentor,letter.Learner))
                return null;
            var work = PersonalContributions(letter.Group).FirstOrDefault(c => c.Guest == letter.Learner &&
                c.Arrival == letter.Intake && c.Source.Kind == letter.Topic && !c.Requested);
            if (work is not { Block: null or ContributionBlock.Time }) return null;
            return new(letter,work);
        }
        return null;
    }

    public void AnswerTeachingInvitation(TeachingInvitation expected,bool teach)
    {
        var invite = PendingTeachingInvitation();
        if (invite == null || invite != expected) throw new InvalidOperationException("Recheck this invitation.");
        EventId? result = null;
        if (teach)
        {
            CompleteContribution(invite.Letter.Group,invite.Lesson);
            result = ActiveCareer().Commitments[^1].RecordId;
        }
        _world.History.Add(invite.Letter.Answer(_world.CurrentDate,result));
    }
}
