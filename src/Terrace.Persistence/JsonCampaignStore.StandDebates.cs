using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadStandDebates(CampaignSnapshot snapshot, WorldState world)
    {
        bool moved=snapshot.StandDebates?.Any(d=>d?.Entries?.Any(entry=>entry?.Reply==StandReply.MoveReview)==true)==true;
        if (moved && snapshot.FormatVersion<MovedReviewVersion || !moved && snapshot.FormatVersion==MovedReviewVersion)
            throw new InvalidDataException("A moved delegate review has the wrong save version.");
        bool named=snapshot.StandDebates?.Any(d=>d?.Entries?.Any(entry=>entry?.NamedOnly==true)==true)==true;
        if(named && snapshot.FormatVersion<NamedEditorsVersion || !named && snapshot.FormatVersion==NamedEditorsVersion)
            throw new InvalidDataException("A named commission has the wrong save version.");
        var papers=world.History.Where(h=>h.Type is DebateEntry.Kind or DebateEntry.Depot).Select(h=>h.Id).ToHashSet();
        if (snapshot.StandDebates is not {Count:>0} && (snapshot.FormatVersion==CupRulingVersion ||
            world.History.Any(h=>h.Type is CupRuling.Issued or CupRuling.Restored or CupRuling.Elapsed)))
            throw new InvalidDataException("A cup ruling needs its programme agreement.");
        if (snapshot.StandDebates is not {Count:>0} cases)
        {
            if (papers.Count>0 || snapshot.FormatVersion is StandDebateVersion or JointDriveVersion or RivalColumnVersion)
                throw new InvalidDataException("A programme debate is missing.");
            return;
        }
        var index=IndexFor(world);
        var meetings=new HashSet<EventId>();
        var cups=new HashSet<CommunityEventId>();
        bool drive=false;
        foreach (var d in cases)
        {
            if (snapshot.FormatVersion<StandDebateVersion || d==null || d.Entries is not {Count:>=1 and <=5} ||
                (d.Column==null ? !StandDebate.Pair(world,d.Owner,d.Other) : !RivalColumn.Pair(world,d.Owner,d.Other)) || !meetings.Add(d.Meeting) ||
                index.History[d.Meeting].Count()!=1 ||
                !StandDebate.MeetingProof(world,index.History[d.Meeting].Single(),d.Owner,d.Other))
                throw new InvalidDataException("The byline dispute needs its own paid meeting.");
            var meeting=index.History[d.Meeting].Single();
            if (d.Column!=null && (snapshot.FormatVersion<RivalColumnVersion ||
                RivalColumn.Read(world,d.Owner,d.Other,meeting.Date)!=d.Column))
                throw new InvalidDataException("The clubs need a dated result and an actual visit before their meeting.");
            var prior=world.ProgrammeBetween(d.Owner,d.Other);
            DebateEntry? before=null;
            foreach (var e in d.Entries)
            {
                if (e==null || !Enum.IsDefined(e.Reply) || e.Record.Value==Guid.Empty || !papers.Remove(e.Record) ||
                    e.On>world.CurrentDate || e.On<meeting.Date || e.People==null ||
                    e.People.Distinct().Count()!=e.People.Count || e.People.Any(p=>
                        !StandDebate.Reporter(world,p,world.Organizations[d.Owner].ClubId) &&
                        !StandDebate.Reporter(world,p,world.Organizations[d.Other].ClubId)) ||
                    index.History[e.Record].Count()!=1)
                    throw new InvalidDataException("Missing or repeated debate entry.");
                var record=index.History[e.Record].Single();
                if (record.Type!=e.RecordKind() || record.Provenance!=DataProvenance.Simulated || record.Date!=e.On || record.Description!=e.Caption() ||
                    record.RestrictedTo is not {Count:2} readers || !readers.SequenceEqual([d.Owner,d.Other]) ||
                    !record.RelatedEntityIds.SequenceEqual(e.References(d,before?.Record??d.Meeting)) ||
                    !DebateTransition(world,d,before,e,meeting.Date,cups) ||
                    before==null && prior!=null && (prior.Latest().Due!=null || prior.Latest().On>=meeting.Date ||
                        prior.Latest().On.Year>=e.On.Year))
                    throw new InvalidDataException("An invalid reply, audience or programme source was recorded.");
                if (e.Reply==StandReply.Drive) drive=true;
                before=e;
            }
            if (d.Latest().Due<=world.CurrentDate)
                throw new InvalidDataException("The question is overdue without a result.");
            world.StandDebates.Add(d);
        }
        if (snapshot.FormatVersion==RivalColumnVersion && world.StandDebates.All(d=>d.Column==null))
            throw new InvalidDataException("Missing the match connected to a club debate.");
        if (drive && snapshot.FormatVersion<JointDriveVersion || !drive && snapshot.FormatVersion==JointDriveVersion)
            throw new InvalidDataException("A joint depot shift needs its booking and named volunteers.");
        if (papers.Count!=0) throw new InvalidDataException("An orphaned programme reply was found.");
        CheckCupRulings(snapshot,world);
    }

    private static void CheckCupRulings(CampaignSnapshot snapshot,WorldState w)
    {
        if (snapshot.FormatVersion==CupRulingVersion && !w.StandDebates.Exists(d=>d.Ruling!=null))
            throw new InvalidDataException("A cup decision is missing.");
        var papers=w.History.Where(h=>h.Type is CupRuling.Issued or CupRuling.Restored or CupRuling.Elapsed).ToDictionary(h=>h.Id);
        if (papers.Count==0 && !w.StandDebates.Exists(d=>d.Ruling!=null)) return;
        var positions=w.History.Select((h,i)=>(h.Id,i)).ToDictionary(x=>x.Id,x=>x.i);
        bool Minute(EventId id,string kind,string text,DateOnly date,OrganizationId a,OrganizationId b,Guid[] refs) =>
            papers.Remove(id,out var h) && h.Date==date && date<=w.CurrentDate && h.Provenance==DataProvenance.Simulated &&
            h.Type==kind && h.Description==text && h.RestrictedTo!=null && h.RestrictedTo.SequenceEqual([a,b]) &&
            h.RelatedEntityIds.SequenceEqual(refs);
        foreach (var d in w.StandDebates)
        {
            if (d.Ruling is not { } hold) continue;
            if (snapshot.FormatVersion<CupRulingVersion || hold.On!=d.Latest().On ||
                DateOnly.MaxValue.DayNumber-hold.On.DayNumber<28 ||
                CupRuling.Clash(w,d) is not { } clash || clash.Id!=hold.Conflict ||
                !Minute(hold.Notice,CupRuling.Issued,hold.Caption(),hold.On,d.Owner,d.Other,CupRuling.Sources(d,clash.Id)) ||
                positions[hold.Notice]<=positions[d.Latest().Record] ||
                positions[clash.Outcome!.HistoryId]>=positions[hold.Notice])
                throw new InvalidDataException("The guest side needs two conflicting paid rosters.");
            int end=int.MaxValue;
            if (hold.Return is { } result)
            {
                if (!Minute(result.Record,result.Kind(),result.Caption(),result.On,d.Other,d.Owner,result.Sources(d)) ||
                    positions[result.Record]<=positions[hold.Notice])
                    throw new InvalidDataException("The return to the cup register lacks a matching decision.");
                end=positions[result.Record];
                if (result.Evidence is { } proof)
                {
                    if (result.On<hold.ReviewOn() || result.On>=hold.Ends() ||
                        w.History.Find(h=>h.Id==proof.Meeting) is not { } meeting || meeting.Date>result.On ||
                        !StandDebate.MeetingProof(w,meeting,d.Other,d.Owner) || positions[meeting.Id]>=end ||
                        w.CommunityEvents.Find(e=>e.Id==proof.Shift) is not { } shift ||
                        !hold.Service(d,shift,meeting.Date) || positions[shift.Outcome!.HistoryId]>=positions[meeting.Id] ||
                        positions[shift.SchedulingHistoryId]<=positions[hold.Notice])
                        throw new InvalidDataException("The review needs a staffed shift and a later return meeting.");
                }
                else if (result.On!=hold.Ends()) throw new InvalidDataException("Incorrect cup expiry.");
            }
            else if (w.CurrentDate>=hold.Ends()) throw new InvalidDataException("Unresolved cup suspension.");
            bool During(EventId id) => positions[id]>positions[hold.Notice] && positions[id]<end;
            if (w.CommunityEvents.Any(e=>e.OrganizationId==d.Other && e.Kind==CommunityEventKind.Tournament && During(e.SchedulingHistoryId)) ||
                w.StandDebates.Any(other=>other.Other==d.Other && other.Entries.Any(e=>e.Reply==StandReply.Sport && During(e.Record))))
                throw new InvalidDataException("A new cup entry contradicts an active restriction.");
        }
        if (papers.Count!=0) throw new InvalidDataException("A cup decision has no source.");
    }

    private static bool DebateTransition(WorldState w,StandDebate debate,DebateEntry? prior,DebateEntry entry,
        DateOnly meeting,HashSet<CommunityEventId> used)
    {
        var people=entry.People;
        if(entry.NamedOnly)
        {
            if(entry.Reply!=StandReply.Accept || debate.Column==null || people.Count!=2) return false;
            for(int i=0;i<2;++i)
            {
                var side=i==0 ? debate.Owner : debate.Other;
                if(!w.MatchdayPlans.Any(p=>p.FixtureId==entry.Match && p.OrganizationId==side &&
                    p.Cancellation==null && p.Outcome?.Attendees.Contains(people[i])==true)) return false;
            }
        }
        bool plain=entry.Match==null && entry.Cup==null;
        bool closed=entry.Due==null;
        int? days=entry.Due?.DayNumber-entry.On.DayNumber;
        if (debate.Column!=null && (prior==null || prior.Waiting()) && people.Count is 2 or 4)
        {
            // Alternating crews are not interchangeable. The first half
            // sign for the host, the second for the other club.
            for (int i=0;i<people.Count;i++)
            {
                var club=w.Organizations[i<people.Count/2 ? debate.Owner : debate.Other].ClubId;
                if (!StandDebate.Reporter(w,people[i],club) || w.Characters[people[i]].Age(entry.On)<18) return false;
            }
        }
        if (prior==null) return entry.Reply==StandReply.Invite && people.Count==2 && plain &&
            entry.On.DayNumber-meeting.DayNumber<14 && days==7;
        if (prior.Due is not { } end || entry.On<prior.On || entry.On>end) return false;
        if (entry.On==end)
        {
            if (!closed || prior.Match!=entry.Match || prior.Cup!=entry.Cup) return false;
            if (prior.Waiting()) return entry.Reply==StandReply.Expired && people.Count==0;
            if (prior.Reply==StandReply.Accept)
            {
                var outcome=debate.Reports(w,prior.Match!.Value);
                return outcome.Reply==entry.Reply && people.SequenceEqual(outcome.Witnesses);
            }
            if (prior.Reviewing())
                return (prior.Reply==StandReply.Mediate ? people.All(prior.People.Contains) : people.SequenceEqual(prior.People.Where(people.Contains))) &&
                    entry.Reply==(people.Count==2 ? StandReply.Reconciled : StandReply.NoMandate);
            var result=w.CommunityEvents.FirstOrDefault(e=>e.Id==entry.Cup)?.Outcome;
            return prior.Reply is StandReply.Sport or StandReply.Drive && result!=null && result.Participants.SequenceEqual(people) &&
                people.SequenceEqual(prior.People.Where(people.Contains)) &&
                entry.Reply==StandDebate.EventReply(prior.Reply,result.Result);
        }
        if (entry.Reply==StandReply.MoveReview)
            return plain && prior.Reply==StandReply.Mediate && prior.ReviewClash(w,debate.Owner,entry.On)!=null &&
                entry.Due?.DayNumber==end.DayNumber+7 && people.SequenceEqual(prior.People);
        if (entry.Reply==StandReply.Withdraw)
            return plain && closed && people.Count<=2 &&
                (prior.Reply is StandReply.Accept or StandReply.Postpone || prior.Reviewing());
        if (!prior.Waiting() || prior.Reply==StandReply.Postpone && entry.On==prior.On) return false;
        switch (entry.Reply)
        {
            case StandReply.Postpone:
                return prior.Reply==StandReply.Invite && plain && people.Count<=2 && entry.Due?.DayNumber==end.DayNumber+7;
            case StandReply.Decline:
            case StandReply.Refused:
                return closed && plain && people.Count<=2;
            case StandReply.Discuss:
                return closed && plain && people.Count==2;
            case StandReply.Mediate:
                return plain && days==7 && people.Count==2 &&
                    people.All(p=>w.Characters[p].Skills.Contains(CharacterSkill.CommunityWork));
            case StandReply.Accept:
                if (debate.Column is { } column)
                    return days==3 && people.Count==2 && entry.Cup==null && entry.Match==column.Fixture;
                return days is >=1 and <=35 && people.Count==2 && entry.Cup==null &&
                    w.Fixtures.Any(f=>f.Id==entry.Match && f.Date==entry.Due && f.HomeClubId==DepotPlacement.Club);
            case StandReply.Drive:
                return debate.Column==null && days is >=3 and <=30 && entry.Match==null && people.Count==4 &&
                    w.Characters[people[0]].Skills.Contains(CharacterSkill.CommunityWork) &&
                    w.Characters[people[2]].Skills.Contains(CharacterSkill.CommunityWork) &&
                    entry.Cup is { } drive && used.Add(drive) &&
                    w.CommunityEvents.Any(e=>e.Id==drive && e.OrganizationId==debate.Owner &&
                        e.Kind==CommunityEventKind.Charity && e.Scale==CommunityEventScale.Local && e.FundId==null &&
                        e.RequiredParticipants==3 && e.EventDate==entry.Due && e.ScheduledOn==entry.On &&
                        e.Cost==2*DepotPantry.Cost && w.Transactions.Any(t=>t.Id==e.TransactionId &&
                            t.Source==debate.Owner.Value.ToString() && t.Category=="Community event" && t.Amount==-e.Cost));
            case StandReply.Sport:
                return days is >=4 and <=30 && entry.Match==null && people.Count==4 &&
                    entry.Cup is { } cup && used.Add(cup) &&
                    w.CommunityEvents.Any(e=>e.Id==cup && e.OrganizationId==debate.Owner &&
                        e.Kind==CommunityEventKind.Tournament && e.Scale==CommunityEventScale.Local && e.FundId==null &&
                        e.RequiredParticipants==4 && e.EventDate==entry.Due && e.ScheduledOn==entry.On && e.Cost==65m);
            default:return false;
        }
    }
}
