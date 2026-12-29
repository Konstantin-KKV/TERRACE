using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public CommunityEvent? CompactEvening(OrganizationId id)
    {
        if(_world.Compact(id) is not { } last || last.Permits()) return null;
        return _world.CommunityEvents.Where(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture &&
            e.EventDate>last.On && e.Outcome?.Result==CommunityEventResult.Completed &&
            _world.CurrentDate.DayNumber-e.EventDate.DayNumber<=42).MinBy(e=>e.EventDate);
    }

    public StandMinute? PreviewStandReview(OrganizationId id,StandMotion request)
    {
        if(request is not (StandMotion.Archive or StandMotion.Volunteers or StandMotion.JointCall) || CompactEvening(id) is not { } meeting ||
            _world.CurrentDate.DayNumber-meeting.EventDate.DayNumber<14 || _world.IsDissolved(id)) return null;
        var group=GetOrganization(id);
        if(request!=StandMotion.Archive && (group.LeaderId==null || group.LeadershipConfidence<40 ||
            group.Cash<60 || !VotingMembers(group).ToHashSet().IsSupersetOf(meeting.Outcome!.Participants))) return null;
        var prior=_world.Compact(id)!;
        bool restricted=_world.ThirdWitness(id,_world.CurrentDate);
        if(request!=StandMotion.JointCall) return prior.Review(meeting,_world.CurrentDate,request,restricted,_world.StandBallotFor(meeting.Id));
        var offer=prior.ReviewWithPair(_world,meeting,_world.CurrentDate,restricted);
        if (offer?.Pair is not { } pair || _world.Career?.CharacterId==pair.Volunteer ||
            _world.Career?.CharacterId==pair.Founder) return null;
        // A shared table does not override a personal refusal.
        return _world.Relationships.Any(t=>t.Trust<0 &&
            (t.From==pair.Volunteer && t.To==pair.Founder || t.To==pair.Volunteer && t.From==pair.Founder))
            ? null : offer;
    }

    public StandMinute ReviewStand(OrganizationId id,StandMotion request)
    {
        if(!IsPlayerControlled(id) || PreviewStandReview(id,request) is not { } entry)
            throw new InvalidOperationException("The council cannot consider this motion today.");
        _world.FileMinute(entry);
        return entry;
    }

    // Use the ordinary community calendar, room, participants, receipts and private funds.
    public CommunityEventPreview? NextStandEvening(OrganizationId id)
    {
        if(!_world.CollectivePaused(id) || _world.IsDissolved(id) || CompactEvening(id)!=null ||
            _world.CommunityEvents.Any(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture && e.Outcome==null))
            return null;
        var group=GetOrganization(id);
        for(int lead=2;lead<=CommunityEventCatalog.MaximumPlanningDays &&
            _world.CurrentDate.DayNumber<=DateOnly.MaxValue.DayNumber-lead;lead++)
        {
            var date=_world.CurrentDate.AddDays(lead);
            // Suggest an eligible second issue. The ordinary community scheduler
            // still accepts any valid local date, including an earlier gathering.
            if(id==ArchiveLetter.Home.Group && _world.ArchiveLetters is [{On:var first}] &&
                date.DayNumber-first.DayNumber<7) continue;
            if(CommunityCalendarReason(group,CommunityEventKind.Culture,date,2)!=null) continue;
            return PreviewCommunityEvent(id,CommunityEventKind.Culture,CommunityEventScale.Local,date);
        }
        return null;
    }

    private void ConveneStandCouncils(DateOnly today)
    {
        if(!_autonomousCommunityEvents || _world.StandMinutes.Count==0 || today.DayOfWeek!=DayOfWeek.Wednesday) return;
        foreach(var charter in StandCompact.Charters.Values)
        {
            var id=charter.Group;
            if (IsPlayerControlled(id) || _world.IsDissolved(id)) continue;
            if (!_world.CollectivePaused(id))
            {
                if (today.Day <= 7 && _world.Compact(id) is { Source:not null } &&
                    PersonalGroupRetirement(GetOrganization(id)) && PreviewVolunteerEvening(id) is { } offer)
                    BookVolunteerEvening(offer);
                continue;
            }
            if(CompactEvening(id) is { } session)
            {
                if(today.DayNumber-session.EventDate.DayNumber<21) continue;
                var entry=PreviewStandReview(id,StandMotion.JointCall) ??
                    PreviewStandReview(id,StandMotion.Volunteers) ?? PreviewStandReview(id,StandMotion.Archive);
                if(entry!=null) _world.FileMinute(entry);
                continue;
            }
            // Two invitations per season at most. A divided room can remain divided.
            if(today.Day>14 || today.Month is not (5 or 7 or 10) ||
                _world.CommunityEvents.Count(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture &&
                    e.ScheduledOn.Year==today.Year)>=2) continue;
            var group=GetOrganization(id);
            if(group.LeaderId==null || group.Cash<95 || group.LeadershipConfidence<40 ||
                NextStandEvening(id) is not { ExpectedParticipants: >=2 } preview) continue;
            var funds=new CommunityFundingOption(null,"Ordinary cash",null);
            var paid=CommunityPreviewFor(group,preview.Template,CommunityEventScale.Local,preview.Date,[funds]);
            if(group.Cash-paid.Cost>=60 && paid.ExpectedParticipants>=paid.Required)
                WriteCommunityEvent(group,CommunityEventScale.Local,paid,funds,null);
        }
    }
}
