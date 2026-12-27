using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Do not infer past attendance from today's group membership, location or trust.
    private static void ValidateCityOutings(WorldState world,int version)
    {
        var entries=world.History.Where(h=>h.Type is CityOuting.Notice or CityOuting.Held or CityOuting.Lapsed or ResidentShift.Type).ToList();
        var worked=entries.Any(h=>h.Type==ResidentShift.Type);
        if(version==ShiftVersion && !worked || version<ShiftVersion && worked)
            throw new InvalidDataException("Resident shifts and format disagree.");
        if(entries.Count==0) return;
        var stamps=world.PassportStamps.ToLookup(s=>(s.CharacterId,s.FixtureId));
        var journeys=world.PassportStamps.Where(s=>s.Venue==MatchdayVenue.Away).ToLookup(s=>s.CharacterId);
        var shifts=new Dictionary<Guid,List<HistoricalEvent>>();
        var previous=new Dictionary<CharacterId,HistoricalEvent>();
        var towns=new HashSet<(string,DateOnly)>();
        var games=new HashSet<FixtureId>();
        var people=new HashSet<(CharacterId,DateOnly)>();
        var pending=new Dictionary<Guid,CityOuting>();
        foreach(var e in entries)
        {
            if(e.Type==CityOuting.Notice)
            {
                var plan=CityOuting.Read(e);
                if(!CityOuting.Same(e,plan.Announcement()) || plan.Posted>world.CurrentDate ||
                    !games.Add(plan.Latest) || !pending.TryAdd(e.Id.Value,plan))
                    throw new InvalidDataException("Changed or repeated local outing.");
                string? town=null;
                foreach(var who in plan.Crew)
                {
                    if(!people.Add((who,e.Date)) || !world.Characters.TryGetValue(who,out var person) ||
                        person.Age(plan.Due)<18 ||
                        stamps[(who,plan.First)].ToArray() is not [var a] ||
                        stamps[(who,plan.Latest)].ToArray() is not [var b] ||
                        a.Date>=b.Date || b.Date>=plan.Posted || plan.Posted.DayNumber-a.Date.DayNumber>CityOuting.Lookback ||
                        a.City!=b.City || town!=null && a.City!=town)
                        throw new InvalidDataException("A city contributor needs two recent shared visits.");
                    town=a.City;
                }
                if(town==null || !towns.Add((town,plan.Posted)))
                    throw new InvalidDataException("Duplicate local gathering.");
            }
            else if(e.Type==ResidentShift.Type)
            {
                var ids=e.RelatedEntityIds.ToArray();
                if(ids.Length<3 || !pending.TryGetValue(ids[0],out var notice) || e.Date!=notice.Due || e.Date>world.CurrentDate ||
                    !notice.Crew.Contains(new CharacterId(ids[1])) || e.Description.Split('/') is not [var purse,var cost,_] ||
                    !ReadAmount(purse,out var allowance) || !ReadAmount(cost,out var spent))
                    throw new InvalidDataException("Invalid shift invitation, worker or quote.");
                var id=new CharacterId(ids[1]);
                if(!shifts.TryGetValue(ids[0],out var current)) shifts[ids[0]]=current=[];
                var prior=previous.GetValueOrDefault(id);
                if(prior!=null && e.Date.DayNumber-prior.Date.DayNumber>ResidentShift.PlanningMemory) prior=null;
                var expected=ResidentShift.Entry(notice,id,ResidentShift.Journeys(journeys[id],e.Date).ToArray(),
                    allowance,spent,ResidentShift.Credit(e),prior);
                if(!CityOuting.Same(e,expected)) throw new InvalidDataException("Altered resident shift.");
                current.Add(e);
                previous[id]=e;
            }
            else
            {
                if(!pending.Remove(e.RelatedEntityIds.FirstOrDefault(),out var plan) || e.Date>world.CurrentDate)
                    throw new InvalidDataException("No pending gathering for this roll call.");
                var actual=e.RelatedEntityIds.Skip(1).Select(id=>new CharacterId(id)).ToArray();
                shifts.Remove(e.RelatedEntityIds.First(),out var workers);
                if(!actual.SequenceEqual(plan.Crew.Where(actual.Contains)) ||
                    workers!=null && workers.Any(h=>actual.Contains(new CharacterId(h.RelatedEntityIds.ElementAt(1)))) ||
                    !CityOuting.Same(e,plan.Result(actual,workers)))
                    throw new InvalidDataException("Changed participant, date or result.");
            }
        }
        static bool ReadAmount(string text,out decimal amount) => decimal.TryParse(text,
            System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out amount)
            && amount is >=0 and <=10000;
        if(shifts.Count!=0 || pending.Values.Any(p=>p.Due<=world.CurrentDate))
            throw new InvalidDataException("Missing local roll call.");
    }
}
