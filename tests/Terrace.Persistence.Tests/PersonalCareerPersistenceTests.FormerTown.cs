using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("Saint Petersburg","Russia",true)]
    [InlineData("Санкт-Петербург","Россия",true)]
    [InlineData("Saint Petersburg","Brazil",false)]
    [InlineData("Recife","Brazil",false)]
    public void Former_town_requires_both_real_matches_and_a_chosen_address_and_survives_later_corrections(
        string city,string country,bool eligible)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var actor=CampaignFactory.PilotVeraId;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(actor);
        var club=world.PrimaryClub(actor);
        sim.SetSupporterIdentity(new(["France","Brazil"],["Brittany","Bahia"],["Italian"],""));
        var before=SelfDescription.Blank with {PreviousHomes=[new(2004,2008,"Brest","France"),new(2011,2018,city,country)],
            Birthplace="Salvador",Cultures=["Harbour","Canal"],Region="Quays",OriginCountry="Brazil"};
        sim.DescribeSelf(before);
        var home=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        Assert.Null(sim.PreviewFormerTown(1));
        sim.AdvanceTo(home.Date.AddDays(1));
        Assert.Null(sim.PreviewFormerTown(2));
        Assert.Null(sim.PreviewFormerTown(-1));
        var stale=sim.PreviewFormerTown(0)!;
        sim.DescribeSelf(before with {Region="Island"});
        Assert.Throws<InvalidOperationException>(()=>sim.RecordClubOrigin(stale));
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var money=world.PersonalBalance(actor);
        var memory=sim.RecordClubOrigin(sim.PreviewFormerTown(1)!);
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(money,world.PersonalBalance(actor));
        Assert.Equal(city,memory.FormerTown!.Address(world.Career!)!.City);
        Assert.Empty(sim.OtherClubChoices());
        sim.DescribeSelf(before with {PreviousHomes=null});
        var away=sim.UpcomingPersonalFixtures().First();
        sim.CommitPersonalAwayDay(away.Id,AwayDayChoice.AtHome);
        var saved=CivicSave(world);
        var next=CampaignSimulator.ForLivePilot(saved);
        next.AdvanceTo(away.Date);
        Assert.Single(saved.PassportStamps,s=>s.CharacterId==actor);
        Assert.Null(saved.Career!.OtherClubs);
        Assert.Equal(club,saved.PrimaryClub(actor));
        Assert.Equal(["France","Brazil"],saved.Career.Identity!.Citizenships);
        Assert.Equal(["Harbour","Canal"],saved.Career.CurrentDescription.Cultures);
        Assert.Equal("Kalinovka",saved.Characters[actor].Locality);
        if (!eligible) {Assert.Empty(next.OtherClubChoices());return;}
        var second=Assert.Single(next.OtherClubChoices());
        Assert.Equal(away.HomeClubId,second.Team);
        Assert.Equal(memory.Record,second.Choice!.FamilyStory);
        next.RecordClubChoice(second.Choice);
        var sale=Assert.Single(next.OtherClubChoices());
        next.VisitOtherClub(sale);
        next.AdvanceTo(sale.Next!.Date);
        var final=CivicSave(saved);
        Assert.Equal(club,final.PrimaryClub(actor));
        Assert.Equal(2,final.PassportStamps.Count(s=>s.CharacterId==actor));
        Assert.DoesNotContain(final.PassportStamps,s=>s.CharacterId==actor && s.FixtureId==away.Id);
        Assert.Null(final.Career!.CurrentDescription.PreviousHomes);
        Assert.Equal(city,final.Career.Origin!.FormerTown!.Address(final.Career)!.City);
    }

    [Fact]
    public void Former_town_rejects_changes_to_the_source_page_ordinal_and_missing_format()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(CampaignFactory.PilotVeraId);
        sim.DescribeSelf(SelfDescription.Blank with {PreviousHomes=[new(2005,2016,"Saint Petersburg","Russia")]});
        var game=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.RecordClubOrigin(sim.PreviewFormerTown(0)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var j=JsonNode.Parse(text)!;
                Assert.Equal(218,j["FormatVersion"]!.GetValue<int>());
                edit(j,j["PersonalCareer"]!["Origin"]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=190);
            Reject((_,s)=>s["FormerTown"]!["Index"]=1);
            Reject((_,s)=>s["FormerTown"]!["Page"]=s["Home"]!.DeepClone());
            Reject((_,s)=>s["Reason"]=1);
            Reject((_,s)=>s["FormerTown"]=null);
        });
    }
}
