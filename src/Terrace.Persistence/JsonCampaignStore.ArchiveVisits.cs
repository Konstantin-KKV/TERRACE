using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreArchiveVisits(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type is ArchiveVisit.Invite or ArchiveVisit.Decision or ArchiveVisit.Report).ToList();
        var payments=world.Transactions.Where(t=>t.Category==ArchiveVisit.Account).ToList();
        if(snapshot.ArchiveVisits is not {} visits)
        {
            if(papers.Count!=0 || payments.Count!=0 || snapshot.FormatVersion is ArchiveVisitVersion or ReturnExchangeVersion or ReadingSeasonVersion)
                throw new InvalidDataException("A reading visit is missing.");
            return;
        }
        if(snapshot.FormatVersion<ArchiveVisitVersion || visits.Count==0 ||
           world.ArchiveLetters is not [_,_,{Edition:LetterEdition.Reply} reply] ||
           world.OverseasRoom() is not {} branch)
            throw new InvalidDataException("An exchange needs a reply from Berlin.");
        var copy=reply.Paper(world.CommunityEvents.Single(e=>e.Id==reply.Source));
        if (snapshot.FormatVersion==ReturnExchangeVersion && !visits.Any(v=>v?.EarlierVisit!=null))
            throw new InvalidDataException("A short-notice invitation has lost its source.");
        if (snapshot.FormatVersion==ReadingSeasonVersion && !visits.Any(v=>v?.Answer?.Concession!=null))
            throw new InvalidDataException("A seasonal reading fare has lost both receipts.");
        var last=0;
        EventId? lastShared=null;
        foreach(var v in visits)
        {
            if(v==null || v.Room!=branch.BranchOrganizationId || v.Reply!=copy.Id ||
               v.Invited<reply.On || v.Invited>world.CurrentDate || v.Invited.Year<=last ||
               (v.EarlierVisit==null ? v.Day.DayNumber-v.Invited.DayNumber is <ArchiveVisit.Notice or >30 :
                   snapshot.FormatVersion<ReturnExchangeVersion || v.EarlierVisit!=lastShared ||
                   !ArchiveVisit.CanRecall(world.ArchiveVisits.LastOrDefault(),v.Room,v.Invited) ||
                   v.Day.DayNumber-v.Invited.DayNumber is <ArchiveVisit.ShortNotice or >=ArchiveVisit.Notice) ||
               v.Day==DateOnly.MaxValue ||
               world.CommunityEvents.Where(e=>e.Id==v.Night).ToArray() is not
                   [{Kind:CommunityEventKind.Culture,Scale:CommunityEventScale.Local,FundId:null,Cost:35m} night] ||
               night.OrganizationId!=ArchiveVisit.Host || night.ScheduledOn!=v.Invited || night.EventDate!=v.Day ||
               world.Transactions.Count(t=>t.Id==night.TransactionId && t.Amount==-night.Cost && t.Category=="Community event" &&
                   t.Source==ArchiveVisit.Host.Value.ToString() && t.Date==v.Invited && t.Destination==night.Name)!=1 ||
               (v.Result==null)!=(night.Outcome==null) || (v.Day<=world.CurrentDate)!=(night.Outcome!=null))
                throw new InvalidDataException("Invalid host evening, invitation or date.");
            void Require(string type)
            {
                var expected=v.Paper(night,type);
                if(papers.RemoveAll(h=>h.Id==expected.Id && h.Date==expected.Date && h.Type==type &&
                    h.Description==expected.Description && h.Provenance==expected.Provenance &&
                    h.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) &&
                    h.RestrictedTo?.SequenceEqual(expected.RestrictedTo!)==true)!=1)
                    throw new InvalidDataException("The private exchange has lost its receipt.");
            }
            Require(ArchiveVisit.Invite);
            if(v.Answer is {} answer)
            {
                if(answer.Concession is {} proof && (snapshot.FormatVersion<ReadingSeasonVersion ||
                   answer.Payment==null || world.ReadingConcession(v,answer.On)!=proof))
                    throw new InvalidDataException("Reading fare requires a shared visit and a paid return meeting in Berlin.");
                if(answer.On<v.Invited || answer.On>world.CurrentDate ||
                   v.Day.DayNumber-answer.On.DayNumber<ArchiveVisit.Deadline ||
                   answer.Payment!=null && (answer.Payment==Guid.Empty || payments.RemoveAll(t=>t==v.Fare())!=1 ||
                      world.CommunityEvents.Any(e=>e.OrganizationId==v.Room && v.Window(e.EventDate))))
                    throw new InvalidDataException("Invalid reading room fare or answer.");
                Require(ArchiveVisit.Decision);
            }
            if(v.Result is {} outcome)
            {
                var valid=night.Outcome!.Result!=CommunityEventResult.Completed ? outcome==VisitOutcome.NoQuorum :
                    v.Answer?.Payment==null ? outcome==VisitOutcome.HostOnly :
                    outcome==VisitOutcome.MissedJourney || outcome==VisitOutcome.Shared &&
                        night.Outcome.Participants.Contains(ArchiveLetter.Editor) &&
                        ArchiveVisit.Visitors.All(id=>world.Relationships.Any(t=>t.From==id &&
                            t.To==ArchiveLetter.Editor && t.IsKnown));
                if(!valid) throw new InvalidDataException("Invalid international gathering outcome.");
                Require(ArchiveVisit.Report);
            }
            lastShared = v.Result==VisitOutcome.Shared ? v.Paper(night,ArchiveVisit.Report).Id : null;
            world.ArchiveVisits.Add(v);
            last=v.Day.Year;
        }
        if(papers.Count!=0 || payments.Count!=0) throw new InvalidDataException("Unlinked reading room expense or report.");
    }
}
