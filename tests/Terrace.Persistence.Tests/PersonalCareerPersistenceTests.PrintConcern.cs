using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("readers")]
    [InlineData("trusted")]
    [InlineData("rule")]
    [InlineData("private")]
    public void Print_response_only_a_public_delivery_reaches_other_desks(string scenario)
    {
        var (world,game,design,home)=Hearing();
        ResolveMandate(world,game,false);
        foreach(var step in new[]{MotifMotion.Submit,MotifMotion.Civic})
            game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,step)!);
        game.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        game.AdvanceTo(home.Date);
        Assert.Null(PrintConcern.Report(world,PrintGroup,home.Date));
        game.AdvanceTo(home.Date.AddDays(1));
        var display=world.Choreographies.Single(c=>c.OrganizationId==PrintGroup).Outcome!.HistoryId;
        Assert.Equal(display,PrintConcern.Report(world,PrintGroup,world.CurrentDate));
        Assert.Null(PrintConcern.Report(world,PrintGroup,home.Date.AddDays(366)));
        var choices=game.EditionPartners(PrintGroup);
        var eligible=choices.Where(id=>world.Organizations[id].Members.Count>=2 &&
            game.EditionOffer(PrintGroup,id) is {CanPay:true,SharedAllowed:true}).ToArray();
        Assert.True(eligible.Length>0,string.Join(", ",choices.Select(id=>world.Organizations[id].Name+" "+game.EditionOffer(PrintGroup,id)?.SharedAllowed)));
        var other=eligible.First();
        var peer=world.Organizations[other];
        Assert.Equal("The Lockkeepers",peer.Name);
        Assert.Equal(4,peer.Members.Count);
        if(scenario=="rule")
        {
            world.SelectOrganization(other);
            foreach(var member in peer.Members.Keys)
            {
                CampaignPosition(world,member,-65);
                if(member!=peer.LeaderId) game.SetRelationship(new(member,peer.LeaderId!.Value,70,10,true));
            }
            game.RaisePolicyQuestion(other,TerraceMandate.Id);
            game.CallLeadershipReview(other);
            Assert.True(game.NegotiateLeadership(other,new(peer.LeaderId!.Value,PolicyPosition.For,null)));
            world.SelectOrganization(PrintGroup);
        }
        foreach(var id in peer.Members.Keys) CampaignPosition(world,id,0);
        var source=world.Organizations[PrintGroup].LeaderId!.Value;
        var old=game.EditionOffer(PrintGroup,other)!;
        int readers=(old.Guest.Consulted+1)/2;
        if(scenario!="rule")
        foreach(var reader in peer.Members.Keys.Where(id=>id!=peer.LeaderId).Take(readers))
        {
            CampaignPosition(world,reader,-65,scenario!="private");
            if(scenario=="trusted") game.SetRelationship(new(reader,source,15,0,true));
        }
        var expected=scenario is "readers" or "rule";
        var offer=game.EditionOffer(PrintGroup,other)!;
        Assert.Equal(!expected,offer.SharedAllowed);
        Assert.Equal(expected,offer.Guest.Concern!=null);
        Assert.Null(offer.Home.Concern);
        Assert.Equal(StandPractice.Campaigning,game.StandRecordOf(PrintGroup).Practice);
        if(expected)
        {
            Assert.Equal(display,offer.Guest.Concern!.Display);
            Assert.Equal(scenario=="rule" ? 0 : readers,offer.Guest.Concern.Readers);
            Assert.Equal(scenario=="rule",offer.Guest.Concern.Neutrality!=null);
            var guard=(world.History.Count,world.Transactions.Count,world.IdentifierSequence);
            Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(offer,PressCredit.Shared));
            if(scenario=="readers") Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(old,PressCredit.Separate));
            Assert.Equal(guard,(world.History.Count,world.Transactions.Count,world.IdentifierSequence));
        }
        SavePriorities(CivicSave(world),scenario);
        var issue=game.PublishTogether(offer,expected?PressCredit.Separate:PressCredit.Shared);
        var saved=CivicSave(world);
        Assert.Equal(offer.Guest.Concern,saved.TwinEditions.Last().Guest.Concern);
        CampaignSimulator.ForLivePilot(saved).AdvanceTo(issue.On);
        var done=CivicSave(saved);
        var printed=done.TwinEditions.Single(e=>e.Agreement==issue.Agreement);
        Assert.Equal(ReadingResult.Exchanged,printed.Result);
        Assert.Equal(offer.Guest.Concern,printed.Guest.Concern);
        if(!expected) return;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(done,path,compress:false);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(text)!;
                Assert.Equal(221,j["FormatVersion"]!.GetValue<int>());
                change(j,j["TwinEditions"]![done.TwinEditions.IndexOf(printed)]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=220);
            Reject((_,q)=>q["Guest"]!["Concern"]!["Display"]!["Value"]=Guid.Empty);
            Reject((_,q)=>q["Guest"]!["Concern"]!["Readers"]=99);
            Reject((_,q)=>q["Guest"]!["Concern"]=null);
        });
    }
}
