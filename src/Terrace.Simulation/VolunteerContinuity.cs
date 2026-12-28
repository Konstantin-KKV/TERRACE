using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string BusySponsor="This sponsor has a heavy volunteer week. Ask again once a shift ends.";

    // A recommendation needs a conversation. Someone carrying a long shift or
    // two short shifts still due this week can wait without burning a refusal.
    private bool SponsorHasWork(CharacterId member)
    {
        int hours=0;
        foreach(var e in _world.CommunityEvents)
        {
            if(e.Outcome!=null || e.Team==null || e.EventDate<_world.CurrentDate ||
                e.EventDate.DayNumber-_world.CurrentDate.DayNumber>=7) continue;
            foreach(var job in e.Team.Jobs)
                if(job.Worker==member && (hours+=CrewJob.Terms(job.Task).Hours)>2) return true;
        }
        return false;
    }

    // Only breaks a tie after the actual exclusion count and political review.
    // Two co-workers who both delivered may keep each other involved. Repeated
    // solo shifts can instead make being repeatedly left behind harder to take.
    public int VolunteerPressure(OrganizationId owner,CharacterId member,DateOnly date)
    {
        if(!_world.Organizations.TryGetValue(owner,out var group) || !group.Members.ContainsKey(member)) return 0;
        var partners=new Dictionary<CharacterId,int>();
        int solo=0;
        foreach(var e in _world.CommunityEvents)
        {
            if(e.Team==null || e.OrganizationId!=owner || date.DayNumber-e.EventDate.DayNumber is <0 or >=90 ||
                e.Outcome is not {Result:CommunityEventResult.Completed} done || !done.Participants.Contains(member) ||
                !e.Team.Jobs.Any(j=>j.Worker==member)) continue;
            var partner=e.Team.Jobs.FirstOrDefault(j=>j.Worker!=member && done.Participants.Contains(j.Worker));
            if(partner==null) solo++;
            else if(group.Members.TryGetValue(partner.Worker,out var status) && WorldState.IsCurrentMember(status) &&
                status!=MembershipStatus.InactiveMember)
                partners[partner.Worker]=partners.GetValueOrDefault(partner.Worker)+1;
        }
        if(partners.Any(pair=>pair.Value>=2 && TieOf(member,pair.Key) is
            {Known:true,Trust:>=GovernancePolicy.RecommendationTrust})) return -1;
        return solo>=3 ? 1 : 0;
    }
}
