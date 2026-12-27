using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Former_homes_do_not_confer_rights_or_erase_a_real_move_and_multiple_citizenships()
    {
        var world=AddressOpening();
        var sim=CampaignSimulator.ForLivePilot(world);
        var before=sim.PreviewHouseholdMove()!;
        var team=world.PrimaryClub(Commuter);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(Commuter);
        var stamps=world.PassportStamps.ToArray();
        sim.SetSupporterIdentity(new(["France","Brazil"],["Brittany","Bahia"],["Italian"],""));
        FormerHome[] homes=[new(2004,2008,"Recife","Brazil"),new(2011,2018,"Brest","France")];
        var terms=SelfDescription.Blank with {OriginCountry="Brazil",Birthplace="Salvador",
            PreviousHomes=homes,Region="Quays",SharePlace=true};
        sim.DescribeSelf(terms);
        Assert.Throws<InvalidOperationException>(()=>sim.DescribeSelf(terms with {PreviousHomes=[..homes]}));
        homes[0]=new(2010,2018,"Moscow","Russia");
        Assert.Equal("Recife",world.Career!.CurrentDescription.PreviousHomes![0].City);
        Assert.Equal(before,sim.PreviewHouseholdMove());
        Assert.Equal(stamps,world.PassportStamps);
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash,world.PersonalBalance(Commuter));
        Assert.Equal("Kalinovka",world.Characters[Commuter].Locality);
        var move=sim.MoveHousehold(before);
        var saved=AddressReload(world);
        var career=saved.Career!;
        var restored=CampaignSimulator.ForLivePilot(saved);
        var intro=restored.IntroductionOf(Commuter);
        Assert.Equal("Quays",intro.Region);
        Assert.Empty(intro.Cultures);
        Assert.Empty(intro.Languages);
        Assert.Equal(["France","Brazil"],career.Identity!.Citizenships);
        Assert.Equal(["Brittany","Bahia"],career.Identity.Ancestries);
        Assert.Equal("Salvador",career.CurrentDescription.Birthplace);
        Assert.Equal("Brazil",career.CurrentDescription.OriginCountry);
        Assert.Equal("Moscow",saved.Characters[Commuter].Locality);
        Assert.Equal(team,saved.PrimaryClub(Commuter));
        var diary=restored.BiographyOf(Commuter);
        Assert.Equal("Kalinovka",diary[career.Descriptions!.Single().Entry(career).Id].Residence);
        Assert.Equal("Moscow",diary[move.Record].Residence);
        restored.DescribeSelf(career.CurrentDescription with {PreviousHomes=null,OriginCountry=null});
        var updated=AddressReload(saved).Career!;
        Assert.Null(updated.CurrentDescription.PreviousHomes);
        Assert.Equal("Brest",updated.Descriptions!.First().Description!.PreviousHomes![1].City);
        Assert.Equal(move,updated.Moves!.Single());
    }

    [Fact]
    public void Former_homes_require_separate_years_before_career_and_reject_changed_private_records()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        void Refuse(params FormerHome[] homes)=>Assert.Throws<InvalidOperationException>(()=>
            sim.DescribeSelf(SelfDescription.Blank with {PreviousHomes=homes}));
        Refuse();
        Refuse(new FormerHome(1900,2019,"City","Country"));
        Refuse(new FormerHome(2020,2026,"City","Country"));
        Refuse(new FormerHome(2021,2020,"City","Country"));
        Refuse(new FormerHome(2020,2021,"","Country"));
        Refuse(new FormerHome(2020,2021,"City","A"),new FormerHome(2021,2023,"Town","B"));
        Refuse(new FormerHome(2020,2021,"City","A"),new FormerHome(2018,2019,"Town","B"));
        Assert.Null(world.Career!.Descriptions);
        sim.DescribeSelf(SelfDescription.Blank with {PreviousHomes=[new(2018,2020,"Napoli","Italy")]});
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(text)!;
                Assert.Equal(190,j["FormatVersion"]!.GetValue<int>());
                change(j,j["PersonalCareer"]!["Descriptions"]![0]!["Description"]!["PreviousHomes"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=189);
            Reject((_,home)=>home["City"]="Roma");
            Reject((_,home)=>home["Until"]=2030);
        });
    }
}
