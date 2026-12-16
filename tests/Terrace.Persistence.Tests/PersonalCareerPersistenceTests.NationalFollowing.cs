using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(0,false)]
    [InlineData(1,false)]
    [InlineData(1,true)]
    [InlineData(2,false)]
    [InlineData(2,true)]
    public void NationalChoice_separates_affiliation_from_local_ticket_and_shared_allocation(int selection,bool personalTicket)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var group=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        var person=world.Characters.Values.Single(c=>c.Name=="Aida Karimova");
        var national=sim.ArrangeInternationalProgram(group,InternationalProgramKind.NationalMatch);
        var match=world.Fixtures.Single(f=>f.Id==national.FixtureId);
        sim.ConfirmMatchdayPlan(group,match.Id,MatchdayPlanCatalog.NationalStand);
        var balance=world.Organizations[group].Cash;
        sim.BeginPersonalCareer(person.Id);
        var free=sim.PersonalFreeHours(world.CurrentDate);
        var funds=world.PersonalBalance(person.Id);
        Assert.Null(sim.NationalOption(person.ClubAffinity));
        ClubId? side=selection==0 ? match.HomeClubId : selection==1 ? match.AwayClubId : null;
        var proposal=sim.NationalOption(side)!;
        Assert.Throws<InvalidOperationException>(()=>sim.FollowNational(proposal with {Agreement=default}));
        var attachment=sim.FollowNational(proposal);
        Assert.Equal(free-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>sim.FollowNational(proposal));
        Assert.Equal(funds,world.PersonalBalance(person.Id));
        Assert.Equal(balance,world.Organizations[group].Cash);
        Assert.Equal(person.ClubAffinity,world.PrimaryClub(person.Id));
        Assert.Contains(sim.PersonalHistory(person.Id),e=>e.Id==attachment.Note);
        Assert.False(sim.IsHistoryVisibleTo(world.History.Single(e=>e.Id==attachment.Note),group));
        var resumed=CivicSave(world);
        var run=new CampaignSimulator(resumed);
        Assert.Null(run.NationalOption(match.HomeClubId));
        var fare=Assert.Single(run.PersonalTripOffers(match.Id));
        Assert.Equal(PersonalTravel.HomeTicket,fare.Travel);
        Assert.Equal(22m,fare.Cost);
        if (personalTicket) run.BookPersonalTrip(match.Id,fare.Travel);
        var paid=CivicSave(resumed);
        Assert.Equal(funds-(personalTicket ? 22m : 0),paid.PersonalBalance(person.Id));
        new CampaignSimulator(paid).AdvanceTo(match.Date);
        var end=CivicSave(paid);
        var party=end.InternationalPrograms.Single().Outcome!.Participants;
        var stamps=end.PassportStamps.Where(s=>s.FixtureId==match.Id && s.CharacterId==person.Id).ToArray();
        Assert.Equal(selection==0,party.Contains(person.Id));
        var roster=Assert.Single(end.MatchdayPlans,p=>p.FixtureId==match.Id).Outcome!;
        Assert.Empty(roster.LeftBehind);
        Assert.Equal(party.Count,roster.EligibleRoster);
        Assert.Equal(selection==0 ? 2 : 1,party.Count);
        Assert.Equal(selection==0 || personalTicket ? 1 : 0,stamps.Length);
        Assert.Equal(personalTicket,stamps.FirstOrDefault()?.PersonalTripId!=null);
        Assert.Equal(attachment,end.Career!.National);
        Assert.Equal(person.ClubAffinity,end.PrimaryClub(person.Id));
        Assert.Equal(world.Organizations[group].Members,end.Organizations[group].Members);
        Console.WriteLine($"NATIONAL_CHOICE side={selection} personal={personalTicket} group={party.Count} stamped={stamps.Length}");
    }

    [Fact]
    public void NationalChoice_requires_a_real_match_prior_to_a_ticket_and_respects_both_commitments()
    {
        var world=CampaignFactory.CreateNewCampaign(15);
        var group=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        var actor=world.Characters.Values.Single(c=>c.Name=="Mikhail Orlov");
        sim.BeginPersonalCareer(actor.Id);
        Assert.Null(sim.NationalOption(null));
        sim.SetPersonalMode(false);
        var national=sim.ArrangeInternationalProgram(group,InternationalProgramKind.NationalMatch);
        Assert.Null(sim.NationalOption(null));
        sim.SetPersonalMode(true);
        var early=sim.NationalOption(null)!;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.FollowNational(early));
        sim.BookPersonalTrip(national.FixtureId,PersonalTravel.HomeTicket);
        Assert.Null(sim.NationalOption(null));
        var loaded=CivicSave(world);
        Assert.Null(loaded.Career!.National);
        Assert.Single(loaded.Career.Trips);
    }

    [Fact]
    public void NationalChoice_rejects_rewritten_team_private_audience_and_conflicting_group_participation()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var group=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        var program=sim.ArrangeInternationalProgram(group,InternationalProgramKind.NationalMatch);
        var fixture=world.Fixtures.Single(f=>f.Id==program.FixtureId);
        sim.ConfirmMatchdayPlan(group,fixture.Id,MatchdayPlanCatalog.NationalStand);
        var fan=world.Characters.Values.Single(c=>c.Name=="Aida Karimova");
        sim.BeginPersonalCareer(fan.Id);
        var choice=sim.FollowNational(sim.NationalOption(fixture.HomeClubId)!);
        sim.AdvanceTo(fixture.Date);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var contents=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Party","Lost","Fixture","Side","Agreement","Public","Late","Duplicate"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(114,j["FormatVersion"]!.GetValue<int>());
                var career=j["PersonalCareer"]!;
                var item=career["National"]!;
                var proof=j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<string>()==choice.Note.Value.ToString())!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=113;break;
                    case "Party":
                        var other=choice with {Team=fixture.AwayClubId};
                        item["Team"]!["Value"]=fixture.AwayClubId.Value;
                        proof["Description"]=other.Caption(world);
                        proof["RelatedEntityIds"]![3]=fixture.AwayClubId.Value;
                        break;
                    case "Lost":career["National"]=null;break;
                    case "Fixture":item["Fixture"]!["Value"]=fan.ClubAffinity.Value;break;
                    case "Side":item["Team"]!["Value"]=fan.ClubAffinity.Value;break;
                    case "Agreement":item["Agreement"]!["Value"]=choice.Note.Value;break;
                    case "Public":proof["RestrictedTo"]=null;break;
                    case "Late":item["Day"]=fixture.Date.ToString("yyyy-MM-dd");break;
                    default:j["History"]!.AsArray().Add(proof.DeepClone());break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void NationalChoice_a_third_country_follower_can_travel_without_changing_citizenship_or_club()
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(15);
        var group=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        var union=InternationalExchangeCatalogue.BreakwaterUnion;
        sim.ArrangeInternationalProgram(group,InternationalProgramKind.HostExchange,union);
        var program=sim.ArrangeInternationalProgram(group,InternationalProgramKind.NationalMatch);
        var game=world.Fixtures.Single(f=>f.Id==program.FixtureId);
        var person=world.Characters[world.Organizations[union].LeaderId!.Value];
        Assert.NotEqual(world.CountryOf(person.ClubAffinity)!.Id,world.CountryOf(game.AwayClubId)!.Id);
        Assert.NotEqual(world.CountryOf(person.ClubAffinity)!.Id,world.CountryOf(game.HomeClubId)!.Id);
        sim.BeginPersonalCareer(person.Id);
        Assert.DoesNotContain(sim.UpcomingPersonalFixtures(),f=>f.Id==game.Id);
        Assert.Empty(sim.PersonalTripOffers(game.Id));
        sim.FollowNational(sim.NationalOption(game.AwayClubId)!);
        Assert.Contains(sim.UpcomingPersonalFixtures(),f=>f.Id==game.Id);
        Assert.All(sim.PersonalTripOffers(game.Id),o=>Assert.NotEqual(PersonalTravel.HomeTicket,o.Travel));
        sim.BookPersonalTrip(game.Id,PersonalTravel.AwayExpress);
        var next=CivicSave(world);
        new CampaignSimulator(next).AdvanceTo(game.Date);
        var end=CivicSave(next);
        Assert.Equal(person.ClubAffinity,end.PrimaryClub(person.Id));
        Assert.Null(end.Career!.Identity);
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(end.Career.Trips).Result);
        Assert.Equal(MatchdayVenue.Away,Assert.Single(end.PassportStamps,s=>s.CharacterId==person.Id).Venue);
    }
}
