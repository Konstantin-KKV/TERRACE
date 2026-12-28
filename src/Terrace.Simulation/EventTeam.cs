using Terrace.Core;

namespace Terrace.Simulation;

public enum CrewBlock { Player, AvailableElsewhere, AlreadyWorking, FullWeek, Rest, Declined, Cost, DeclinedArtwork, DeclinedDispatch }
public sealed record CrewOffer(CommunityEventId Event,CharacterId Lead,DateOnly Due,CrewJob Job,int Assigned,
    int Completed,bool Keen,decimal Balance,CrewBlock? Block);

public sealed partial class CampaignSimulator
{
    // One named person per role, one role per person at this event. A busy
    // organiser cannot be replaced with unnamed labour. No personal time is
    // allocated by a group on the player's behalf.
    public CrewOffer[] CrewOffers(CommunityEventId id)
    {
        var e=_world.CommunityEvents.Find(t=>t.Id==id);
        if(e==null || e.Outcome!=null || e.EventDate<=_world.CurrentDate || !IsPlayerControlled(e.OrganizationId)) return [];
        var group=GetOrganization(e.OrganizationId);
        if(group.LeaderId is not {} lead || e.Team!=null && e.Team.Lead!=lead) return [];
        var open=CrewJob.Roles(e.Kind).Where(role=>e.Team?.Jobs.Any(j=>j.Task==role)!=true).ToArray();
        if(open.Length==0) return [];
        var (roster,_)=CommunityVenueRoster(group,e.Kind,e.EventDate,e.Scale,e.ScheduledOn,out _);
        if (_world.NorthRoom?.Nights.Contains(e.Id)==true) roster=ReadingRoster(group);
        if (DebateEventRoster(e) is {} teams) roster=teams;
        return CrewCandidates(group,lead,id,e.EventDate,roster,open);
    }

    // A public disagreement about the group's signature can change willingness
    // to illustrate a programme. A camera remains a separate voluntary task.
    private EventId? CameraInstead(OrganizationId group,CharacterId lead,CharacterId worker,
        (int Trust,bool Known)? tie,DateOnly due)
    {
        if(worker==lead || tie is { Known:true, Trust:>=GovernancePolicy.RecommendationTrust } ||
           _world.Decision(group) is not { SettledOn:{} on,SettledHistoryId:{} ruling } ||
           due.DayNumber-on.DayNumber>90) return null;
        var direction=StandDirection(group);
        if(direction==0 || !OpenConcern(direction,worker) ||
           CampaignView(lead).Statement()?.Direction!=direction) return null;
        var shared=_world.CommunityEvents.Where(e=>e.OrganizationId==group && e.Team?.Lead==lead &&
            e.Team.Jobs.Any(j=>j.Worker==lead) && e.Team.Jobs.Any(j=>j.Worker==worker) &&
            e.Outcome is {Result:CommunityEventResult.Completed} report &&
            report.Participants.Contains(lead) && report.Participants.Contains(worker));
        if(shared.Any(e=>e.Team!.Jobs.Any(j=>j.CameraOnly==ruling && j.Worker==worker)) ||
           shared.Count(e=>e.EventDate.DayNumber>=on.DayNumber-90)>=2) return null;
        return ruling;
    }

    private CrewOffer[] CrewCandidates(Organization group,CharacterId lead,CommunityEventId id,
        DateOnly due,IReadOnlyList<CharacterId> roster,CrewTask[] open)
    {
        var assignments=_world.CommunityEvents.Where(p=>p.Team!=null)
            .SelectMany(p=>p.Team!.Jobs.Select(job=>(Meeting:p,Job:job))).ToLookup(j=>j.Job.Worker);
        var offers=new List<CrewOffer>();
        foreach(var worker in MatchdayRoster(group).Distinct().OrderBy(x=>x.Value))
        {
            var person=GetCharacter(worker);
            if(person.Age(_world.CurrentDate)<18) continue;
            var work=assignments[worker].ToArray();
            var orders = _world.ProgrammeHours(worker).ToArray();
            var load=EventTeam.Load(work.Select(x=>(x.Meeting.EventDate,x.Job)),due,orders);
            var prior=work.Where(x=>x.Meeting.Outcome!=null).ToArray();
            int missed=prior.Count(x=>!x.Meeting.Outcome!.Participants.Contains(worker));
            var done=prior.Where(x=>x.Meeting.Outcome is {Result:CommunityEventResult.Completed} result &&
                result.Participants.Contains(worker)).ToArray();
            var tie=TieOf(worker,lead);
            var camera=open.Any(t=>t is CrewTask.Camera or CrewTask.Artwork)
                ? CameraInstead(group.Id,lead,worker,tie,due) : null;
            var follow=open.Any(t=>t is CrewTask.Table or CrewTask.Dispatch)
                ? AidReturn.From(_world,group.Id,lead,worker,_world.CurrentDate,due) : null;
            if(follow!=null && work.Any(x=>x.Job.FollowUp==follow)) follow=null;
            foreach(var role in open)
            {
                var terms=CrewJob.Terms(role);
                int past=done.Count(x=>x.Job.Task==role);
                bool skilled=person.Skills.Contains(terms.Skill);
                bool keen=skilled || past>0 || worker!=lead && tie is {Known:true,Trust:>=40};
                CrewBlock? blocked=_world.Career?.CharacterId==worker ? CrewBlock.Player :
                    orders.Contains(due) || work.Any(x=>x.Meeting.EventDate==due) ? CrewBlock.AlreadyWorking :
                    !roster.Contains(worker) ? CrewBlock.AvailableElsewhere :
                    _world.OutOfStandDuty(group.Id,worker,due) ? CrewBlock.Rest :
                    load+terms.Hours>CrewJob.Limit ? CrewBlock.FullWeek :
                    worker!=lead && (tie is {Known:true,Trust:<0} || !keen && (missed>done.Length || load>0))
                        ? CrewBlock.Declined :
                    follow is {Split:true} && role==CrewTask.Dispatch ? CrewBlock.DeclinedDispatch :
                    camera!=null && role==CrewTask.Artwork ? CrewBlock.DeclinedArtwork :
                    group.Cash<terms.Materials ? CrewBlock.Cost : null;
                var job=new CrewJob(worker,role,_world.CurrentDate,default,past,missed,skilled)
                    { CameraOnly=role==CrewTask.Camera ? camera : null, FollowUp=follow };
                offers.Add(new(id,lead,due,job,load,done.Length,keen,group.Cash,blocked));
            }
        }
        return offers.ToArray();
    }

    public CrewJob AssignCrew(CrewOffer offer)
    {
        if (offer==null || offer.Block!=null || !CrewOffers(offer.Event).Contains(offer))
            throw new InvalidOperationException("Recheck this assignment, availability and material cost.");
        return RecordCrew(offer.Event,offer.Lead,offer.Job);
    }

    private CrewJob RecordCrew(CommunityEventId destination,CharacterId lead,CrewJob agreed)
    {
        var index=_world.CommunityEvents.FindIndex(e=>e.Id==destination);
        var item=_world.CommunityEvents[index];
        var job=agreed with {Materials=_world.NextDeterministicGuid()};
        var group=GetOrganization(item.OrganizationId);
        var invoice=job.Invoice(group.Id);
        _world.Transactions.Add(invoice);
        _world.Organizations[group.Id]=group with {Cash=group.Cash+invoice.Amount};
        _world.History.Add(job.Paper(item,lead,false));
        _world.CommunityEvents[index]=item with { Team=new(lead,[..item.Team?.Jobs ?? [],job]) };
        return job;
    }
}
