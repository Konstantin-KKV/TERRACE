using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ChannelTable(int slot)
    {
        var g=EditorialRegister.Group(slot);
        var key=slot>=700 ? CircuitStarts.NorthernIreland : CircuitStarts.Scotland;
        var w=CircuitStarts.CreateCountry(key,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var editor=w.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        Assert.NotEmpty(sim.IntroductionOf(editor).Cultures);
        sim.BeginPersonalCareer(editor);
        Assert.Null(NeighbourhoodVoices.Public(w,editor));
        Assert.Empty(sim.IntroductionOf(editor).Cultures);
        sim.AttendCitySession(sim.PreviewCitySession(g,CityActivity.PrintTable,w.CurrentDate));
        return CoastsLoad(w);
    }

    [Theory]
    [InlineData(601,OralEdition.ParcelList,CommunityEventKind.Charity,3,"Gàidhlig")]
    [InlineData(701,OralEdition.SeparateSlips,CommunityEventKind.Culture,6,"Gaeilge")]
    public void Channel_local_editions_age_out_and_rewards_remain_with_the_actual_event(
        int slot,OralEdition choice,CommunityEventKind kind,int fee,string language)
    {
        var w=ChannelTable(slot);
        var g=EditorialRegister.Group(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        var day=w.CurrentDate;
        var actor=w.Career!.CharacterId;
        var quote=sim.InterviewOffer(choice);
        Assert.NotNull(quote);
        Assert.NotNull(sim.InterviewOffer(OralEdition.Shared));
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        var other=slot==601 ? OralEdition.SeparateSlips : OralEdition.ParcelList;
        Assert.Null(sim.InterviewOffer(other));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(quote with { Edition=other }));
        Assert.Null(sim.CityReply(quote.Work.Visit));
        Assert.Contains(language,NeighbourhoodVoices.OfferedTerms(w.CircuitOrigin!.Key,true));
        var host=quote.Work.Visit.Host;
        var guest=quote.Partner!.Value;
        Assert.NotEqual(NeighbourhoodVoices.Public(w,host)!.NationalIdentity,NeighbourhoodVoices.Public(w,guest)!.NationalIdentity);
        sim.SetSupporterIdentity(new(["Ireland","United Kingdom"],["Orkney"],[language],""));
        Assert.Equal(quote,sim.InterviewOffer(choice));
        var before=w.PersonalBalance(actor);
        var cash=w.Organizations[g].Cash;
        var leaf=sim.RecordInterview(quote);
        Assert.Equal(before-fee-quote.Work.Cost,w.PersonalBalance(actor));
        Assert.Equal(cash,w.Organizations[g].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(quote));
        var bonus=slot==601 ? 4 : 2;
        var limit=day.AddDays(leaf.Lifetime());
        Assert.Equal(bonus,leaf.Contribution(w,kind,limit,g,[host,guest]));
        Assert.Equal(slot==601?0:1,leaf.Contribution(w,kind,limit,g,[guest]));
        Assert.Equal(0,leaf.Contribution(w,kind,day,g,[host,guest]));
        Assert.Equal(0,leaf.Contribution(w,kind,limit.AddDays(1),g,[host,guest]));
        Assert.Equal(0,leaf.Contribution(w,kind,limit,EditorialRegister.Group(slot+1),[host,guest]));
        Assert.Equal(0,leaf.Contribution(w,kind==CommunityEventKind.Culture?CommunityEventKind.Charity:CommunityEventKind.Culture,
            limit,g,[host,guest]));
        sim.SetPersonalMode(false);
        var use=day.AddDays(4);
        var view=sim.PreviewCommunityEvent(g,kind,CommunityEventScale.Local,use);
        Assert.Equal(choice,view.Edition);
        Assert.Equal(slot==601?4:0,view.ParcelsFromList);
        Assert.Equal(slot==701?2:0,view.StoriesFromInterviews);
        var id=sim.ScheduleCommunityEvent(g,kind,CommunityEventScale.Local,use,null).Id;
        sim.AdvanceTo(use);
        Assert.Equal(view.EstimatedImpact,leaf.FirstUse(w,host)!.Outcome!.Impact);
        Assert.Equal(id,leaf.FirstUse(w,guest)!.Id);
        Assert.Null(sim.PreviewCommunityEvent(g,kind,CommunityEventScale.Local,use.AddDays(6)).Edition);
        Assert.Empty(Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence).RestrictedTo!);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(leaf,Assert.Single(w.Career!.OralHistory!));
        Assert.Equal(id,leaf.FirstUse(w,host)!.Id);
        Assert.Equal(id,leaf.FirstUse(w,guest)!.Id);
        Assert.Single(w.Transactions,t=>t.Id==leaf.Payment);
        Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence);
    }

    [Theory]
    [InlineData(602)]
    [InlineData(702)]
    public void Channel_no_editions_without_speakers_and_consent(int slot)
    {
        var w=ChannelTable(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        var only=Assert.Single(Enum.GetValues<OralEdition>(),e=>sim.InterviewOffer(e)!=null);
        Assert.Equal(OralEdition.Notebook,only);
        var leaf=sim.RecordInterview(sim.InterviewOffer(only)!);
        Assert.Null(leaf.Payment);
        Assert.Null(leaf.Partner);
        Assert.Equal(leaf,Assert.Single(CoastsLoad(w).Career!.OralHistory!));
    }

    [Fact]
    public void Belfast_late_reader_keeps_their_slip_after_a_missed_evening()
    {
        var w=ChannelTable(701);
        var sim=CampaignSimulator.ForLivePilot(w);
        var p=sim.RecordInterview(sim.InterviewOffer(OralEdition.SeparateSlips)!);
        var second=p.Partner!.Value;
        var group=w.Organizations[p.Group];
        sim.SetPersonalMode(false);
        var firstDate=w.CurrentDate.AddDays(3);
        var first=sim.ScheduleCommunityEvent(p.Group,CommunityEventKind.Culture,CommunityEventScale.Local,firstDate,null);
        var status=group.Members[second];
        group.Members[second]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(firstDate);
        Assert.Equal(first.Id,p.FirstUse(w,p.Host)!.Id);
        Assert.Null(p.FirstUse(w,second));
        group.Members[second]=status;
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var next=firstDate.AddDays(7);
        Assert.Equal(1,sim.PreviewCommunityEvent(p.Group,CommunityEventKind.Culture,CommunityEventScale.Local,next).StoriesFromInterviews);
        var later=sim.ScheduleCommunityEvent(p.Group,CommunityEventKind.Culture,CommunityEventScale.Local,next,null);
        sim.AdvanceTo(next);
        w=CoastsLoad(w);
        Assert.Equal(first.Id,p.FirstUse(w,p.Host)!.Id);
        Assert.Equal(later.Id,p.FirstUse(w,second)!.Id);
        Assert.Equal(2,w.History.Count(e=>e.Type==OralLeaf.UseEvidence));
        Assert.Equal(0,p.Contribution(w,CommunityEventKind.Culture,next.AddDays(1),p.Group,[p.Host,second]));
    }

    [Fact]
    public void Glasgow_list_rejects_relabelled_print_inflated_credit_missing_or_public_receipt()
    {
        var w=ChannelTable(601);
        var sim=CampaignSimulator.ForLivePilot(w);
        var p=sim.RecordInterview(sim.InterviewOffer(OralEdition.ParcelList)!);
        sim.SetPersonalMode(false);
        var date=p.Day.AddDays(4);
        var drive=sim.ScheduleCommunityEvent(p.Group,CommunityEventKind.Charity,CommunityEventScale.Local,date,null);
        sim.AdvanceTo(date);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(133,j["FormatVersion"]!.GetValue<int>());
                change(j,j["History"]!.AsArray().Single(e=>e!["Type"]!.GetValue<string>()==OralLeaf.UseEvidence)!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=132);
            Reject((j,_)=>j["PersonalCareer"]!["OralHistory"]![0]!["Edition"]=4);
            Reject((j,_)=>j["CommunityEvents"]!.AsArray().Single(e=>e!["Id"]!.GetValue<Guid>()==drive.Id.Value)!["Outcome"]!["Impact"]=99);
            Reject((_,note)=>note["RestrictedTo"]=null);
            Reject((j,note)=>j["History"]!.AsArray().Remove(note));
        });
    }
}
