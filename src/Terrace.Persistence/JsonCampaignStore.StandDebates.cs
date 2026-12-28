using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadStandDebates(CampaignSnapshot snapshot, WorldState world)
    {
        var papers=world.History.Where(h=>h.Type is DebateEntry.Kind or DebateEntry.Depot).Select(h=>h.Id).ToHashSet();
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
            if (snapshot.FormatVersion<StandDebateVersion || d==null || d.Entries is not {Count:>=1 and <=4} ||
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
    }

    private static bool DebateTransition(WorldState w,StandDebate debate,DebateEntry? prior,DebateEntry entry,
        DateOnly meeting,HashSet<CommunityEventId> used)
    {
        var people=entry.People;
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
            if (prior.Reply==StandReply.Mediate)
                return people.All(prior.People.Contains) &&
                    entry.Reply==(people.Count==2 ? StandReply.Reconciled : StandReply.NoMandate);
            var result=w.CommunityEvents.FirstOrDefault(e=>e.Id==entry.Cup)?.Outcome;
            return prior.Reply is StandReply.Sport or StandReply.Drive && result!=null && result.Participants.SequenceEqual(people) &&
                people.SequenceEqual(prior.People.Where(people.Contains)) &&
                entry.Reply==StandDebate.EventReply(prior.Reply,result.Result);
        }
        if (entry.Reply==StandReply.Withdraw)
            return plain && closed && people.Count<=2 &&
                prior.Reply is StandReply.Accept or StandReply.Postpone or StandReply.Mediate;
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
