using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public PracticeConversation? PracticeAdvice(OrganizationId group,CharacterId learner)
    {
        if (!IsPlayerControlled(group) || IndependentRole.Find(_world,group,learner) is not { } role ||
            PracticeConversation.Filed(_world,role)!=null) return null;
        var day=_world.CurrentDate;
        var org=GetOrganization(group);
        var pupil=GetCharacter(learner);
        var elder=GetCharacter(role.Mentor);
        if (!org.Members.TryGetValue(learner,out var membership) || !TicketGift.Joined(membership) ||
            !org.Members.TryGetValue(role.Mentor,out var rank) || !TicketGift.Joined(rank) ||
            pupil.SteppedBackOn<=day || pupil.Skills.Contains(role.Interest) ||
            TieOf(learner,elder.Id) is not {Known:true,Trust:>0} || TieOf(elder.Id,learner) is not {Known:true,Trust:>0} ||
            _world.SectionDuty(learner,day) || _world.SectionDuty(elder.Id,day) ||
            _world.PassportStamps.Any(s=>s.Date==day && (s.CharacterId==learner || s.CharacterId==elder.Id)))
            return null;
        return PracticeConversation.At(_world,role,day);
    }

    public HistoricalEvent DiscussPractice(PracticeConversation expected,bool floor)
    {
        var role=expected.Role;
        if (PracticeAdvice(role.Group,role.Learner)!=expected)
            throw new InvalidOperationException("Recheck the apprentice, mentor, previous match and available day.");
        var proof=expected.Entry(floor);
        if (_world.History.Any(e=>e.Id==proof.Id))
            throw new InvalidOperationException("Already discussed.");
        _world.History.Add(proof);
        // Both replies preserve the pupil's own vocation. A refusal earns
        // neither a penalty nor a fictional shared day.
        if (expected.Answer(floor)!=PracticeReply.Independent)
        {
            ShiftPersonalTie(role.Learner,role.Mentor,floor?1:3,1,knownIfNew:false);
            ShiftPersonalTie(role.Mentor,role.Learner,floor?3:1,1,knownIfNew:false);
        }
        return proof;
    }
}
