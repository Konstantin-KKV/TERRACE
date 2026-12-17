using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(1301,1302,PressCredit.Shared,4)]
    [InlineData(1302,1301,PressCredit.Separate,2)]
    [InlineData(1321,1322,PressCredit.Separate,2)]
    [InlineData(1322,1321,PressCredit.Separate,2)]
    public void Gate_collection_uses_the_local_budget_one_time_and_preserves_a_restricted_proof(
        int host,int partner,PressCredit credit,int extra)
    {
        var g=EditorialRegister.Group(host);
        var p=EditorialRegister.Group(partner);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Italy,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(p,Assert.Single(sim.EditionPartners(g)));
        Assert.Null(sim.EditionOffer(g,EditorialRegister.Group(1303)));
        var a=w.Organizations[g].Cash;
        var b=w.Organizations[p].Cash;
        var offer=sim.EditionOffer(g,p)!;
        Assert.NotNull(offer);
        Assert.True(offer.CanPay);
        Assert.Equal(host<1321,offer.SharedAllowed);
        if(!offer.SharedAllowed)
            Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(offer,PressCredit.Shared));
        var deal=sim.PublishTogether(offer,credit);
        Assert.Equal(a-35,w.Organizations[g].Cash);
        Assert.Equal(b-35,w.Organizations[p].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(offer,credit));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(deal.On);
        var report=Assert.Single(w.TwinEditions);
        Assert.Equal(ReadingResult.Exchanged,report.Result);
        Assert.Equal(credit==PressCredit.Shared?4:2,sim.OrganizationRelationshipBetween(g,p)!.Trust);
        var day=deal.On.AddDays(6);
        var baseline=sim.PreviewCommunityEvent(g,CommunityEventKind.Charity,CommunityEventScale.Local,day.AddDays(23));
        Assert.Null(baseline.Collection);
        var quote=sim.PreviewCommunityEvent(g,CommunityEventKind.Charity,CommunityEventScale.Local,day);
        Assert.Equal(extra,quote.Collection!.Parcels);
        Assert.Equal(quote.EstimatedImpact,baseline.EstimatedImpact+extra);
        var before=w.Organizations[g].Cash;
        var drive=sim.ScheduleCommunityEvent(g,CommunityEventKind.Charity,CommunityEventScale.Local,day,null);
        Assert.Equal(before-60,w.Organizations[g].Cash);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(day);
        var box=w.CommunityEvents.Single(e=>e.Id==drive.Id);
        Assert.Equal(quote.EstimatedImpact,box.Outcome!.Impact);
        Assert.Equal(quote.Collection,GateCollection.At(w,box));
        var receipt=Assert.Single(w.History,h=>h.Type==GateCollection.Record);
        Assert.Equal(quote.Collection.Paper(box).Id,receipt.Id);
        Assert.Contains(report.Receipt!.Value.Value,receipt.RelatedEntityIds);
        Assert.Equal(new[]{g,p},receipt.RestrictedTo);
        Assert.Null(sim.HistoryTextFor(receipt.Id,EditorialRegister.Group(1303)));
        var duplicate=sim.PreviewCommunityEvent(g,CommunityEventKind.Charity,CommunityEventScale.Local,day.AddDays(6));
        Assert.Null(duplicate.Collection);
        if(host==1301)
        {
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(w,path);
                string json=File.ReadAllText(path);
                void Reject(Action<JsonNode> edit)
                {
                    var j=JsonNode.Parse(json)!;
                    Assert.Equal(146,j["FormatVersion"]!.GetValue<int>());
                    edit(j);
                    File.WriteAllText(path,j.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
                JsonNode Paper(JsonNode j)=>j["History"]!.AsArray().Single(h=>
                    h!["Type"]!.GetValue<string>()==GateCollection.Record)!;
                Reject(j=>j["FormatVersion"]=145);
                Reject(j=>Paper(j)["Description"]="invented");
                Reject(j=>Paper(j)["Type"]="Other");
                Reject(j=>j["CommunityEvents"]!.AsArray().Single(e=>e!["Id"]!.GetValue<Guid>()==box.Id.Value)!["Outcome"]!["Impact"]=99);
            });
        }
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(receipt.Id,Assert.Single(w.History,h=>h.Type==GateCollection.Record).Id);
        Assert.Equal(quote.Collection,GateCollection.At(w,w.CommunityEvents.Single(e=>e.Id==drive.Id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gate_collection_missing_editor_before_reading_or_before_distribution_earns_no_bonus(bool late)
    {
        var g=EditorialRegister.Group(1301);
        var p=EditorialRegister.Group(1302);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Italy,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var issue=sim.PublishTogether(sim.EditionOffer(g,p)!,PressCredit.Shared);
        if(!late) w.Organizations[p].Members[issue.Guest.Editor]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(issue.On);
        var day=issue.On.AddDays(4);
        var drive=sim.ScheduleCommunityEvent(g,CommunityEventKind.Charity,CommunityEventScale.Local,day,null);
        if(late) w.Organizations[g].Members[issue.Home.Editor]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(day);
        w=CoastsLoad(w);
        var result=w.CommunityEvents.Single(e=>e.Id==drive.Id);
        Assert.Equal(CommunityEventResult.Completed,result.Outcome!.Result);
        var sheet=GateCollection.At(w,result);
        if(late)
        {
            Assert.NotNull(sheet);
            Assert.False(sheet.EditorPresent);
            Assert.Equal(0,sheet.Parcels);
            Assert.Single(w.History,h=>h.Type==GateCollection.Record);
        }
        else
        {
            Assert.Null(sheet);
            Assert.Empty(w.History.Where(h=>h.Type==GateCollection.Record));
        }
    }

    [Fact]
    public void Gate_collection_derby_requires_repeated_recent_correspondence_and_a_vote()
    {
        var g=EditorialRegister.Group(1321);
        var p=EditorialRegister.Group(1322);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Italy,99,g);
        for(int i=0;i<2;i++)
        {
            var sim=CampaignSimulator.ForLivePilot(w);
            var offer=sim.EditionOffer(g,p)!;
            Assert.False(offer.SharedAllowed);
            var reading=sim.PublishTogether(offer,PressCredit.Separate);
            sim.AdvanceTo(reading.On.AddDays(28));
            w=CoastsLoad(w);
        }
        var game=CampaignSimulator.ForLivePilot(w);
        var now=game.EditionOffer(g,p)!;
        Assert.True(now.SharedAllowed);
        Assert.True(now.Link.Friends);
        game.AdvanceTo(now.On.AddDays(365));
        var expired=game.EditionOffer(g,p)!;
        Assert.True(expired.Link.Friends);
        Assert.False(expired.SharedAllowed);
        Assert.Equal(PressRhythm.Dormant,expired.Link.Rhythm);
        Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(now,PressCredit.Shared));
    }
}
