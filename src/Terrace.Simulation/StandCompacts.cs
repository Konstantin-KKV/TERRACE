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
        if(request is not (StandMotion.Archive or StandMotion.Volunteers) || CompactEvening(id) is not { } meeting ||
            _world.CurrentDate.DayNumber-meeting.EventDate.DayNumber<14 || _world.IsDissolved(id)) return null;
        var group=GetOrganization(id);
        if(request==StandMotion.Volunteers && (group.LeaderId==null || group.LeadershipConfidence<40 ||
            group.Cash<60 || !meeting.Outcome!.Participants.All(person=>
                group.Members.TryGetValue(person,out var current) && WorldState.IsCurrentMember(current)))) return null;
        return _world.Compact(id)!.Review(meeting,_world.CurrentDate,request,_world.ThirdWitness(id,_world.CurrentDate));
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
            if(IsPlayerControlled(id) || _world.IsDissolved(id) || !_world.CollectivePaused(id)) continue;
            if(CompactEvening(id) is { } session)
            {
                if(today.DayNumber-session.EventDate.DayNumber<21) continue;
                var entry=PreviewStandReview(id,StandMotion.Volunteers) ?? PreviewStandReview(id,StandMotion.Archive);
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
