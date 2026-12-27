namespace Terrace.Core;

/// <summary>A named contact's expectation, distinct from the authoritative turnout.
/// A previous shared meeting or absence can inform, never guarantee, attendance.</summary>
public sealed record OutingLead(EventId Prior, CharacterId Target, EventId? Basis, bool Expected)
{
    public const string Caption="Asked for an introduction";
    public static OutingLead From(WorldState world, CityOuting current, CareerCommitment encounter, CharacterId target)
    {
        var speaker=encounter.Counterpart!.Value;
        var earlier=world.History.LastOrDefault(h=>h.Type==CityOuting.Notice &&
            current.Posted.DayNumber-h.Date.DayNumber is >7 and <=400 &&
            h.RelatedEntityIds.Skip(2).Contains(speaker.Value) && h.RelatedEntityIds.Skip(2).Contains(target.Value));
        var last=earlier==null ? null : world.History.FirstOrDefault(h=>
            h.Type is CityOuting.Held or CityOuting.Lapsed && h.RelatedEntityIds.First()==earlier.Id.Value);
        // Only a source who was present can claim first-hand experience.
        if(last==null || !last.RelatedEntityIds.Skip(1).Contains(speaker.Value))
            return new(encounter.RecordId,target,null,true);
        return new(encounter.RecordId,target,last.Id,last.RelatedEntityIds.Skip(1).Contains(target.Value));
    }

    public HistoricalEvent Entry(PersonalCareer c,CityOuting plan,DateOnly day,CareerCommitment encounter)
    {
        var refs=new List<Guid>{c.CharacterId.Value,encounter.OrganizationId!.Value.Value,encounter.Counterpart!.Value.Value,
            plan.Announcement().Id.Value,Prior.Value,Target.Value};
        if(Basis is { } past) refs.Add(past.Value);
        var key=FormattableString.Invariant($"terrace/lead/1/{c.StartedId.Value:N}/{day.DayNumber}/{Expected}/")+
            string.Join("/",refs.Select(g=>g.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),day,"CareerCommitment",Caption,refs)
            { RestrictedTo=[],Provenance=DataProvenance.Simulated };
    }

    public bool? Attended(WorldState world,Guid notice)
    {
        var actual=world.History.FirstOrDefault(h=>h.Type is CityOuting.Held or CityOuting.Lapsed &&
            h.RelatedEntityIds.First()==notice);
        return actual?.RelatedEntityIds.Skip(1).Contains(Target.Value);
    }
}
