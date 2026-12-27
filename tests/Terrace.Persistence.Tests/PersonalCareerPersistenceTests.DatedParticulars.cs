using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Private_particulars_use_the_selected_event_not_the_final_record_of_that_day()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var career=world.Career!;
        Assert.Throws<InvalidOperationException>(()=>sim.KeepPrivateParticulars(true));
        var old=new SupporterIdentity(["North","Юг"],["Hills"],["English"],"");
        sim.SetSupporterIdentity(old);
        Assert.Null(career.Descriptions);
        var self=SelfDescription.Blank with {Birthplace="Warsaw",Nationality="Union",Region="Quay",Cultures=["Port","Canal"]};
        sim.DescribeSelf(self);
        var birth=career.Descriptions!.Last().Entry(career).Id;
        sim.KeepPrivateParticulars(true);
        var origin=career.Descriptions!.Last().Entry(career).Id;
        Assert.Throws<InvalidOperationException>(()=>sim.KeepPrivateParticulars(true));
        sim.SetProfileSharing(new([],[]){Citizenships=["North"],Cultures=["Canal"]});
        var first=new Conviction(CivicTopic.RegionalAutonomy,-2,Importance.High,Importance.Medium,Disclosure.Open);
        sim.ReflectOn(first);
        sim.SetSignature("Pier",true);
        var signature=career.CurrentName!.Entry(career).Id;
        var count=world.History.Count;
        sim.SetSupporterIdentity(old with {Languages=["Italian"],Appearance="Hat"});
        Assert.Equal(count,world.History.Count);
        sim.SetSupporterIdentity(old with {Citizenships=["South"],Ancestries=["East","West"]});
        sim.DescribeSelf(self with {Nationality="Second",Region="City",Cultures=["Harbour"]});
        Assert.Null(career.Sharing);
        sim.ReflectOn(first with {Value=1,Audience=Disclosure.Private});
        var privateNote=career.Descriptions!.Last().Entry(career).Id;
        sim.SetSupporterIdentity(null);
        var blank=career.Descriptions!.Last().Entry(career).Id;
        sim.KeepPrivateParticulars(false);
        var stop=career.Descriptions!.Last().Entry(career).Id;
        int n=career.Descriptions!.Count;
        sim.SetSupporterIdentity(old);
        Assert.Equal(n,career.Descriptions!.Count);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.KeepPrivateParticulars(true);
        var resume=career.Descriptions!.Last().Entry(career).Id;
        var restored=CivicSave(world);
        var play=CampaignSimulator.ForLivePilot(restored);
        var pages=play.BiographyOf(Nikita);
        DatedProfile Page(EventId id)=>play.PrivateProfileAt(Nikita,pages[id])!;
        Assert.Null(play.PrivateProfileAt(Nikita,pages[career.StartedId]));
        Assert.Null(play.PrivateProfileAt(Mikhail,pages[origin]));
        Assert.Null(Page(birth).Legal);
        Assert.Equal(["North","Юг"],Page(origin).Legal!.Particulars!.Citizenships);
        Assert.Empty(Page(origin).PublicStatements);
        Assert.Equal("Union",Page(signature).Description!.Description!.Nationality);
        Assert.Equal(["Hills"],Page(signature).Legal!.Particulars!.Ancestries);
        Assert.Equal(first,Assert.Single(Page(signature).PublicStatements).View);
        Assert.Equal("Second",Page(privateNote).Description!.Description!.Nationality);
        Assert.Equal(["South"],Page(privateNote).Legal!.Particulars!.Citizenships);
        Assert.Empty(Page(privateNote).PublicStatements);
        Assert.True(pages[signature].Day==pages[privateNote].Day && pages[signature].Order<pages[privateNote].Order);
        Assert.Empty(Page(blank).Legal!.Particulars!.Ancestries);
        Assert.Null(Page(stop).Legal);
        Assert.Equal(["North","Юг"],Page(resume).Legal!.Particulars!.Citizenships);
        Assert.True(pages[resume].Day>pages[stop].Day);
        Assert.Equal(pages[origin].Residence,pages[resume].Residence);
        Assert.Equal(pages[origin].Club,pages[resume].Club);
        Assert.Empty(play.IntroductionOf(Nikita).Views);
        Assert.Empty(play.IntroductionOf(Nikita).Citizenships);
        Assert.DoesNotContain(play.PersonalHistory(Mikhail),e=>e.Type==SelfRecord.Evidence);
    }

    [Fact]
    public void Private_particulars_reject_stale_current_facts_mixed_receipts_and_unmarked_upgrades()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.SetSupporterIdentity(new(["East"],["Port"],[],""));
        sim.KeepPrivateParticulars(true);
        sim.SetBookVisibility(new([],[]){Citizenships=["East"]});
        sim.DescribeSelf(SelfDescription.Blank with {Region="North"});
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var text=File.ReadAllText(path);
            Assert.Equal(["East"],store.Load(path).Career!.LastParticulars!.Citizenships);
            void Reject(Action<JsonNode,JsonNode,JsonNode> edit)
            {
                var node=JsonNode.Parse(text)!;
                Assert.Equal(214,node["FormatVersion"]!.GetValue<int>());
                var c=node["PersonalCareer"]!;
                edit(node,c,c["Descriptions"]![0]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_,_)=>node["FormatVersion"]=213);
            Reject((_,c,_)=>c["Identity"]!["Ancestries"]![0]="New");
            Reject((_,_,e)=>e["Particulars"]!["Citizenships"]![0]="New");
            Reject((_,_,e)=>e["Particulars"]!["Ancestries"]=null);
            Reject((_,_,e)=>e["Particulars"]!["Closed"]=true);
            Reject((_,c,e)=>e["Description"]=c["Descriptions"]![1]!["Description"]!.DeepClone());
            Reject((_,_,e)=>e["Particulars"]=null);
        });
    }
}
