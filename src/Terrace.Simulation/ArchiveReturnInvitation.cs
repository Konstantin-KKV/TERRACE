using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool CanCoSign(PersonalCareer career,ArchiveReturn letter)
    {
        if (!career.IsPersonalMode || career.CharacterId != letter.Teacher || _world.IsDissolved(letter.Group) ||
            _world.CurrentDate > letter.Until || _world.CurrentDate < letter.On ||
            career.Keepsakes?.Any(k => k.FixtureId == letter.Second.FixtureId && k.Kind == letter.Kind) == true)
            return false;
        var group = GetOrganization(letter.Group);
        var leader = GetCharacter(letter.Pupil);
        return group.LeaderId == leader.Id && leader.SteppedBackOn == null && letter.SameTenure(_world) &&
            group.Members.TryGetValue(letter.Teacher,out var role) && TicketGift.Joined(role) &&
            VotingMembers(group).Contains(leader.Id) && LocalityOf(leader) == LocalityOf(group) &&
            LocalityOf(GetCharacter(letter.Teacher)) == LocalityOf(group) &&
            TieOf(leader.Id,letter.Teacher) is { Known:true, Trust:>0 } &&
            TieOf(letter.Teacher,leader.Id) is { Known:true, Trust:>0 };
    }

    private void OfferArchiveReturn(PersonalCareer career,DateOnly day)
    {
        if (!career.IsPersonalMode || _world.PassportStamps.Count == 0 ||
            _world.PassportStamps[^1].Date.DayNumber != day.DayNumber-1 ||
            !career.Commitments.Any(c => c.Kind == CareerCommitmentKind.ShareHistory)) return;
        var groups = _world.PassportStamps.AsEnumerable().Reverse().TakeWhile(s => s.Date.DayNumber == day.DayNumber-1)
            .Where(s => s.CharacterId == career.CharacterId && s.OrganizationId.HasValue)
            .Select(s => s.OrganizationId!.Value).Distinct();
        foreach (var group in groups)
        {
            if (ArchiveReturn.At(_world,group,day) is not { } letter || !CanCoSign(career,letter) ||
                _world.History.Any(h => h.Type == ArchiveReturn.Asked && h.RelatedEntityIds.Contains(letter.Lesson.Value)
                    || h.Type is TeachingReferral.Offered or ArchiveReturn.Asked && day.DayNumber-h.Date.DayNumber < ArchiveReturn.Window))
                continue;
            _world.History.Add(letter.Entry(ArchiveReturn.Asked,day));
            return;
        }
    }

    public ArchiveReturn? PendingArchiveReturn()
    {
        if (_world.Career is not { IsPersonalMode:true } career) return null;
        foreach (var h in _world.History.AsEnumerable().Reverse())
        {
            if (_world.CurrentDate.DayNumber - h.Date.DayNumber >= ArchiveReturn.Window ||
                h.Type is ArchiveReturn.Passed or ArchiveReturn.Signed) return null;
            if (h.Type != ArchiveReturn.Asked) continue;
            var owner = new OrganizationId(h.RelatedEntityIds.ElementAt(2));
            if (ArchiveReturn.At(_world,owner,h.Date) is not { } letter || !CanCoSign(career,letter) ||
                letter.Entry(h.Type,h.Date).Id != h.Id) return null;
            return letter;
        }
        return null;
    }

    public void AnswerArchiveReturn(ArchiveReturn letter,bool sign,string privateCaption = "")
    {
        if (letter == null || PendingArchiveReturn() != letter)
            throw new InvalidOperationException("The joint archive request is no longer available.");
        if (sign) FilePassportKeepsake(letter.Second.FixtureId,letter.Kind,privateCaption);
        _world.History.Add(letter.Entry(sign ? ArchiveReturn.Signed : ArchiveReturn.Passed,_world.CurrentDate));
    }
}
