namespace Terrace.Core;

/// <summary>A one-off request from the local stand after a recorded change
/// of division. It belongs to a returning worker, not to the standings alone.</summary>
public sealed record DivisionAppeal(EventId Decision,EventId PriorShift,ClubId Club,bool Promoted,
    EventId? Second,EventId? Third)
{
    public const string PilotDecision="DivisionPlacesDecided";
    public const int Window=28;
    public int Seasons()=>1+(Second!=null?1:0)+(Third!=null?1:0);
    public decimal ExtraCost()=>Promoted ? 8m+2m*(Seasons()-1) : 12m+3m*(Seasons()-1);
    public int ExtraUnits()=>Promoted ? 4+Seasons()-1 : 8+2*(Seasons()-1);

    // Pilot records include the IDs of next year's competitions. Regional
    // calendars instead name both completed seasons and every club that moved.
    // Membership of the previous division disambiguates uneven movements.
    public static bool? Direction(WorldState world,HistoricalEvent h,ClubId club)
    {
        var links=h.RelatedEntityIds;
        if(h.Type is PilotDecision or SerrandiaPyramid.DecisionHistoryType && links.Count==10)
        {
            if(links.ElementAt(8)==club.Value) return true;
            if(links.ElementAt(9)==club.Value) return false;
        }
        if(h.Type!=LeagueCalendar.MoveRecord || !links.Skip(2).Contains(club.Value)) return null;
        var upper=world.Seasons.FirstOrDefault(s=>s.Id.Value==links.First());
        var lower=world.Seasons.FirstOrDefault(s=>s.Id.Value==links.ElementAt(1));
        if(upper==null || lower==null || !upper.IsComplete || !lower.IsComplete ||
            upper.Participants.Contains(club)==lower.Participants.Contains(club)) return null;
        return lower.Participants.Contains(club);
    }

    public static DivisionAppeal? For(WorldState world,OrganizationId owner,CrewJob job,DateOnly due)
    {
        if(job.Task is not (CrewTask.Camera or CrewTask.Dispatch) || job.Experience<1 ||
            job.Accepted>=due || !world.Organizations.TryGetValue(owner,out var group)) return null;
        var up=job.Task==CrewTask.Camera;
        var move=world.History.LastOrDefault(h=>h.Date<=job.Accepted && due.DayNumber-h.Date.DayNumber<=Window &&
            Direction(world,h,group.ClubId)==up);
        if(move==null) return null;
        // The worker can bring back one photo file or delivery list from
        // each of the last three seasons. Repeating a night in the same
        // season cannot multiply the order. The latest season is mandatory.
        var year=LifeChapter.Season(move.Date);
        var work=EventTeam.Credits(world,owner,move.Date).Where(c=>c.Job.Worker==job.Worker &&
            c.Job.Task==job.Task && c.Day<move.Date && LifeChapter.Season(c.Day)>=year-2).ToArray();
        EventId? File(int y)=>work.Where(c=>LifeChapter.Season(c.Day)==y).MaxBy(c=>c.Day)?.Report;
        return File(year) is {} recent ? new(move.Id,recent,group.ClubId,up,File(year-1),File(year-2)) : null;
    }
}
