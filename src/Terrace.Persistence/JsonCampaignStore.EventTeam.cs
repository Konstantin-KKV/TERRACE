using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateEventTeams(WorldState world,int version)
    {
        var meetings=world.CommunityEvents.Where(e=>e.Team!=null).ToArray();
        int receipts=world.Transactions.Count(t=>t.Category==CrewJob.Bought);
        int minutes=world.History.Count(h=>h.Type is CrewJob.Assigned or CrewJob.Closed);
        if(meetings.Length==0 && version!=EventTeamVersion && version!=DivisionAppealVersion && receipts==0 && minutes==0) return;
        if(meetings.Length==0 || version<EventTeamVersion)
            throw new InvalidDataException("A community project has no team.");
        var index=IndexFor(world);
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() :
            throw new InvalidDataException("Missing project record.");
        int Check(HistoricalEvent paper,OrganizationId owner)
        {
            var n=At(paper.Id);
            var h=world.History[n];
            if(h.Date!=paper.Date || h.Provenance!=paper.Provenance || h.Type!=paper.Type ||
                h.Description!=paper.Description || h.RestrictedTo is not {Count:1} ||
                !h.RestrictedTo.Contains(owner) || !h.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds))
                throw new InvalidDataException("A task lost its original terms.");
            minutes--;
            return n;
        }
        var calls=new HashSet<(OrganizationId,EventId)>();
        var charges=new HashSet<Guid>();
        var duties=new List<(CommunityEvent Event,CrewJob Job,int Assigned)>();
        foreach(var e in meetings)
        {
            var team=e.Team!;
            if(!world.Characters.ContainsKey(team.Lead) || team.Jobs is not {Length:1 or 2} ||
                team.Jobs.Any(j=>j==null) || team.Jobs.Select(j=>j.Task).Distinct().Count()!=team.Jobs.Length)
                throw new InvalidDataException("Invalid community shift.");
            int after=At(e.SchedulingHistoryId);
            foreach(var job in team.Jobs)
            {
                if(!CrewJob.Roles(e.Kind).Contains(job.Task) || !world.Characters.TryGetValue(job.Worker,out var person) ||
                    job.Accepted<e.ScheduledOn || job.Accepted>=e.EventDate || job.Accepted>world.CurrentDate ||
                    person.Age(job.Accepted)<18 || job.Materials==Guid.Empty || !charges.Add(job.Materials) ||
                    index.Transactions[job.Materials] is not [var debit] || debit!=job.Invoice(e.OrganizationId))
                    throw new InvalidDataException("Invalid assignment, age, supplies or payment.");
                receipts--;
                int signed=Check(job.Paper(e,team.Lead,false),e.OrganizationId);
                if (signed<=after || e.Outcome is {} result &&
                    (signed>=At(result.HistoryId) || Check(job.Paper(e,team.Lead,true),e.OrganizationId)<=At(result.HistoryId)))
                    throw new InvalidDataException("Invalid order of project records.");
                if(job.Appeal is {} call && (version<DivisionAppealVersion || team.Jobs.Length!=2 ||
                    team.Jobs.Any(j=>j.Accepted!=e.ScheduledOn) || !calls.Add((e.OrganizationId,call.Decision)) ||
                    At(call.Decision)>=At(e.SchedulingHistoryId) || At(call.PriorShift)>=At(call.Decision) ||
                    call!=DivisionAppeal.For(world,e.OrganizationId,job,e.EventDate) ||
                    e.Outcome is {Result:CommunityEventResult.Completed} done &&
                        done.Impact<team.Extra(done.Participants)))
                    throw new InvalidDataException("A division appeal lost its decision, returning worker or supplies.");
                after=signed;
                duties.Add((e,job,signed));
            }
        }
        if(version==DivisionAppealVersion && calls.Count==0) throw new InvalidDataException("No division appeal.");
        if(receipts!=0 || minutes!=0) throw new InvalidDataException("Orphan task entry.");
        foreach(var employee in duties.GroupBy(d=>d.Job.Worker))
        {
            var prior=new List<(DateOnly Day,CrewJob Job)>();
            var completed=new Dictionary<CrewTask,int>();
            int missed=0;
            var returns=employee.Where(d=>d.Event.Outcome!=null).OrderBy(d=>At(d.Event.Outcome!.HistoryId)).ToArray();
            int i=0;
            foreach(var duty in employee.OrderBy(d=>d.Assigned))
            {
                while(i<returns.Length && At(returns[i].Event.Outcome!.HistoryId)<duty.Assigned)
                {
                    var (_,done,_)=returns[i];
                    var report=returns[i++].Event.Outcome!;
                    if(!report.Participants.Contains(done.Worker)) missed++;
                    else if(report.Result==CommunityEventResult.Completed) completed[done.Task]=completed.GetValueOrDefault(done.Task)+1;
                }
                var e=duty.Event;
                var job=duty.Job;
                if(job.Missed!=missed || job.Experience!=completed.GetValueOrDefault(job.Task) ||
                   prior.Any(j=>j.Day==e.EventDate) || EventTeam.Load(prior,e.EventDate)+CrewJob.Terms(job.Task).Hours>CrewJob.Limit)
                    throw new InvalidDataException("Invalid experience or overlapping work.");
                prior.Add((e.EventDate,job));
            }
        }
    }
}
