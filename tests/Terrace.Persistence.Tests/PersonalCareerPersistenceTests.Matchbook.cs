using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(14828,709717,702550,"Донецьк",PoliticalLife.Neutral)]
    [InlineData(14941,702658,703448,"Lugansk",PoliticalLife.Involved)]
    [InlineData(14828,709717,702550,"Донецк",PoliticalLife.Independent)]
    [InlineData(14941,702658,703448,"Луганськ",PoliticalLife.Undecided)]
    public void Matchbook_does_not_assign_allegiance_or_award_a_visit(int number,int origin,int eventTown,string name,PoliticalLife stance)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.SetSupporterIdentity(new(["East","West"],["Home"],["Deutsch","Русский"],""));
        var book = Matchbook.First;
        var person = world.Characters[Nikita];
        var first = world.Career!;
        var on = world.CurrentDate;
        var group = world.SelectedOrganizationId!.Value;
        var funds = world.Organizations[group].Cash;
        var money = world.PersonalBalance(Nikita);
        var hours = sim.PersonalFreeHours(on);
        var card = SelfDescription.Blank with { BirthCity=book.City(origin).Id, Birthplace=name, Politics=stance };
        sim.DescribeSelf(card);
        Assert.Throws<InvalidOperationException>(() => sim.DescribeSelf(card with {BirthCity=book.City(eventTown).Id}));
        Assert.Equal(PoliticalLife.Unspecified,sim.IntroductionOf(Nikita).Politics);
        Assert.Empty(sim.IntroductionOf(Nikita).Region);
        Assert.Throws<InvalidOperationException>(() => sim.StudyMatchReport(number,book.City(origin).Id));
        Assert.Throws<InvalidOperationException>(() => sim.StudyMatchReport(999,book.City(eventTown).Id));
        Assert.Equal(money,world.PersonalBalance(Nikita));
        Assert.Equal(hours,sim.PersonalFreeHours(on));
        sim.StudyMatchReport(number,book.City(eventTown).Id);
        Assert.Equal(money-12,world.PersonalBalance(Nikita));
        Assert.Equal(hours-3,sim.PersonalFreeHours(on));
        Assert.Equal(1,first.EducationSessions);
        Assert.Empty(first.Trips);
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(PersonalActionKind.Study));
        world = CoastsLoad(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(funds,world.Organizations[group].Cash);
        Assert.Equal(card.BirthCity,world.Career!.CurrentDescription.BirthCity);
        Assert.Equal(stance,world.Career.CurrentDescription.Politics);
        Assert.Equal(name,world.Career.CurrentDescription.Birthplace);
        Assert.Equal(["East","West"],world.Career.Identity!.Citizenships);
        Assert.Equal(person.Locality,world.Characters[Nikita].Locality);
        Assert.Equal(person.ClubAffinity,world.Characters[Nikita].ClubAffinity);
        Assert.DoesNotContain(book.City(origin).Id,world.Cities.Keys);
        Assert.Empty(sim.PersonalHistory(Mikhail));
        sim.AdvanceTo(on.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => sim.StudyMatchReport(number,book.City(eventTown).Id));
        var other = book.Reports.Single(r => r.Number != number);
        sim.StudyMatchReport(other.Number,book.City(other.Venue).Id);
        sim.AdvanceTo(on.AddDays(2));
        sim.DoPersonalActivity(PersonalActionKind.Study);
        sim.DescribeSelf(card with {BirthCity=null,Birthplace="Home"});
        world = CoastsLoad(world);
        Assert.Null(world.Career!.CurrentDescription.BirthCity);
        Assert.Equal(card.BirthCity,world.Career.Descriptions![0].Description!.BirthCity);
        Assert.Equal(3,world.Career.EducationSessions);
        Assert.Contains(CharacterSkill.Logistics,world.Characters[Nikita].Skills);
        Assert.Equal(2,world.Career.Activities.Count(a => a.ReportNumber != null));
        Assert.Equal(money-36,world.PersonalBalance(Nikita));
        Assert.Empty(world.Career.Trips);
    }

    [Fact]
    public void Matchbook_text_alone_is_never_geocoded_and_does_not_upgrade_a_save()
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.DescribeSelf(SelfDescription.Blank with {Birthplace="Луганск"});
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var data = File.ReadAllText(path);
            Assert.Equal(57,JsonNode.Parse(data)!["FormatVersion"]!.GetValue<int>());
            Assert.DoesNotContain("BirthCity",data);
            Assert.Null(store.Load(path).Career!.CurrentDescription.BirthCity);
        });
    }

    [Fact]
    public void Matchbook_rejects_mismatched_cities_reused_lessons_and_forged_invoices()
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var town = Matchbook.First.City(709717);
        sim.DescribeSelf(SelfDescription.Blank with {Birthplace=town.Name,BirthCity=town.Id});
        sim.StudyMatchReport(14828,Matchbook.First.City(702550).Id);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var j = JsonNode.Parse(original)!;
                Assert.Equal(119,j["FormatVersion"]!.GetValue<int>());
                var c = j["PersonalCareer"]!;
                change(j,c["Descriptions"]![0]!["Description"]!,c["Activities"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((j,_,_)=>j["FormatVersion"]=118);
            Reject((_,d,_)=>d["Birthplace"]="Kyiv");
            Reject((_,d,_)=>d["BirthCity"]=null);
            Reject((_,_,a)=>a["ReportNumber"]=null);
            Reject((_,_,a)=>a["ReportNumber"]=14941);
            Reject((_,_,a)=>a["Hours"]=1);
            Reject((j,_,_)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()=="PersonalActivity")!["RestrictedTo"]=null);
            Reject((j,_,_)=>j["Transactions"]!.AsArray().First(t=>t!["Category"]!.GetValue<string>()=="Personal: Study logistics")!["Destination"]="Other");
        });
        var book=Matchbook.First;
        Assert.Throws<InvalidDataException>(()=>(book with {Reports=[book.Reports[0],book.Reports[1] with {Venue=0}]}).Validate());
        Assert.Throws<InvalidDataException>(()=>(book with {Clubs=[book.Clubs[0] with {Association="UA"},book.Clubs[1]]}).Validate());
    }
}
