namespace Terrace.Core;

/// <summary>One opportunity in the next season after a newcomer actually learned
/// to host. The three older readings and the paid journey are on the lesson.</summary>
public sealed record ProgrammeReturn(EventId Lesson,CharacterId NewHost,CharacterId Regular,
    CommunityEventKind Learned,EventId? ReturnTrip)
{
    public const string Chosen="ProgrammeReturnChoice", Met="ProgrammeReturnMet", Missed="ProgrammeReturnMissed";
    public static bool IsRecord(string type)=>type is Chosen or Met or Missed;
    public CharacterId Lead(CommunityEventKind kind)=>kind==Learned?NewHost:Regular;
    public CharacterId Partner(CommunityEventKind kind)=>kind==Learned?Regular:NewHost;
    public bool Completed(CommunityEvent item)=>item.Outcome is {Result:CommunityEventResult.Completed} done &&
        done.Participants.Contains(NewHost) && done.Participants.Contains(Regular);

    public HistoricalEvent Entry(CommunityEvent item,bool outcome)
    {
        var type=!outcome?Chosen:Completed(item)?Met:Missed;
        var ids=new List<Guid>{item.OrganizationId.Value,item.Id.Value,Lesson.Value,Lead(item.Kind).Value,
            Partner(item.Kind).Value,item.SchedulingHistoryId.Value};
        if(ReturnTrip is { } trip) ids.Add(trip.Value);
        if(outcome) ids.Add(item.Outcome!.HistoryId.Value);
        var day=outcome?item.EventDate:item.ScheduledOn;
        var key=FormattableString.Invariant($"terrace/return/1/{day.DayNumber}/{type}/{item.Kind}/")+
            string.Join("/",ids.Select(g=>g.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),day,type,item.Kind.ToString(),ids)
            {RestrictedTo=[item.OrganizationId],Provenance=DataProvenance.Simulated};
    }

    public static ProgrammeReturn? For(WorldState world,OrganizationId group,DateOnly booked,CommunityEventId? until=null)
    {
        var lesson=world.History.LastOrDefault(h=>h.Type==CommunityHosting.Learned && h.Date.Year==booked.Year-1 &&
            h.RelatedEntityIds.First()==group.Value);
        if(lesson==null) return null;
        var ids=lesson.RelatedEntityIds.ToArray();
        var last=world.CommunityEvents.TakeWhile(e=>e.Id!=until).LastOrDefault(e=>e.OrganizationId==group);
        if(last==null || last.Id.Value!=ids[1] || last.Outcome?.HistoryId.Value!=ids[3] ||
            last.Kind is not (CommunityEventKind.Charity or CommunityEventKind.Tournament)) return null;
        var newHost=new CharacterId(ids[4]);
        var regular=new CharacterId(ids[5]);
        var trip=world.MatchdayPlans.Where(p=>p.OrganizationId==group && p.Venue==MatchdayVenue.Away &&
                p.Cost>0 && p.Cancellation==null && p.Outcome is { } done && done.ResolvedOn>lesson.Date &&
                done.ResolvedOn<booked && done.Attendees.Contains(newHost) && done.Attendees.Contains(regular))
            .OrderByDescending(p=>p.Outcome!.ResolvedOn).ThenBy(p=>p.FixtureId.Value).FirstOrDefault();
        return new(lesson.Id,newHost,regular,last.Kind,trip?.Outcome?.HistoryId);
    }
}
