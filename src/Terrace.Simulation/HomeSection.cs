using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ExchangeOption(FixtureId Match,OrganizationId? Group,EventId Booking,DateOnly On,
    VenueId Venue,HomeSection Section,int Number,bool Return);
public sealed record HomeStock(HomeSection Section,int Places,int Issued,int Scanned,ExchangeOption? Option);
public sealed record HomeWindow(VenueId Ground,SectionSwap? Own,bool Active,bool? Used,bool CanApply,HomeStock[] Inventory);

public sealed partial class CampaignSimulator
{
    // One exchange per paid reservation. A group's accessible position is
    // part of its own end. A private exchange takes the buyer out of the crew.
    public HomeWindow? HomePlaces(FixtureId match,OrganizationId? group=null)
    {
        if(group is { } owner ? !IsPlayerControlled(owner) : _world.Career?.IsPersonalMode!=true) return null;
        var game=GetFixture(match);
        if(HomeExchange.For(_world,game) is not { } pool) return null;
        var ticket=_world.Career?.Trips.Find(t=>t.FixtureId==match && t.Travel==PersonalTravel.HomeTicket &&
            t.Venue==MatchdayVenue.Home && t.OtherSide==null);
        var plans=PlansForMatch(match).Where(p=>p.Venue==MatchdayVenue.Home && p.Cancellation==null).ToArray();
        var party=plans.FirstOrDefault(p=>p.OrganizationId==group);
        var own=group!=null ? party?.Place : ticket?.Place;
        bool individual=ticket!=null && SectionSwap.Active(ticket);
        bool active=group==null ? individual : own is {Released:null};
        var receipt=group==null ? ticket?.BookedId : party is { Cost:>0 } ? party.ConfirmationHistoryId : null;
        bool open=game.Result==null && _world.CurrentDate<game.Date && receipt!=null &&
            (group!=null || ticket is {Result:null} && ticket.Pledge?.Alone!=false);
        bool? entered=game.Result==null || !active ? null : group==null ?
            ticket!.Result==PersonalTripResult.Attended : party!.Outcome?.Attendance>0;
        var ledger=new List<(SectionSwap Place,bool Used)>();
        if(individual) ledger.Add((ticket!.Place!,ticket.Result==PersonalTripResult.Attended));
        foreach(var p in plans)
            if(p.Place is { Released:null } place) ledger.Add((place,p.Outcome?.Attendance>0));
        HomeStock Stock(HomeSection sector)
        {
            int cap=pool.Capacity(sector);
            var held=ledger.Where(r=>r.Place.Section==sector).ToArray();
            ExchangeOption? action=null;
            if(open && (group==null || sector==HomeSection.Level) &&
                !(group==null && sector==HomeSection.Gallery && ticket?.Welcome is { End:null }))
            {
                var number=own==null ? Enumerable.Range(1,cap).FirstOrDefault(n=>!held.Any(r=>r.Place.Number==n)) :
                    active && own.Section==sector ? own.Number : 0;
                if(number>0) action=new(match,group,receipt!.Value,_world.CurrentDate,pool.Venue,sector,number,own!=null);
            }
            return new(sector,cap,held.Length,held.Count(r=>r.Used),action);
        }
        return new(pool.Venue,own,active,entered,open && own==null,Enum.GetValues<HomeSection>().Select(Stock).ToArray());
    }

    public SectionSwap ExchangeHome(ExchangeOption terms)
    {
        if(terms==null || HomePlaces(terms.Match,terms.Group) is not { } desk ||
           !desk.Inventory.Any(row=>row.Option==terms))
            throw new InvalidOperationException("The selected exchange or home ticket has changed.");
        var place=terms.Return ? desk.Own! with {Released=terms.On} :
            new SectionSwap(terms.Venue,terms.Section,terms.Number,terms.On);
        if(terms.Group is { } group)
        {
            var (plan,index)=IndexedPlans(terms.Match).Single(p=>p.Plan.OrganizationId==group);
            _world.MatchdayPlans[index]=plan with {Place=place};
        }
        else
        {
            var trips=ActiveCareer().Trips;
            int slot=trips.FindIndex(t=>t.BookedId==terms.Booking);
            trips[slot]=trips[slot] with {Place=place};
        }
        _world.History.Add(place.Evidence(terms.Match,terms.Booking,terms.Group,terms.Return));
        TransferReleasedPlace(terms,place);
        return place;
    }
}
