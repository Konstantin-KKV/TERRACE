namespace Terrace.Core;

/// <summary>Separate evidence for a specific proposed partnership. Never a single
/// influence score. Excludes undelivered work, the day of asking and future results.</summary>
public sealed record StandWork(int ActiveYears, int PaidDates, int Completed, int LargestCrew,
    int? BestQuality, int Partners, int Parcels, EventId? Reference, DateOnly? Performed,
    bool Shared, bool RecentSetback)
{
    public const string Flags = "coordinated-flags";
    public const int QualifyingQuality = 70;
    public const int Notice = 2;

    public static StandWork Before(WorldState world,OrganizationId organizer,OrganizationId guest,DateOnly date)
    {
        var years=new HashSet<int>();
        var partners=new HashSet<OrganizationId>();
        int bookings=0, completed=0, largest=0;
        int? quality=null;
        ChoreographyOutcome? example=null;
        bool shared=false, setback=false;
        foreach (var job in world.Choreographies)
        {
            if (job.OrganizationId!=organizer || job.Cost<=0 || job.Outcome is not {} result ||
                result.ResolvedOn>=date || job.Cancellation!=null) continue;
            bool delivered=result.Result==ChoreographyResult.Complete && result.OrganizerParticipants.Count>0;
            if (delivered) years.Add(result.ResolvedOn.Year);
            int elapsed=date.DayNumber-result.ResolvedOn.DayNumber;
            if (elapsed>365) continue;
            bookings++;
            if (!delivered)
            {
                if (elapsed<=90) setback=true;
                continue;
            }
            completed++;
            largest=Math.Max(largest,result.OrganizerParticipants.Count);
            if (result.Quality is {} q && job.Design!=null) quality=Math.Max(quality ?? 0,q);
            bool together=false;
            if (job.Partner is {} second && result.PartnerParticipants.Count>0)
            {
                partners.Add(second.OrganizationId);
                together=second.OrganizationId==guest;
            }
            // Evidence for flags: an original scored print, or a full display
            // witnessed from both sides of this exact partnership.
            if (!together && !(job.Design!=null && result.Quality>=QualifyingQuality)) continue;
            if (example!=null && (result.ResolvedOn<example.ResolvedOn ||
                result.ResolvedOn==example.ResolvedOn && result.HistoryId.Value.CompareTo(example.HistoryId.Value)>=0))
                continue;
            example=result;
            shared=together;
        }
        var parcels=world.CommunityEvents.Where(e=>e.OrganizationId==organizer &&
            e.Kind==CommunityEventKind.Charity && date.DayNumber-e.EventDate.DayNumber is >0 and <=365 &&
            e.Outcome is {Result:CommunityEventResult.Completed}).Sum(e=>e.Outcome!.Impact);
        return new(years.Count,bookings,completed,largest,quality,partners.Count,parcels,
            setback ? null : example?.HistoryId,example?.ResolvedOn,shared,setback);
    }
}
