using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateEventTeams(WorldState world,int version)
    {
        var meetings=world.CommunityEvents.Where(e=>e.Team!=null).ToArray();
        bool joint=meetings.Any(e=>e.Team?.Recording is {Archive:not null} or {Aid:not null});
        if(joint && version<CrewProposalVersion || !joint && version==CrewProposalVersion)
            throw new InvalidDataException("A joint proposal needs a matching format.");
        var past=joint ? meetings.Where(e=>e.Outcome!=null).ToLookup(e=>e.Outcome!.HistoryId) : null;
        bool readings=meetings.Any(e=>e.Team?.Recording?.Reading!=null);
        if(readings && version<GroupReadingVersion || !readings && version==GroupReadingVersion)
            throw new InvalidDataException("A reading has the wrong save version.");
        var usedEditions=new List<(GroupReading Piece,int Filed,bool Paid)>();
        var aidShifts=new HashSet<(CharacterId,EventId)>();
        bool followed=meetings.Any(e=>e.Team?.Jobs?.Any(j=>j?.FollowUp!=null)==true);
        if(followed && version<AidReturnVersion || !followed && version==AidReturnVersion)
            throw new InvalidDataException("A follow-up shift needs a matching format.");
        bool cameraOnly=meetings.Any(e=>e.Team?.Jobs?.Any(j=>j?.CameraOnly!=null)==true);
        if(cameraOnly && version<CameraOnlyVersion || !cameraOnly && version==CameraOnlyVersion)
            throw new InvalidDataException("A camera agreement has the wrong save version.");
        bool printed=meetings.Any(e=>e.Team?.Jobs?.Any(j=>j?.Supplement!=null)==true);
        if(printed && version<SeasonSheetVersion || !printed && version==SeasonSheetVersion)
            throw new InvalidDataException("A club calendar supplement needs a matching format.");
        var sheets = new HashSet<(OrganizationId,SeasonSheet)>();
        var calendar = printed ? world.Fixtures.ToDictionary(m => m.Id) : null;
        int ballots=world.History.Count(h=>h.Type is RecordingMotion.Minutes or RecordingMotion.Closed);
        int invoices=world.Transactions.Count(t=>t.Category==RecordingMotion.Order);
        bool hasVotes=meetings.Any(e=>e.Team!.Recording!=null);
        if (hasVotes && version<RecordingVoteVersion ||
            !hasVotes && (version==RecordingVoteVersion || ballots!=0 || invoices!=0))
            throw new InvalidDataException("A story recording lost its supplies motion.");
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
            if (paper.Type is RecordingMotion.Minutes or RecordingMotion.Closed) ballots--;
            else minutes--;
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
                if(job.FollowUp is {} follow &&
                   (e.Kind!=CommunityEventKind.Charity || follow.Split && job.Task!=CrewTask.Table ||
                    !aidShifts.Add((job.Worker,follow.Ballot)) || At(follow.Ballot)>=At(follow.Evening) ||
                    At(follow.Evening)>=signed ||
                    AidReturn.From(world,e.OrganizationId,team.Lead,job.Worker,job.Accepted,e.EventDate)!=follow))
                    throw new InvalidDataException("A follow-up shift lost its vote or used the same promise twice.");
                if(job.CameraOnly is {} policy &&
                   (job.Task!=CrewTask.Camera || e.Kind!=CommunityEventKind.Culture || job.Worker==team.Lead ||
                    world.DecisionBefore(e.OrganizationId,world.History[signed].Id) is not
                        {SettledOn:{} settledDay, SettledHistoryId:{} ruling} || ruling!=policy ||
                    settledDay>job.Accepted || e.EventDate.DayNumber-settledDay.DayNumber>90))
                    throw new InvalidDataException("The photography agreement lost the original decision.");
                if(job.Supplement is { } sheet &&
                    (job.Task!=CrewTask.Artwork || e.Kind!=CommunityEventKind.Culture || team.Jobs.Length!=2 ||
                     team.Jobs.Any(j=>j.Accepted!=e.ScheduledOn || j.Appeal!=null) ||
                     !sheets.Add((e.OrganizationId,sheet)) ||
                     sheet.Source is { } origin && At(origin)>=At(e.SchedulingHistoryId) ||
                     !SeasonSheet.Available(world,e.OrganizationId,e.ScheduledOn,e.EventDate,calendar).Contains(sheet) ||
                     e.Outcome is {Result:CommunityEventResult.Completed} evening &&
                        evening.Impact<team.Extra(evening.Participants)))
                    throw new InvalidDataException("The calendar pages need the original fixture window and print order.");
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
            if(team.Recording is not {} vote) continue;
            if(team.Jobs.Length!=2 || e.Kind!=CommunityEventKind.Culture || team.Lead!=vote.Chair ||
               vote.On>=e.EventDate || vote.On>world.CurrentDate || team.Jobs.Any(j=>j.Accepted>vote.On) ||
               !Enum.IsDefined(vote.Rule) || vote.Roll is not {Length:>=2} ||
               vote.Roll.Any(v=>v==null || !Enum.IsDefined(v.Vote) || !world.Characters.ContainsKey(v.Person)) ||
               !vote.Roll.Select(v=>v.Person).SequenceEqual(vote.Roll.Select(v=>v.Person).Distinct().OrderBy(id=>id.Value)) ||
               !vote.Roll.Any(v=>v.Person==vote.Delegate) ||
               (vote.Result()==RecordingResult.Carried)!=vote.Payment.HasValue)
                throw new InvalidDataException("Invalid recording electorate or result.");
            if(vote.Rule==RecordingRule.Trust)
            {
                if(world.ClubTrust is not {Ruling.Decision:TrustDecision.Seated} trust ||
                   trust.Founder!=e.OrganizationId || vote.Seat!=trust.Ruling.Record ||
                   trust.Delegate!=vote.Delegate || trust.Hearing()>vote.On ||
                   !vote.Roll.Select(v=>v.Person).SequenceEqual(trust.Members().OrderBy(id=>id.Value)))
                    throw new InvalidDataException("No cooperative mandate for this project.");
            }
            else if(vote.Seat!=null || vote.Delegate!=team.Lead ||
                    vote.Rule==RecordingRule.Circle &&
                    !vote.Roll.Select(v=>v.Person).ToHashSet().SetEquals(team.Jobs.Select(j=>j.Worker).Append(team.Lead)))
                throw new InvalidDataException("Invalid signatories for stand interviews.");
            int filed=Check(vote.Paper(e,false),e.OrganizationId);
            if(vote.Reading is {} reading)
            {
                if(vote.Both || At(reading.Earlier)>=At(reading.Later) || At(reading.Later)>=filed ||
                    !vote.Roll.Any(v=>v.Person==reading.Witness && v.Vote==RecordingVoice.Support) ||
                    !GroupReading.Options(world,e.OrganizationId,vote.On,[reading.Witness]).Contains(reading))
                    throw new InvalidDataException("A reading needs a willing witness with the two recorded dates.");
                usedEditions.Add((reading,filed,vote.Payment!=null));
            }
            if(vote.Archive!=null && vote.Aid!=null && vote.Archive.Overlaps(vote.Aid))
                throw new InvalidDataException("One person cannot sponsor both proposals.");
            foreach(var pair in new[]{vote.Aid,vote.Archive})
            {
                if(pair==null) continue;
                bool relief=pair==vote.Aid;
                var stance=relief && vote.Both ? RecordingVoice.KeepFunds : RecordingVoice.Support;
                if(pair.Work!=(relief ? CommunityEventKind.Charity : CommunityEventKind.Culture) ||
                   past![pair.Earlier].ToArray() is not [var priorShift] || past[pair.Later].ToArray() is not [var laterShift] ||
                   At(pair.Later)>=filed || At(pair.Earlier)>=At(pair.Later) ||
                   !pair.Proven(e.OrganizationId,vote.On,priorShift,laterShift) ||
                   vote.Roll.Count(v=>pair.Includes(v.Person) && v.Vote==stance)!=2)
                    throw new InvalidDataException("A proposal must come from two previous joint shifts.");
            }
            if(filed<=after || e.Outcome is {} outcome && filed>=At(outcome.HistoryId))
                throw new InvalidDataException("The recording vote must follow both assignments and precede delivery.");
            if(vote.Payment is {} payment)
            {
                if(payment==Guid.Empty || !charges.Add(payment) || index.Transactions[payment] is not [var supplies] ||
                   supplies!=vote.Invoice(e.OrganizationId)) throw new InvalidDataException("Incorrect recording costs.");
                invoices--;
                if(e.Outcome is {} report)
                {
                    if(Check(vote.Paper(e,true),e.OrganizationId)<=At(report.HistoryId) ||
                       report.Result==CommunityEventResult.Completed &&
                       report.Impact<team.Extra(report.Participants)+vote.AddedStories(team,report.Participants))
                        throw new InvalidDataException("Invalid stand interview delivery.");
                }
            }
        }
        if(ballots!=0 || invoices!=0) throw new InvalidDataException("Orphan interview minutes or supplies.");
        if(version==DivisionAppealVersion && calls.Count==0) throw new InvalidDataException("No division appeal.");
        var taken=new HashSet<EventId>();
        foreach(var entry in usedEditions.OrderBy(x=>x.Filed))
        {
            if(taken.Contains(entry.Piece.Later)) throw new InvalidDataException("Two editions used the same recent source.");
            if(entry.Paid) taken.Add(entry.Piece.Later);
        }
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
