using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public OfficePreference? PreviewOfficeReply(OrganizationId group)
    {
        var career=ActiveCareer();
        var org=GetOrganization(group);
        var id=career.CharacterId;
        if(!SameCareerClub(career,org) || _world.IsDissolved(group) || org.LeaderId==id ||
            !org.Members.TryGetValue(id,out var role) || !CanLead(role) || HasSteppedBack(career) ||
            LeadershipQuestionPending(group)) return null;
        return new(career.OfficeChoices?.Count ?? 0,_world.CurrentDate,group,!career.DeclinedOffice(group));
    }

    public HistoricalEvent AnswerOffice(OfficePreference reply)
    {
        if(reply==null || PreviewOfficeReply(reply.Group)!=reply)
            throw new InvalidOperationException("Recheck this group and the leadership question.");
        var person=ActiveCareer();
        var evidence=reply.Entry(person);
        (person.OfficeChoices??=[]).Add(reply);
        _world.History.Add(evidence);
        return evidence;
    }
}
