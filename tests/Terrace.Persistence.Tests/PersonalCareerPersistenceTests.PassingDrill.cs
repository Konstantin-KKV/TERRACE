using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(OralEdition.CoEdited,1)]
    [InlineData(OralEdition.Parallel,8)]
    [InlineData(OralEdition.Parallel,0)]
    public void Haifa_reading_and_rehearsal_compete_for_one_copy(OralEdition edition,int offset)
    {
        var g=EditorialRegister.Group(1401);
        var w=TwoLanguageTable(1401);
        var day=w.CurrentDate;
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["עברית","العربية"],""));
        var leaf=sim.RecordInterview(sim.InterviewOffer(edition)!);
        sim.SetSupporterIdentity(null);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var actors=new[]{leaf.Host,leaf.Partner!.Value,leaf.Editor};
        var when=day.AddDays(13);
        const CommunityEventKind cup=CommunityEventKind.Tournament;
        const CommunityEventKind culture=CommunityEventKind.Culture;
        var available=sim.CityCalendar(g,14).Where(t=>OralLeaf.Thursday(t.Activity,t.Day)).ToArray();
        Assert.Equal(new[]{day.AddDays(1),day.AddDays(8)},available.Select(t=>t.Day));
        Assert.Equal(0,leaf.Contribution(w,cup,when,g,actors));
        Assert.Equal(2,leaf.Contribution(w,culture,when,g,actors));
        if(offset>0)
        {
            sim.AdvanceTo(day.AddDays(offset));
            var slot=sim.PreviewCitySession(g,CityActivity.Training,w.CurrentDate);
            Assert.Null(slot.Block);
            var cash=w.PersonalBalance(leaf.Editor);
            var treasury=w.Organizations[g].Cash;
            var hours=sim.PersonalFreeHours(w.CurrentDate);
            Assert.Throws<InvalidOperationException>(()=>sim.AttendCitySession(slot with {Crew=[leaf.Host]}));
            var visit=sim.AttendCitySession(slot);
            Assert.Equal(2,visit.Participants.Count);
            Assert.Equal(cash-slot.Cost,w.PersonalBalance(leaf.Editor));
            Assert.Equal(treasury,w.Organizations[g].Cash);
            Assert.Equal(hours-2,sim.PersonalFreeHours(w.CurrentDate));
            Assert.Throws<InvalidOperationException>(()=>sim.AttendCitySession(slot));
            w=CoastsLoad(w);
            sim=CampaignSimulator.ForLivePilot(w);
            Assert.Equal(visit.Receipt,leaf.Drill(w)!.Receipt);
            Assert.Null(OralLeaf.PassingOffer(w,g,CityActivity.Training,w.CurrentDate.AddDays(7)));
            Assert.Equal(0,leaf.Contribution(w,culture,when,g,actors));
            Assert.Equal(2,leaf.Contribution(w,cup,day.AddDays(42),g,actors));
            Assert.Equal(0,leaf.Contribution(w,cup,day.AddDays(43),g,actors));
            foreach(var missing in actors)
                Assert.Equal(0,leaf.Contribution(w,cup,when,g,actors.Where(id=>id!=missing).ToArray()));
        }
        else
        {
            sim.SetPersonalMode(false);
            sim.ScheduleCommunityEvent(g,culture,CommunityEventScale.Local,day.AddDays(4),null);
            sim.AdvanceTo(day.AddDays(4));
            Assert.NotNull(leaf.FirstReading(w));
            Assert.Null(OralLeaf.PassingOffer(w,g,CityActivity.Training,day.AddDays(8)));
            sim.SetPersonalMode(true);
        }
        sim.SetPersonalMode(false);
        var preview=sim.PreviewCommunityEvent(g,cup,CommunityEventScale.Local,when);
        Assert.Equal(offset>0?2:0,preview.PassingBonus);
        var match=sim.ScheduleCommunityEvent(g,cup,CommunityEventScale.Local,when,null);
        sim.AdvanceTo(when);
        w=CoastsLoad(w);
        var played=w.CommunityEvents.Single(e=>e.Id==match.Id);
        var result=played.Outcome!;
        Assert.Equal(preview.EstimatedImpact,result.Impact);
        Assert.Equal(preview.ExpectedPlace,result.TournamentPlace);
        Assert.Equal(offset>0,leaf.PassingCup(w)?.Id==match.Id);
        Assert.Equal(offset==0,leaf.FirstReading(w)!=null);
        Assert.Equal(0,leaf.Contribution(w,cup,day.AddDays(21),g,actors));
        Assert.Single(w.Transactions,t=>t.Id==played.TransactionId && t.Amount==-65);
        Console.WriteLine($"PASSING {edition} offset={offset} impact={result.Impact} place={result.TournamentPlace}");
        if(offset==0)return;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(148,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=147);
            Reject(j=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==OralLeaf.UseEvidence)!["Type"]="Other");
            Reject(j=>j["CommunityEvents"]!.AsArray().Single(e=>e!["Id"]!.GetValue<Guid>()==match.Id.Value)!["Outcome"]!["Impact"]=77);
            Reject(j=>j["PersonalCareer"]!["CityVisits"]![1]!["Participants"]![1]!["Value"]=leaf.Editor.Value);
        });
        sim=CampaignSimulator.ForLivePilot(w);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(match.Id,leaf.PassingCup(w)!.Id);
        Assert.Equal(2,w.History.Count(h=>h.Type==OralLeaf.UseEvidence));
    }

    [Theory]
    [InlineData(1401,OralEdition.Shared)]
    [InlineData(1401,OralEdition.Notebook)]
    [InlineData(1402,OralEdition.Parallel)]
    public void A_thursday_drill_needs_the_local_two_language_sheet(int slot,OralEdition edition)
    {
        var w=TwoLanguageTable(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["עברית","العربية"],""));
        var p=sim.RecordInterview(sim.InterviewOffer(edition)!);
        Assert.Equal(CityBlock.Closed,sim.PreviewCitySession(p.Group,CityActivity.Training,w.CurrentDate.AddDays(1)).Block);
        Assert.Null(p.Drill(CoastsLoad(w)));
    }
}
