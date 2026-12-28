using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateMeetingResponses(WorldState world,int version)
    {
        bool any=false;
        for(var i=0;i<world.History.Count;i++)
        {
            var h=world.History[i];
            var marked=h.Type=="OpenMeetingHeld" && h.Description.EndsWith(MeetingResponse.Marker,StringComparison.Ordinal);
            if(!marked && h.Response==null) continue;
            if(version<MeetingResponseVersion || !marked || h.Response==null || h.RelatedEntityIds.Count!=3)
                throw new InvalidDataException("A meeting response requires its public record.");
            var host=new OrganizationId(h.RelatedEntityIds.First());
            var guest=new OrganizationId(h.RelatedEntityIds.ElementAt(1));
            if(!StandDebate.MeetingProof(world,h,host,guest) ||
                h.Response!=MeetingResponse.Read(world,host,guest,h.Date,i))
                throw new InvalidDataException("Invalid audience or result for the return meeting.");
            any=true;
        }
        if(!any && version==MeetingResponseVersion) throw new InvalidDataException("The audience record is missing.");
    }

    private static void ValidateDeskReturn(WorldState world,int version)
    {
        var papers=world.History.Where(h=>h.Type==DeskReturn.Evidence).ToArray();
        if(world.Opening is not {Kind:OpeningKind.Pause} start)
        {
            if(version==DeskReturnVersion || papers.Length!=0 || world.StandDebates.Any(d=>d.ReturnDesk!=null))
                throw new InvalidDataException("A trip review needs its handover.");
            return;
        }
        if(version<DeskReturnVersion || start.Day!=StandCompact.Epoch || world.PauseCase() is not {} debate ||
            world.StandDebates.Any(d=>d!=debate && d.ReturnDesk!=null) || debate.Entries[0].On!=start.Day ||
            world.Fixtures.FirstOrDefault(e=>e.Kind==FootballFixtureKind.Club && e.Date==start.Day.AddDays(23) &&
                e.AwayClubId==start.Club) is not {} trip ||
            !world.MatchdayPlans.Any(p=>p.FixtureId==trip.Id && p.OrganizationId==start.Group &&
                p.ConfirmedOn==start.Day && p.OptionId=="away-rail"))
            throw new InvalidDataException("A group pause needs the original invitation and train.");
        if(debate.ReturnDesk is not {} filed)
        {
            if(papers.Length!=0 || world.MatchdayPlans.Any(p=>p.FixtureId==trip.Id &&
                p.OrganizationId==start.Group && p.Outcome?.Attendees.Contains(start.Recorder)==true))
                throw new InvalidDataException("The traveller sat out the group trip.");
            return;
        }
        int At(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        var reply=debate.Latest();
        var proof=filed.Paper(start.Group);
        var pending=world.LeadershipDecisions.Where(l=>l.OrganizationId==start.Group &&
            At(l.OpenedHistoryId)<At(proof.Id)).ToList();
        if(pending.Any(l=>l.Outcome==null || At(l.Outcome.HistoryId)>=At(proof.Id)))
            throw new InvalidDataException("A trip review cannot bind a pending election.");
        var office=pending.MaxBy(l=>At(l.Outcome!.HistoryId))?.Outcome?.LeaderId ?? start.Recorder;
        if(papers is not [var record] || record.Id!=proof.Id || record.Date!=proof.Date ||
            record.Provenance!=proof.Provenance || record.Description!=proof.Description ||
            record.RestrictedTo is not {Count:1} || !record.RestrictedTo.Contains(start.Group) ||
            !record.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) ||
            filed.Filed>world.CurrentDate || filed.Filed>start.Day.AddDays(16) || filed.Filed<reply.On ||
            filed.Away!=trip.Id || filed.Opening!=start.Paper().Id || filed.Returning!=start.Recorder ||
            filed.Signer!=office || !world.Characters.ContainsKey(filed.Signer) || filed.Reply!=reply.Record || !DeskReturn.Closed(reply.Reply) ||
            At(reply.Record)>=At(record.Id) || At(filed.Service)>=At(record.Id) ||
            !world.MatchdayPlans.Any(p=>p.FixtureId==trip.Id && p.OrganizationId==start.Group &&
                p.ConfirmationHistoryId==filed.Booking && At(filed.Booking)<At(record.Id) &&
                (p.Cancellation is not {} cancelled || At(cancelled.HistoryId)>At(record.Id))) ||
            world.CommunityEvents.Find(e=>e.Outcome?.HistoryId==filed.Service) is not {} work ||
            !DeskReturn.Worked(work,start,reply,filed.Filed) ||
            work.Id!=reply.Cup && At(work.SchedulingHistoryId)<=At(reply.Record))
            throw new InvalidDataException("Invalid group trip review or return shift.");
    }

    private static void ValidateOpening(WorldState world,int version)
    {
        ValidateDeskReturn(world,version);
        var notices=world.History.Where(h=>h.Type==CampaignOpening.Filed).ToArray();
        if(world.Opening==null && notices.Length==0 && version!=OpeningVersion) return;
        if(version<OpeningVersion || world.Opening is not {} start || notices is not [var paper] ||
            !Enum.IsDefined(start.Kind) || start.Day>world.CurrentDate || start.Day<StandCompact.Epoch ||
            !world.Organizations.TryGetValue(start.Group,out var group) || group.ClubId!=start.Club ||
            !world.Characters.ContainsKey(start.Recorder) || start.Active<1 || start.Inactive<0 || start.Cash<0)
            throw new InvalidDataException("Invalid opening register.");
        var proof=start.Paper();
        if(paper.Id!=proof.Id || paper.Date!=start.Day || paper.Description!=proof.Description ||
            !paper.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) || paper.Provenance!=proof.Provenance ||
            paper.RestrictedTo is not {Count:1} || !paper.RestrictedTo.Contains(group.Id) ||
            IndexFor(world).History[proof.Id].Count!=1)
            throw new InvalidDataException("Opening figures or readers changed.");
        var records=world.History.TakeWhile(h=>h.Id!=paper.Id).ToArray();
        if(start.Source is {} source && !records.Any(h=>h.Id==source && h.Date<=start.Day))
            throw new InvalidDataException("Missing evidence before scenario handover.");
        bool valid=start.Kind switch
        {
            OpeningKind.Lock or OpeningKind.FirstSeason=>
                StandCompact.Charters.TryGetValue(start.Group,out var charter) &&
                charter.Slot==(start.Kind==OpeningKind.Lock ? 302 : 305) &&
                start.Source==charter.Opening().Evidence().Id && start.Day==StandCompact.Epoch,
            OpeningKind.Drummers=>start.Group.Value==Guid.Parse("20000000-0000-0001-0000-000000000003") &&
                start.Cash==64 && start.Active==3 && start.Source==null && start.Day==StandCompact.Epoch,
            OpeningKind.Berlin=>world.RegionalBranches.Any(b=>b.BranchOrganizationId==start.Group &&
                b.ParentId==ArchiveLetter.Home.Group && b.FoundingHistoryId==start.Source && b.FoundedOn==start.Day),
            OpeningKind.Pause=>start.Group.Value==Guid.Parse("20000000-0000-0000-0000-000000000001") &&
                start.Day==StandCompact.Epoch && start.Active==2 && start.Recorder.Value==Guid.Parse("30000000-0000-0000-0000-000000000001") &&
                world.PauseCase() is {} debate && debate.Owner==start.Group &&
                debate.Other.Value==Guid.Parse("20000000-0000-0000-0000-000000000002"),
            OpeningKind.NorthBank=>world.OldEnd is {} plan && plan.First.Group==start.Group && plan.Notice==start.Source,
            OpeningKind.Tidegate=>start.Group.Value==Guid.Parse("20000000-0000-0001-0000-000000000002") &&
                start.Active==20 && start.Inactive==12 && start.Source!=null && start.Day==StandCompact.Epoch &&
                records.Count(h=>h.Type=="MembershipChanged" && h.RelatedEntityIds.Contains(start.Group.Value) &&
                    RosterTransition.ReadBody(h.Description)?.Change.To==MembershipStatus.InactiveMember)==12,
            _=>false
        };
        if(!valid) throw new InvalidDataException("Opening conditions contradict the campaign record.");
    }
}
