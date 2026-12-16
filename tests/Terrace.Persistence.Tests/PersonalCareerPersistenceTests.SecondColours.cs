using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,ClubChoice Option) TwoGrounds(CharacterId? player=null)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(player ?? Nikita);
        var home=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(home.Date);
        Assert.Empty(sim.OtherClubChoices());
        var away=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        Assert.Empty(sim.OtherClubChoices());
        sim.AdvanceTo(away.Date);
        var choice=Assert.Single(sim.OtherClubChoices());
        Assert.Null(world.Career!.OtherClubs);
        Assert.Equal(away.HomeClubId,choice.Team);
        return (world,sim,choice);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecondColours_requires_both_grounds_and_honours_the_paid_choice_of_a_third_ground(bool cancel)
    {
        var (world,sim,choice)=TwoGrounds();
        var primary=world.Characters[Nikita].ClubAffinity;
        var standing=world.Career!.Reputation;
        var original=world.PassportStamps.Where(s => s.CharacterId==Nikita).ToList();
        var money=world.PersonalBalance(Nikita);
        var entry=sim.RecordClubChoice(choice.Choice!);
        Assert.Equal(money,world.PersonalBalance(Nikita));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordClubChoice(entry));
        Assert.Contains(sim.PersonalHistory(Nikita),h => h.Id==entry.Record && h.RestrictedTo is {Count:0});
        var option=Assert.Single(sim.OtherClubChoices());
        var trip=option.Next!;
        Assert.NotEqual(primary,trip.HomeClubId);
        Assert.Equal(choice.Team,trip.AwayClubId);
        Assert.Null(option.Offer!.UnavailableReason);
        Assert.Equal(75,option.Offer.Cost);
        Assert.Empty(sim.PersonalTripOffers(trip.Id));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(trip.Id,PersonalTravel.AwayExpress));
        sim.VisitOtherClub(option);
        Assert.Equal(money-75,world.PersonalBalance(Nikita));
        Assert.Throws<InvalidOperationException>(()=>sim.VisitOtherClub(option));
        var regular=sim.UpcomingPersonalFixtures().Single(f=>f.Date==trip.Date);
        Assert.All(sim.PersonalTripOffers(regular.Id),o=>Assert.NotNull(o.UnavailableReason));
        Assert.NotNull(Assert.Single(sim.OtherClubChoices()).Pending);
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(87,json["FormatVersion"]!.GetValue<int>());
            foreach (var key in new[]{"FormatVersion","OtherClubs","OtherSide","Home","Primary","On","Hours","Response"})
            {
                var j=json.DeepClone();
                var career=j["PersonalCareer"]!;
                var record=career["OtherClubs"]![0]!;
                switch (key)
                {
                    case "FormatVersion": j[key]=86; break;
                    case "OtherClubs": career[key]=null; break;
                    case "OtherSide": career["Trips"]![2]![key]=null; break;
                    case "Home": record[key]!["Value"]=entry.Away.Value; break;
                    case "Primary": record[key]!["Value"]=choice.Team.Value; break;
                    case "On": record[key]="2026-07-15"; break;
                    case "Hours": career["Trips"]![2]![key]=2; break;
                    case "Response": record[key]=1; break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            store.Save(world,path,compress:true);
            var continued=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(continued);
            play.AdvanceTo(world.CurrentDate.AddDays(1));
            Assert.Null(Assert.Single(play.OtherClubChoices()).Choice);
            if (cancel)
            {
                var quote=play.PreviewTicketReturn(trip.Id)!;
                var before=continued.PersonalBalance(Nikita);
                play.ReturnPersonalTicket(trip.Id,quote);
                Assert.Equal(before+60,continued.PersonalBalance(Nikita));
                Assert.Equal(60,quote.Refund);
            }
            play.AdvanceTo(trip.Date);
            var outcome=Assert.Single(play.OtherClubChoices());
            Assert.Equal(cancel ? 0 : 1,outcome.Visits);
            Assert.Equal(cancel ? 2 : 3,play.PersonalTickets().Count);
            Assert.Equal(standing,continued.Career!.Reputation);
            Assert.Equal(primary,continued.Characters[Nikita].ClubAffinity);
            Assert.Equal(original,continued.PassportStamps.Where(s => s.CharacterId==Nikita).Take(2));
            var pause=play.RecordClubChoice(outcome.Choice!);
            Assert.Equal(ClubResponse.Pause,pause.Response);
            Assert.Null(Assert.Single(play.OtherClubChoices()).Offer);
            play.AdvanceTo(trip.Date.AddDays(1));
            Assert.Null(Assert.Single(play.OtherClubChoices()).Choice);
            store.Save(continued,path);
            var final=store.Load(path);
            Assert.Equal(continued.Career!.OtherClubs,final.Career!.OtherClubs);
            Assert.Equal(continued.PassportStamps,final.PassportStamps);
        });
    }

    [Fact]
    public void SecondColours_a_prior_primary_booking_blocks_the_other_club_without_charging()
    {
        var (world,sim,choice)=TwoGrounds();
        sim.RecordClubChoice(choice.Choice!);
        var offer=Assert.Single(sim.OtherClubChoices());
        var home=sim.UpcomingPersonalFixtures().Single(m=>m.Date==offer.Next!.Date);
        sim.BookPersonalTrip(home.Id,PersonalTravel.AwayExpress);
        var before=world.PersonalBalance(Nikita);
        Assert.Throws<InvalidOperationException>(()=>sim.VisitOtherClub(offer));
        Assert.NotNull(Assert.Single(sim.OtherClubChoices()).Offer!.UnavailableReason);
        Assert.Equal(before,world.PersonalBalance(Nikita));
    }

    [Fact]
    public void SecondColours_two_affinities_remain_distinct_and_a_return_requires_fresh_evidence()
    {
        var (world,sim,choice)=TwoGrounds();
        var original=sim.RecordClubChoice(choice.Choice!);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var stop=sim.RecordClubChoice(Assert.Single(sim.OtherClubChoices()).Choice!);
        foreach (var travel in new[]{PersonalTravel.HomeTicket,PersonalTravel.AwayRail})
        {
            var next=sim.UpcomingPersonalFixtures().First();
            sim.BookPersonalTrip(next.Id,travel);
            sim.AdvanceTo(next.Date);
        }
        var fresh=sim.OtherClubChoices();
        Assert.Equal(2,fresh.Count);
        Assert.Null(fresh.Single(c=>c.Team==original.Other).Choice);
        var second=sim.RecordClubChoice(fresh.Single(c=>c.Team!=original.Other).Choice!);
        sim.AdvanceTo(new DateOnly(2027,7,1));
        var nextGame=sim.UpcomingPersonalFixtures().First(f=>f.HomeClubId==original.Other || f.AwayClubId==original.Other);
        sim.BookPersonalTrip(nextGame.Id,nextGame.HomeClubId==original.Primary ? PersonalTravel.HomeTicket : PersonalTravel.AwayExpress);
        Assert.Null(sim.OtherClubChoices().Single(c=>c.Team==original.Other).Choice);
        sim.AdvanceTo(nextGame.Date);
        var back=sim.RecordClubChoice(sim.OtherClubChoices().Single(c=>c.Team==original.Other).Choice!);
        Assert.Equal(ClubResponse.Return,back.Response);
        Assert.Equal(stop.Record,back.Prior);
        Assert.True(back.Home!=original.Home || back.Away!=original.Away);
        Assert.Equal(second,world.Career!.LatestClub(second.Other));
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path);
            var restored=store.Load(path);
            Assert.Equal(world.Career.OtherClubs,restored.Career!.OtherClubs);
            Assert.Equal(2,CampaignSimulator.ForLivePilot(restored).OtherClubChoices().Count(c=>c.Current!.Active()));
        });
    }
}
