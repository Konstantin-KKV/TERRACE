using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void GroundCircuit_offers_open_tickets_and_counts_only_first_entries_while_the_goal_is_active(int seed)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        Assert.Null(sim.PersonalGroundCircuit());
        sim.SetPersonalAim(CareerAim.Grounds);
        GroundCircuit Book()=>sim.PersonalGroundCircuit()!;
        var start=(world.History.Count,world.Transactions.Count,world.IdentifierSequence);
        var home=Book().Next!;
        Assert.Empty(Book().Firsts);
        Assert.Equal(1,Book().Target);
        Assert.Equal(PersonalTravel.HomeTicket,home.Ticket.Travel);
        Assert.Equal(start,(world.History.Count,world.Transactions.Count,world.IdentifierSequence));
        if(seed==99) SavePriorities(world,"circuit");
        sim.BookPersonalTrip(home.Match.Id,home.Ticket.Travel);
        Assert.Empty(Book().Firsts);
        Assert.NotEqual(home.Ground,Book().Next!.Ground);
        sim.AdvanceTo(home.Match.Date);
        Assert.Equal(home.Match.Id,Assert.Single(Book().Firsts).FixtureId);
        Assert.Equal(3,Book().Target);
        var away=Book().Next!;
        Assert.Equal(PersonalTravel.AwayRail,away.Ticket.Travel);
        sim.BookPersonalTrip(away.Match.Id,away.Ticket.Travel);
        Assert.Single(Book().Firsts);
        sim.AdvanceTo(away.Match.Date);
        Assert.Equal(2,Book().Firsts.Length);
        var again=sim.UpcomingPersonalFixtures().First();
        Assert.Equal(home.Ground,world.VenueOf(again).Ground);
        sim.BookPersonalTrip(again.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(again.Date);
        Assert.Equal(3,sim.IndividualPassport(Nikita).Matches);
        Assert.Equal(2,Book().Firsts.Length);
        if(seed==99) SavePriorities(world,"third");
        var third=Book().Next!;
        Assert.NotEqual(home.Ground,third.Ground);
        Assert.NotEqual(away.Ground,third.Ground);
        sim.BookPersonalTrip(third.Match.Id,third.Ticket.Travel);
        var resumed=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(resumed);
        play.AdvanceTo(third.Match.Date);
        var earned=play.PersonalGroundCircuit()!;
        Assert.Equal(3,earned.Firsts.Length);
        Assert.Equal(5,earned.Target);
        Assert.Equal(third.Match.Id,earned.Firsts.Last().FixtureId);
        Assert.All(earned.Firsts,s=>Assert.Contains(resumed.PassportStamps,p=>p.CharacterId==Nikita && p.FixtureId==s.FixtureId));
        play.SetPersonalAim(CareerAim.None);
        Assert.Null(play.PersonalGroundCircuit());
        play.AdvanceTo(resumed.CurrentDate.AddDays(1));
        play.SetPersonalAim(CareerAim.Grounds);
        Assert.Equal(earned.Firsts,play.PersonalGroundCircuit()!.Firsts);
    }

    [Fact]
    public void GroundCircuit_never_sells_an_unaffordable_trip_or_counts_a_returned_ticket()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita,CareerOpening.Trainee);
        sim.SetPersonalAim(CareerAim.Grounds);
        sim.DoPersonalActivity(PersonalActionKind.Study);
        var home=sim.PersonalGroundCircuit()!.Next!;
        sim.BookPersonalTrip(home.Match.Id,home.Ticket.Travel);
        Assert.Null(sim.PersonalGroundCircuit()!.Next);
        sim.AdvanceTo(home.Match.Date);
        var away=sim.UpcomingPersonalFixtures().First();
        sim.AdvanceTo(away.Date.AddDays(-4));
        var option=sim.PersonalGroundCircuit()!.Next!;
        sim.BookPersonalTrip(option.Match.Id,option.Ticket.Travel);
        sim.ReturnPersonalTicket(option.Match.Id,sim.PreviewTicketReturn(option.Match.Id)!);
        sim.AdvanceTo(option.Match.Date);
        Assert.Equal(home.Match.Id,Assert.Single(sim.PersonalGroundCircuit()!.Firsts).FixtureId);
    }

    [Fact]
    public void GroundCircuit_reconciles_shared_names_moves_and_inactive_dates_with_the_album()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita);
        sim.SetPersonalAim(CareerAim.Grounds);
        var t=w.CurrentDate;
        var grounds=w.Venues.Keys.Take(2).ToArray();
        PassportEntry Stamp(int day,string ground,VenueId? id,string city="Port")=>
            new(w.Fixtures[day].Id,t.AddDays(day),"Game",null,MatchdayVenue.Home,ground,city,null,"",1){GroundId=id};
        PassportEntry[] pages=[Stamp(1,"Bank",grounds[0]),Stamp(2,"New name",grounds[0]),Stamp(3,"Bank",grounds[1]),
            Stamp(4,"Gate",null),Stamp(5,"Gate",null),Stamp(6,"Gate",null,"Hill")];
        var archive=new VisitArchive(pages,[],new Dictionary<FixtureId,ChoreographyResult>(),p=>p.Match,_=>"");
        Assert.Equal(4,archive.Pages.Count(p=>p.NumberHere==1));
        Assert.Equal(4,GroundCircuit.Earned(w.Career!,pages).Length);
        sim.AdvanceTo(t.AddDays(2));
        sim.SetPersonalAim(CareerAim.None);
        sim.AdvanceTo(t.AddDays(4));
        sim.SetPersonalAim(CareerAim.Grounds);
        Assert.Equal(new[]{pages[0],pages[5]},GroundCircuit.Earned(w.Career!,pages));
    }
}
