using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Replay the actual filing order. Release, refund and a signed decision
    // to stay away all free the place, including on the day of issue.
    private static void ValidateHomeExchanges(WorldState w,int version)
    {
        var trips=w.Career?.Trips.Where(t=>t.Place!=null).ToArray() ?? [];
        var groups=w.MatchdayPlans.Where(p=>p.Place!=null).ToArray();
        int expected=trips.Length+groups.Length+trips.Count(t=>t.Place!.Released!=null)+groups.Count(p=>p.Place!.Released!=null);
        if(expected==0 && version==HomeExchangeVersion || expected>0 && version<HomeExchangeVersion ||
            w.History.Count(h=>h.Type is SectionSwap.Taken or SectionSwap.GivenBack)!=expected)
            throw new InvalidDataException("Incomplete home ticket exchange.");
        if(expected==0) return;
        var index=IndexFor(w);
        var needed=new HashSet<EventId>();
        foreach(var p in groups) needed.Add(p.ConfirmationHistoryId);
        foreach(var t in trips)
        {
            needed.Add(t.BookedId);
            if(t.OutcomeId is { } end) needed.Add(end);
            if(t.Pledge is { Alone:false } reply) needed.Add(reply.Evidence(w.Career!.CharacterId,t).Id);
        }
        var events=new Dictionary<EventId,int>();
        for(int i=0;i<w.History.Count;i++)
        {
            var h=w.History[i];
            if((needed.Contains(h.Id) || h.Type is SectionSwap.Taken or SectionSwap.GivenBack) && !events.TryAdd(h.Id,i))
                throw new InvalidDataException("Repeated home admission event.");
        }
        int At(EventId id)=>events!.TryGetValue(id,out var i) ? i :
            throw new InvalidDataException("Missing home ticket exchange record.");
        int Check(HistoricalEvent paper)
        {
            int i=At(paper.Id);
            var h=w.History[i];
            if(h.Date!=paper.Date || h.Type!=paper.Type || h.Description!=paper.Description ||
               h.Provenance!=paper.Provenance || h.RestrictedTo==null || !h.RestrictedTo.SequenceEqual(paper.RestrictedTo!) ||
               !h.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds))
                throw new InvalidDataException("Invalid private home ticket exchange.");
            return i;
        }
        var moves=new List<(FixtureId Game,HomeSection End,int Cap,int Number,int From,int Until)>();
        void Add(SectionSwap place,FixtureId game,EventId sale,OrganizationId? owner,int stop)
        {
            var fixture=index.Fixtures[game].Single();
            var pool=HomeExchange.For(w,fixture);
            var begin=Check(place.Evidence(game,sale,owner));
            bool Open(int eventIndex,int next) => eventIndex<next &&
                (next==int.MaxValue || w.History[eventIndex].Date<=w.History[next].Date);
            if(pool==null || pool.Venue!=place.Venue || place.Number<1 || place.Number>pool.Capacity(place.Section) ||
                place.Filed>w.CurrentDate || place.Filed>=fixture.Date || !Open(At(sale),begin) || !Open(begin,stop))
                throw new InvalidDataException("Home ticket exchange outside the sold allocation.");
            if(place.Released is { } day)
            {
                int back=Check(place.Evidence(game,sale,owner,true));
                if(day>w.CurrentDate || day>=fixture.Date || !Open(begin,back) || !Open(back,stop))
                    throw new InvalidDataException("Invalid return to the original home end.");
                stop=back;
            }
            moves.Add((game,place.Section,pool.Capacity(place.Section),place.Number,begin,stop));
        }
        foreach(var p in groups)
        {
            if(p.Venue!=MatchdayVenue.Home || p.Cost<=0 || p.Cancellation!=null || p.Place!.Section!=HomeSection.Level)
                throw new InvalidDataException("Invalid accessible home block.");
            Add(p.Place,p.FixtureId,p.ConfirmationHistoryId,p.OrganizationId,int.MaxValue);
        }
        foreach(var t in trips)
        {
            if(t.Venue!=MatchdayVenue.Home || t.Travel!=PersonalTravel.HomeTicket || t.OtherSide!=null ||
                SectionSwap.Active(t) && (t.Result==PersonalTripResult.AttendedWithGroup ||
                    w.PassportStamps.Any(s=>s.FixtureId==t.FixtureId && s.CharacterId==w.Career!.CharacterId && s.PersonalTripId!=t.Id)))
                throw new InvalidDataException("Separate ticket conflicts with the original attendance.");
            int stop=t.OutcomeId is { } id ? At(id) : int.MaxValue;
            if(t.Pledge is { Alone:false } reply) stop=Math.Min(stop,At(reply.Evidence(w.Career!.CharacterId,t).Id));
            Add(t.Place!,t.FixtureId,t.BookedId,null,stop);
        }
        foreach(var block in moves.GroupBy(m=>(m.Game,m.End)))
        {
            int[] usedUntil=Enumerable.Repeat(-1,block.First().Cap).ToArray();
            foreach(var use in block.OrderBy(m=>m.From))
            {
                int free=Array.FindIndex(usedUntil,end=>end<use.From);
                if(free<0 || free+1!=use.Number || usedUntil[free]>=0 && w.History[usedUntil[free]].Date>w.History[use.From].Date)
                    throw new InvalidDataException("Home exchanges exceed capacity or skip a vacant place.");
                usedUntil[free]=use.Until;
            }
        }
    }
}
