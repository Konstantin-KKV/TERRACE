using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Alternate_spellings_follow_the_reader_and_the_date_but_not_the_public_signature()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(world);
        play.BeginPersonalCareer(Nikita);
        play.SetSupporterIdentity(new(["A","B"],["Hills","Port"],["Italian"],""));
        play.SetSignature("Pier",true);
        var club=world.PrimaryClub(Nikita);
        var person=world.Characters[Nikita];
        var first=new PersonalNames("Áron","Nagy","Port"){FamilyFirst=true,InEnglish="Aron Nagy",InRussian="Арон Надь"};
        play.DescribeSelf(SelfDescription.Blank with {PrivateNames=first});
        var old=world.Career!.Descriptions![0].Entry(world.Career).Id;
        Assert.Equal("Nagy Áron",world.Career.PersonalLabel(person));
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        var second=first with {InEnglish=null,InRussian="Надь Арон"};
        play.DescribeSelf(world.Career.CurrentDescription with {PrivateNames=second});
        var copy=CivicSave(world);
        var player=CampaignSimulator.ForLivePilot(copy);
        var dates=player.BiographyOf(Nikita);
        Assert.Equal("Aron Nagy",dates[old].Names!.ForReader(false));
        Assert.Equal("Арон Надь",dates[old].Names!.ForReader(true));
        Assert.Equal("Надь Арон",copy.Career!.PersonalLabel(person,true));
        Assert.Equal("Nagy Áron",copy.Career.PersonalLabel(person,false));
        Assert.Equal(copy.Characters[Mikhail].Name,copy.Career.PersonalLabel(copy.Characters[Mikhail],true));
        Assert.Equal("Pier",copy.Career.CurrentName!.Nickname);
        Assert.Equal(person.Name,copy.Characters[Nikita].Name);
        Assert.Equal(club,copy.PrimaryClub(Nikita));
        Assert.Equal(["A","B"],copy.Career.Identity!.Citizenships);
        Assert.Empty(player.IntroductionOf(Nikita).Views);
        Assert.Empty(player.IntroductionOf(Nikita).Cultures);
        player.DescribeSelf(copy.Career.CurrentDescription with {PrivateNames=null});
        var hidden=CivicSave(copy);
        Assert.Equal(person.Name,hidden.Career!.PersonalLabel(person,true));
        Assert.Equal(first,hidden.Career.Descriptions![0].Description!.PrivateNames);
    }

    [Fact]
    public void Alternate_spellings_accept_mononyms_particles_and_combining_marks_without_guessing_an_order()
    {
        Assert.True(new PersonalNames("Renée","",""){InRussian="Рене"}.Valid());
        Assert.True(new PersonalNames("Jose\u0301","de la Cruz",""){InRussian="Хосе де ла Крус"}.Valid());
        Assert.True(new PersonalNames("","O’Neill",""){InEnglish="O'Neill"}.Valid());
        Assert.False(new PersonalNames("","","Port"){InEnglish="Someone"}.Valid());
        Assert.False(new PersonalNames("Renée","",""){FamilyFirst=true}.Valid());
        foreach(var bad in new[]{""," A","B ","123","A\nB","A\u202EB",new string('Z',74)})
            Assert.False(new PersonalNames("A","B",""){InEnglish=bad}.Valid());
    }

    [Fact]
    public void Alternate_spellings_cannot_be_substituted_on_an_earlier_page_or_smuggled_into_an_old_save()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita);
        sim.DescribeSelf(SelfDescription.Blank with {PrivateNames=new("Dara","Ng",""){InRussian="Дара Нг"}});
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var j=JsonNode.Parse(text)!;
                Assert.Equal(217,j["FormatVersion"]!.GetValue<int>());
                edit(j,j["PersonalCareer"]!["Descriptions"]![0]!["Description"]!["PrivateNames"]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=216);
            Reject((_,n)=>n["FamilyFirst"]=true);
            Reject((_,n)=>n["InRussian"]="Someone");
            Reject((_,n)=>n["InEnglish"]="\u200B");
        });
    }
}
