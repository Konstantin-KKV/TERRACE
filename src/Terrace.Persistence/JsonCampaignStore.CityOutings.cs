using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Do not infer past attendance from today's group membership, location or trust.
    private static void ValidateCityOutings(WorldState world)
    {
        var entries=world.History.Where(h=>h.Type is CityOuting.Notice or CityOuting.Held or CityOuting.Lapsed).ToList();
        if(entries.Count==0) return;
        var stamps=world.PassportStamps.ToLookup(s=>(s.CharacterId,s.FixtureId));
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
            else
            {
                if(!pending.Remove(e.RelatedEntityIds.FirstOrDefault(),out var plan) || e.Date>world.CurrentDate)
                    throw new InvalidDataException("No pending gathering for this roll call.");
                var actual=e.RelatedEntityIds.Skip(1).Select(id=>new CharacterId(id)).ToArray();
                if(!actual.SequenceEqual(plan.Crew.Where(actual.Contains)) || !CityOuting.Same(e,plan.Result(actual)))
                    throw new InvalidDataException("Changed participant, date or result.");
            }
        }
        if(pending.Values.Any(p=>p.Due<=world.CurrentDate))
            throw new InvalidDataException("Missing local roll call.");
    }
}
