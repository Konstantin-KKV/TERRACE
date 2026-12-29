using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A returning founder and an adult recruit present a narrower motion
/// together after working two different evenings. Neither role follows from age alone.</summary>
public sealed record JointCall(CharacterId Founder,CharacterId Volunteer,EventId Arrival,EventId Earlier);

public sealed partial record StandMinute
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public JointCall? Pair {get;init;}

    public StandMinute? ReviewWithPair(WorldState world,CommunityEvent meeting,DateOnly today,bool restricted)
    {
        if (Result==StandPosition.Recovering || Permits() || Source is not { } prior ||
            world.CommunityEvents.Find(e=>e.Id==prior) is not { Outcome:{ } earlier } ||
            meeting.Outcome is not { } current || meeting.EventDate<=On ||
            today.DayNumber-On.DayNumber>365 || !world.Organizations.TryGetValue(Group,out var group)) return null;
        var baseline=Review(meeting,today,StandMotion.Volunteers,restricted,world.StandBallotFor(meeting.Id));
        if (baseline.Result!=Result) return null;
        var charter=StandCompact.Charters[Group];
        var repeat=current.Participants.Intersect(earlier.Participants).OrderBy(id=>id.Value).ToList();
        var founders=Enumerable.Range(0,4).Select(charter.Founder).ToHashSet();
        var sponsor=repeat.FirstOrDefault(id=>founders.Contains(id) && charter.Voice(id)==StandVoice.Return);
        if (sponsor==default) return null;
        foreach (var member in repeat.Where(id=>!founders.Contains(id)))
        {
            if (!world.Characters.TryGetValue(member,out var person) || person.Provenance!=DataProvenance.Simulated ||
                person.ClubAffinity!=group.ClubId) continue;
            var arrival=world.History.Find(h=>h.Type==PersonalCareer.PublicArrival && h.RestrictedTo==null &&
                h.Provenance==DataProvenance.Simulated && h.Date<=earlier.Date &&
                today.DayNumber-h.Date.DayNumber is >=0 and <730 && h.RelatedEntityIds.Count==3 &&
                h.RelatedEntityIds.First()==member.Value && h.RelatedEntityIds.ElementAt(1)==group.ClubId.Value &&
                person.Age(h.Date)>=18 && h.Id.Value.ToString("N").StartsWith("31100000",StringComparison.Ordinal));
            if(arrival==null) continue;
            var yes=baseline.For+1;
            if (yes<=baseline.Against || yes<(restricted ? 3 : 2)) return null;
            return baseline with
            {
                Motion=StandMotion.JointCall,For=yes,
                Result=StandPosition.Recovering,
                Pair=new(sponsor,member,arrival.Id,Evidence().Id)
            };
        }
        return null;
    }
}
