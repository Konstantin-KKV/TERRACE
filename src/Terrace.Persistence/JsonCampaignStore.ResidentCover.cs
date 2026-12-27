using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateRelief(WorldState world)
    {
        if(!world.History.Any(e=>e.Type is ResidentCover.Accepted or ResidentCover.Worked or ResidentCover.Released)) return;
        var source=new Dictionary<Guid,HistoricalEvent>();
        var pending=new Dictionary<Guid,ResidentCover>();
        var used=new HashSet<Guid>();
        var employed=new HashSet<(Guid Person,DateOnly Day)>();
        foreach(var e in world.History)
        {
            if(e.Type==ResidentShift.Type)
            {
                if(!source.TryAdd(e.Id.Value,e) || !employed.Add((e.RelatedEntityIds.ElementAt(1),e.Date)))
                    throw new InvalidDataException("A relief worker already has a shift.");
                continue;
            }
            if(e.Type is not (ResidentCover.Accepted or ResidentCover.Worked or ResidentCover.Released)) continue;
            if(e.Date>world.CurrentDate || e.RelatedEntityIds.ToArray() is not [var person,var prior,var current])
                throw new InvalidDataException("Invalid return shift.");
            if(e.Type==ResidentCover.Accepted)
            {
                var id=new CharacterId(person);
                if(!source.TryGetValue(prior,out var older) || !source.TryGetValue(current,out var newer) ||
                    !ResidentCover.Qualifies(older,newer) || !ResidentShift.Covers(older,id,older.Date) ||
                    !ResidentShift.Covers(newer,id,newer.Date) || !used.Add(prior) || !used.Add(current))
                    throw new InvalidDataException("A relief agreement needs two distinct jobs by the same person.");
                var work=new ResidentCover(id,older,newer);
                if(!CityOuting.Same(e,work.Contract()) || !pending.TryAdd(e.Id.Value,work) ||
                    world.Characters[id].Age(work.Due)>=StandHandover.MentorAge)
                    throw new InvalidDataException("Changed relief agreement.");
            }
            else
            {
                var worked=e.Type==ResidentCover.Worked;
                if(!pending.Remove(prior,out var duty) || !CityOuting.Same(e,duty.Settlement(worked)) ||
                    worked && (!employed.Add((person,e.Date)) ||
                    world.PassportStamps.Any(s=>s.CharacterId==duty.Person && s.Date==e.Date) ||
                    world.Career?.Commitments.Any(c=>c.Counterpart==duty.Person && c.On==e.Date)==true ||
                    world.CommunityEvents.Any(c=>c.EventDate==e.Date && c.Outcome?.Participants.Contains(duty.Person)==true) ||
                    world.History.Any(h=>h.Date==e.Date && h.Type is CityOuting.Held or CityOuting.Lapsed &&
                        h.RelatedEntityIds.Skip(1).Contains(person))))
                    throw new InvalidDataException("Unbooked, duplicated or conflicting shift.");
            }
        }
        if(pending.Values.Any(shift=>shift.Due<=world.CurrentDate))
            throw new InvalidDataException("Missing relief settlement.");
    }
}
