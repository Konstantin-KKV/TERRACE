using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum HomeSection { Public, Gallery, Level }

/// <summary>Exchange inventory for ticket holders, never the capacity of an
/// entire stadium or the crew limits on the drawing surface.</summary>
public sealed record HomeExchange(VenueId Venue,int Public,int Gallery,int Level)
{
    public static HomeExchange? For(WorldState w,Fixture game)
    {
        if(w.LocalGate(game) is {} pool && w.GroundIdOf(game) is {} venue)
            return new(venue,pool.Public,pool.Gallery,pool.Level);
        if(!GroundTransfer.Home(game) || !GroundTransfer.Pilot(w)) return null;
        var ground=w.GroundIdOf(game);
        if(ground==GroundTransfer.Bank) return new(GroundTransfer.Bank,2,1,1);
        if(ground==GroundTransfer.Wharf.Id) return WharfHearing.For(w,game)?.Inventory() ?? new(GroundTransfer.Wharf.Id,4,0,2);
        return null;
    }

    public int Capacity(HomeSection sector)=>sector switch
    {
        HomeSection.Public=>Public,HomeSection.Gallery=>Gallery,HomeSection.Level=>Level,_=>0
    };
}

public sealed record SectionSwap(VenueId Venue,HomeSection Section,int Number,DateOnly Filed,DateOnly? Released=null)
{
    public const string Taken="HomeEndExchange",GivenBack="HomeEndRelease";

    public static bool Active(PersonalTrip t)=>t.Place is {Released:null} && !PersonalRefund.Closed(t) &&
        t.Pledge?.Alone!=false;

    // The operator of the old gallery holds exposures for an extra day.
    // The original stamp and a real deployed performance are still required.
    public static int FilmDays(PersonalCareer career,FixtureId game)=>
        career.Trips.Exists(t=>t.FixtureId==game && t.Result==PersonalTripResult.Attended &&
            t.Place is {Released:null,Section:HomeSection.Gallery} && Active(t)) ? 2 : 1;

    public HistoricalEvent Evidence(FixtureId game,EventId booking,OrganizationId? owner,bool release=false)
    {
        Guid[] links=[game.Value,Venue.Value,booking.Value];
        var day=release ? Released!.Value : Filed;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {links,owner,Section,Number,Filed,day,release});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,day,release ? GivenBack : Taken,"Home ticket exchange",links)
            { RestrictedTo=owner is { } group ? [group] : [],Provenance=DataProvenance.Simulated };
    }
}
