namespace Terrace.Core;

/// <summary>Two colleagues have done the work together twice. Only the dated
/// proposal is frozen. There is no permanent faction field on either character.</summary>
public sealed record CrewProposal(CharacterId First,CharacterId Second,CommunityEventKind Work,
    EventId Earlier,EventId Later)
{
    public const int Days=120;
    public bool Includes(CharacterId id)=>id==First || id==Second;
    public bool Overlaps(CrewProposal other)=>other.Includes(First) || other.Includes(Second);

    private bool From(CommunityEvent e)=>e.Kind==Work && e.Team is { Jobs.Length:2 } team &&
        e.Outcome is {Result:CommunityEventResult.Completed} result &&
        team.Jobs.All(j=>Includes(j.Worker) && result.Participants.Contains(j.Worker));

    public bool Proven(OrganizationId group,DateOnly on,CommunityEvent a,CommunityEvent b)=>
        First.Value.CompareTo(Second.Value)<0 && a.OrganizationId==group && b.OrganizationId==group &&
        a.Outcome?.HistoryId==Earlier && b.Outcome?.HistoryId==Later && From(a) && From(b) &&
        b.EventDate.DayNumber-a.EventDate.DayNumber>=7 && b.EventDate<=on && on.DayNumber-a.EventDate.DayNumber<=Days;

    // One active pair per priority. The most
    // recent shared shift wins if a returning worker could speak for both.
    public static (CrewProposal? Archive,CrewProposal? Aid) Candidates(WorldState world,OrganizationId group,
        DateOnly today,ISet<CharacterId> people)
    {
        CrewProposal? archive=null,aid=null;
        var last=new Dictionary<(CommunityEventKind,CharacterId,CharacterId),CommunityEvent>();
        var candidates=new List<(DateOnly Day,CrewProposal Circle)>();
        foreach(var e in world.CommunityEvents.Where(e=>e.OrganizationId==group && e.EventDate<=today &&
            today.DayNumber-e.EventDate.DayNumber<=Days &&
            e.Kind is CommunityEventKind.Culture or CommunityEventKind.Charity &&
            e.Team?.Jobs.Length==2 && e.Outcome?.Result==CommunityEventResult.Completed)
            .OrderByDescending(e=>e.EventDate))
        {
            var a=e.Team!.Jobs[0].Worker;
            var b=e.Team.Jobs[1].Worker;
            if(!people.Contains(a) || !people.Contains(b) || !e.Outcome!.Participants.Contains(a) ||
               !e.Outcome.Participants.Contains(b)) continue;
            if(a.Value.CompareTo(b.Value)>0) (a,b)=(b,a);
            var key=(e.Kind,a,b);
            if(last.TryAdd(key,e)) continue;
            var recent=last[key];
            if(recent.EventDate.DayNumber-e.EventDate.DayNumber<7) continue;
            candidates.Add((recent.EventDate,new(a,b,e.Kind,e.Outcome.HistoryId,recent.Outcome!.HistoryId)));
        }
        foreach(var (_,motion) in candidates.OrderByDescending(c=>c.Day))
        {
            if(archive!=null && motion.Overlaps(archive) || aid!=null && motion.Overlaps(aid)) continue;
            if(motion.Work==CommunityEventKind.Culture) archive??=motion;
            else aid??=motion;
            if(archive!=null && aid!=null) break;
        }
        return (archive,aid);
    }
}
