using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PlatformExchange(FixtureId Match,OrganizationId? Party,Guid Payment,
    DateOnly Date,int Number,bool Release);
public sealed record PlatformStatus(int Capacity,int Held,StepFreePlace? Place,bool Returned,bool? Entered,
    PlatformExchange? Offer);

public sealed partial class CampaignSimulator
{
    // One exchange per paid order. It may be surrendered without giving
    // up the ordinary ticket. The original guest queue never moves.
    public PlatformStatus? GuestPlatform(FixtureId match,OrganizationId? party=null)
    {
        if(party is { } id ? !IsPlayerControlled(id) : _world.Career?.IsPersonalMode!=true) return null;
        var game=GetFixture(match);
        if(GuestWindow(game) is not { } pool) return null;
        int capacity=pool.PlatformCapacity(),first=0,held=0;
        for(int i=1;i<=capacity;i++)
        {
            if(pool.PlatformTaken(i)) held++;
            else if(first==0) first=i;
        }
        var order=pool.Orders.Find(o=>o.Group==party);
        var place=order?.Platform;
        bool returned=order?.ReturnedOn!=null;
        PlatformExchange? offer=null;
        bool? entered=null;
        if(order is {Guaranteed:>0} && !returned && place?.Released==null)
        {
            int number=place?.Number ?? first;
            if(number>0 && game.Result==null && _world.CurrentDate<game.Date)
                offer=new(match,party,order.Payment,_world.CurrentDate,number,place!=null);
            if(place!=null && game.Result!=null)
                entered=party is { } owner
                    ? MatchdayPlanFor(owner,match)?.Outcome?.Attendance>0
                    : _world.PassportStamps.Any(s=>s.FixtureId==match && s.CharacterId==_world.Career!.CharacterId &&
                        s.PersonalTripId!=null && s.Venue==MatchdayVenue.Away);
        }
        return new(capacity,held,place,returned,entered,offer);
    }

    public StepFreePlace ExchangeGuestPlace(PlatformExchange terms)
    {
        if(terms==null || GuestPlatform(terms.Match,terms.Party)?.Offer!=terms)
            throw new InvalidOperationException("The level-access place or paid booking changed.");
        var pool=_world.GuestSectors[terms.Match];
        int i=pool.Orders.FindIndex(o=>o.Payment==terms.Payment);
        var order=pool.Orders[i];
        var place=terms.Release ? order.Platform! with {Released=terms.Date} : new StepFreePlace(terms.Date,terms.Number);
        var note=place.Evidence(pool,order,terms.Release);
        pool.Orders[i]=order with {Platform=place};
        _world.History.Add(note);
        return place;
    }
}
