using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityWorkmate(CityVisit Visit,EventId Reply,EventId Work);

public sealed partial class CampaignSimulator
{
    // One ordinary public programme later. The same person has to be in
    // today's crew. A stay is evidence of working together, not a reservation.
    private CityWorkmate? LastSharedShift(OrganizationId group,CityActivity activity,
        DateOnly day,string city)
    {
        if (activity is not (CityActivity.PrintTable or CityActivity.Training)
            || !CityVisit.Scheduled(activity,day) || _world.Career is not {IsPersonalMode:true, CityVisits:{} visits})
            return null;
        for (int i=visits.Count-1;i>=0;i--)
        {
            var visit=visits[i];
            int gap=day.DayNumber-visit.On.DayNumber;
            if (gap>7) break;
            if (gap!=7 || visit.Activity!=activity || visit.Group!=group || visit.City!=city) continue;
            if (CityReply(visit) is {Type:CityVisit.FollowUp,RelatedEntityIds.Count:4} answer)
                return new(visit,answer.Id,new EventId(answer.RelatedEntityIds.Last()));
        }
        return null;
    }

    private CityWorkmate? WorkmateInCrew(CitySession session)
    {
        var shift=LastSharedShift(session.Group,session.Activity,session.Day,session.City);
        if (shift==null || !session.Crew.Contains(shift.Visit.Host)) return null;
        return _world.Career!.Commitments.Any(c=>c.On==session.Day &&
            c.Kind==CareerCommitmentKind.MeetSupporter && c.Counterpart==shift.Visit.Host) ? null : shift;
    }

    public CityWorkmate? AvailableWorkmate(OrganizationId group,CityActivity activity,DateOnly day)
    {
        var session=PreviewCitySession(group,activity,day);
        if (session.Block != null || WorkmateInCrew(session) is not { } workmate) return null;
        return CanIntroduce(ActiveCareer(), GetOrganization(group), activity, day, workmate.Visit.Host) ? workmate : null;
    }

    public CityWorkmate? PreviousWorkWithHost(EventId attendance)
    {
        if (_world.Career is not {IsPersonalMode:true,CityVisits:{} visits} ||
            visits.FindLast(v=>v.Meeting==attendance) is not { } current) return null;
        var shift=LastSharedShift(current.Group,current.Activity,current.On,current.City);
        return shift?.Visit.Host==current.Host ? shift : null;
    }
}
