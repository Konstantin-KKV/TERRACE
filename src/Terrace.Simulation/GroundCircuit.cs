using Terrace.Core;

namespace Terrace.Simulation;

// A moved club can have two homes. Two clubs can share one ground. Legacy
// fixtures without a venue id retain the spelling stored on the stamp.
public readonly record struct GroundKey(VenueId? Id,string Town,string Name)
{
    public static GroundKey Of(VenueId? id,string city,string name)=>
        id==null ? new(null,city,name) : new(id,"","");
}

public sealed record GroundRoute(Fixture Match,string Ground,string City,PersonalTripOffer Ticket);
public sealed record GroundCircuit(PassportEntry[] Firsts,GroundRoute? Next)
{
    public int Target=>Firsts.Length switch {0=>1,<3=>3,<5=>5,_=>5*(1+Firsts.Length/5)};

    public static PassportEntry[] Earned(PersonalCareer career,IEnumerable<PassportEntry> tickets)
    {
        var seen=new HashSet<GroundKey>();
        var pages=new List<PassportEntry>();
        var aims=career.Aims ?? [];
        int index=0;
        foreach(var stamp in tickets.OrderBy(t=>t.Date).ThenBy(t=>t.FixtureId.Value))
        {
            if(!seen.Add(stamp.Site)) continue;
            // Day advances settle first. A goal chosen after reading the
            // result cannot claim a visit that already took place that day.
            while(index<aims.Count && aims[index].On<stamp.Date) index++;
            if(index>0 && aims[index-1].Aim==CareerAim.Grounds) pages.Add(stamp);
        }
        return pages.ToArray();
    }
}

public sealed partial class CampaignSimulator
{
    public GroundCircuit? PersonalGroundCircuit()
    {
        var career=ActiveCareer();
        if(career.Aims?.LastOrDefault()?.Aim!=CareerAim.Grounds) return null;
        var tickets=IndividualPassport(career.CharacterId).Entries;
        var earned=GroundCircuit.Earned(career,tickets);
        var visited=tickets.Select(t=>t.Site).ToHashSet();
        // Keep pending travel separate. Reassess after a refund, missed
        // trip or a move of the fixture. Every suggested ticket must work now.
        var reserved=career.Trips.Where(t=>t.Result==null).Select(t=>t.FixtureId)
            .Concat((career.AwayDays??[]).Where(d=>d.Choice==AwayDayChoice.WithGroup && d.Result==null)
                .Select(d=>d.Fixture)).ToHashSet();
        var dates=UpcomingPersonalFixtures();
        GroundKey Site(Fixture f)
        {
            var (ground,city)=_world.VenueOf(f);
            return GroundKey.Of(_world.GroundIdOf(f),city,ground);
        }
        foreach(var booked in dates.Where(f=>reserved.Contains(f.Id))) visited.Add(Site(booked));
        foreach(var game in dates)
        {
            if(visited.Contains(Site(game))) continue;
            var offers=PersonalTripOffers(game.Id).AsEnumerable();
            if(WharfShuttle(game.Id) is {} ride) offers=offers.Append(ride);
            var ticket=offers.Where(t=>t.UnavailableReason==null)
                .OrderBy(t=>t.Cost+t.LocalFare).ThenBy(t=>t.Hours).FirstOrDefault();
            if(ticket==null) continue;
            var (ground,city)=_world.VenueOf(game);
            return new(earned,new(game,ground,city,ticket));
        }
        return new(earned,null);
    }
}
