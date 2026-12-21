using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class GroupMarkTests
{
    private static DesignElement Cut() => new(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
        { LayerId=Guid.NewGuid(), SecondaryColour=DesignColour.White };

    private static (WorldState World,CampaignSimulator Sim,OrganizationId Owner,StandDesign Art) Start(bool named=true)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var art=sim.SaveStandDesign(owner,null,"North cut",StandSurface.LowerId,[Cut()],
            named ? world.Organizations[owner].Members.Keys.First() : null);
        return (world,sim,owner,art);
    }

    private static GroupMark Preview(CampaignSimulator sim,StandDesign art,DesignColour ink=DesignColour.White) =>
        Assert.IsType<GroupMark>(sim.ProposeMark(art.OwnerId,art.Id,art.Latest.Number,"Север",DesignColour.Red,ink));

    private static WorldState Reload(WorldState world,Action<JsonObject>? alter=null)
    {
        var file=Path.GetTempFileName();
        try
        {
            var store=new JsonCampaignStore();
            store.Save(world,file,compress:alter==null);
            if (alter!=null)
            {
                var j=JsonNode.Parse(File.ReadAllText(file))!.AsObject();
                alter(j);
                File.WriteAllText(file,j.ToJsonString());
            }
            return store.Load(file);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Approved_inks_follow_the_print_run_and_template_after_a_second_ballot()
    {
        var (world,sim,owner,art)=Start();
        var proposal=Preview(sim,art);
        var picture=new GoodsProof(art.Id,1,GoodsKind.Card,false,proposal.Field,proposal.Ink,
            proposal.Name,world.Organizations[owner].Members.Keys.First()) { Imprint=proposal.Record };
        Assert.Equal(GoodsLimit.Proof,sim.QuoteGoods(owner,picture,3).Limit);
        var first=sim.DecideMark(proposal,true);
        var saved=sim.SaveTemplate(owner,"Local card",picture,3);
        Assert.Equal(GoodsLimit.Proof,sim.QuoteGoods(owner,picture with { Caption="Different" },3).Limit);
        Assert.Equal(GoodsLimit.Proof,sim.QuoteGoods(owner,picture with { Field=DesignColour.Blue },3).Limit);
        var paid=sim.CommissionGoods(sim.QuoteGoods(owner,picture,3),true,saved.Ticket);
        var second=sim.DecideMark(Preview(sim,art,DesignColour.Yellow),true);
        Assert.True(second.Accepted);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var after=Reload(world);
        Assert.Equal(second.Record,after.CurrentMark(owner)!.Record);
        Assert.Equal(first.Record,after.LatestTemplate(saved.Project)!.Proof!.Imprint);
        Assert.Equal(picture,Assert.Single(after.GoodsRuns).Proof);
        Assert.Equal(3,after.GoodsRuns.Single().Lots.Sum(l=>l.Items.Count));
        Assert.Contains(first.Record.Value,after.History.Single(h=>h.Id==paid.Receipt).RelatedEntityIds);
        void Fail(Action<JsonObject> edit) => Assert.Throws<InvalidDataException>(()=>Reload(world,edit));
        Fail(j=>j["GoodsRuns"]![0]!["Proof"]!["Imprint"]!["Value"]=second.Record.Value);
        Fail(j=>j["GoodsRuns"]![0]!["Proof"]!.AsObject().Remove("Imprint"));
        Fail(j=>j["WorkshopProjects"]![0]!["Proof"]!.AsObject().Remove("Imprint"));
        Fail(j=>
        {
            var history=j["History"]!.AsArray();
            var ballot=history.Single(h=>h!["Id"]!.GetValue<Guid>()==first.Record.Value);
            history.Remove(ballot);
            history.Add(ballot);
        });
    }

    [Theory]
    [InlineData(GovernanceKind.Democratic)]
    [InlineData(GovernanceKind.CollectiveCouncil)]
    [InlineData(GovernanceKind.SingleLeader)]
    public void The_local_charter_approves_a_group_mark_without_changing_the_club(GovernanceKind rule)
    {
        var (world,sim,owner,art)=Start(false);
        var group=world.Organizations[owner] with { Governance=rule };
        world.Organizations[owner]=group;
        var club=world.Clubs[group.ClubId];
        var neighbour=world.Organizations.Values.First(g=>g.Id!=owner && g.ClubId==group.ClubId);
        var money=world.Transactions.ToArray();
        var before=world.IdentifierSequence;
        var proposal=Preview(sim,art);
        Assert.Equal(rule,proposal.Rule);
        Assert.NotEmpty(proposal.Votes);
        Assert.Equal(proposal.Votes.Count,proposal.Votes.Select(v=>v.Voter).Distinct().Count());
        Assert.All(proposal.Votes,v=>Assert.True(group.Members.ContainsKey(v.Voter) && v.Weight>0));
        Assert.Equal(proposal.Votes.Where(v=>v.Backs).Sum(v=>v.Weight),proposal.Support);
        if (rule==GovernanceKind.Democratic) Assert.Equal(2,proposal.Required);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(proposal,false));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(proposal with { Required=0 },true));
        Assert.Empty(world.GroupMarks);
        Assert.Equal(before,world.IdentifierSequence);
        var approved=sim.DecideMark(proposal,true);
        Assert.True(approved.Accepted);
        Assert.Equal(1,approved.Version);
        Assert.Null(approved.Previous);
        Assert.Equal(art.Latest.HistoryId,approved.Edition);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(proposal,true));
        var loaded=Reload(world,j=>Assert.Equal(178,j["FormatVersion"]!.GetValue<int>()));
        Assert.Equal(approved.Record,loaded.CurrentMark(owner)!.Record);
        Assert.Null(loaded.CurrentMark(neighbour.Id));
        Assert.Equal(group.ClubId,loaded.Organizations[owner].ClubId);
        Assert.Equal(club.Name,loaded.Clubs[group.ClubId].Name);
        Assert.Equal(group.Name,loaded.Organizations[owner].Name);
        Assert.Equal(money,loaded.Transactions);
        var record=Assert.Single(loaded.History.Where(h=>h.Type==GroupMark.Evidence));
        Assert.Equal(approved.Record,record.Id);
        Assert.Equal(owner,Assert.Single(record.RestrictedTo!));
        Assert.Empty(loaded.GoodsRuns);
    }

    [Fact]
    public void A_refusal_does_not_replace_the_mark_or_consume_the_next_version()
    {
        var (world,sim,owner,art)=Start();
        var first=sim.DecideMark(Preview(sim,art),true);
        var next=sim.SaveStandDesign(owner,art.Id,art.Name,StandSurface.LowerId,[Cut() with {Column=3}]);
        var low=Preview(sim,next,DesignColour.Black);
        var rejected=sim.DecideMark(low,true);
        Assert.False(rejected.Accepted);
        Assert.True(rejected.Support<rejected.Required);
        Assert.Equal(first.Record,rejected.Previous);
        Assert.Equal(first.Record,world.CurrentMark(owner)!.Record);
        Assert.Null(sim.ProposeMark(owner,art.Id,2,"Север",DesignColour.Red,DesignColour.Black));
        Assert.Null(sim.ProposeMark(owner,art.Id,1,"Another",DesignColour.Red,DesignColour.White));
        world=Reload(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var adopted=sim.DecideMark(Preview(sim,next),true);
        Assert.True(adopted.Accepted);
        Assert.Equal(2,adopted.Version);
        Assert.Equal(rejected.Record,adopted.Previous);
        var loaded=Reload(world);
        Assert.Equal(3,loaded.GroupMarks.Count);
        Assert.Equal(next.Latest.HistoryId,loaded.CurrentMark(owner)!.Edition);
        Assert.Equal(first.Edition,loaded.GroupMarks[0].Edition);
        Assert.Null(CampaignSimulator.ForLivePilot(loaded).ProposeMark(owner,next.Id,2,"Север",DesignColour.Red,DesignColour.White));
    }

    [Fact]
    public void Another_group_private_import_copy_or_stale_artist_cannot_authorise_a_mark()
    {
        var (world,sim,owner,art)=Start();
        var other=world.Organizations.Keys.First(id=>id!=owner);
        var copy=sim.CopyDrawing(owner,"Duplicate",art.Id,1);
        var trace=new LocalMosaic(new string('A',64),100,1,1,1,1,"1",true,LocalMosaic.PrivateStatus);
        var imported=sim.SaveStandDesign(owner,null,"Local",StandSurface.LowerId,
            [Cut() with { StencilId=LocalMosaic.Stencil, LocalMosaic=trace, SecondaryColour=null }]);
        foreach (var source in new[]{copy,imported})
        {
            Assert.DoesNotContain(sim.MarkSources(owner),d=>d.Id==source.Id);
            Assert.Null(sim.ProposeMark(owner,source.Id,1,"Other",DesignColour.Red,DesignColour.White));
        }
        Assert.Null(sim.ProposeMark(other,art.Id,1,"Other",DesignColour.Red,DesignColour.White));
        foreach (var bad in new[]{" ",new string('x',29),world.Clubs[world.Organizations[owner].ClubId].Name})
            Assert.Null(sim.ProposeMark(owner,art.Id,1,bad,DesignColour.Red,DesignColour.White));
        var review=Preview(sim,art);
        world.Organizations[owner].Members[art.DesignerId!.Value]=MembershipStatus.FormerMember;
        Assert.Null(sim.ProposeMark(owner,art.Id,1,"Север",DesignColour.Red,DesignColour.White));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(review,true));
        Assert.Empty(world.GroupMarks);
    }

    [Fact]
    public void A_saved_ballot_cannot_be_reassigned_reweighted_or_detached_from_its_record()
    {
        var (world,sim,owner,art)=Start();
        var stale=Preview(sim,art);
        var next=sim.SaveStandDesign(owner,art.Id,art.Name,StandSurface.LowerId,[Cut() with {Row=1}]);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(stale,true));
        var seal=sim.DecideMark(Preview(sim,next),true);
        var at=world.History.FindIndex(h=>h.Id==seal.Record);
        Reload(world);
        static JsonNode Ballot(JsonObject j)=>j["GroupMarks"]![0]!;
        void Fail(Action<JsonObject> edit)=>Assert.Throws<InvalidDataException>(()=>Reload(world,edit));
        Fail(j=>j["FormatVersion"]=177);
        Fail(j=>j.Remove("GroupMarks"));
        Fail(j=>Ballot(j)["Owner"]!["Value"]=Guid.NewGuid());
        Fail(j=>Ballot(j)["Edition"]!["Value"]=art.Latest.HistoryId.Value);
        Fail(j=>Ballot(j)["Revision"]=1);
        Fail(j=>Ballot(j)["Name"]="Copied");
        Fail(j=>Ballot(j)["Required"]=1);
        Fail(j=>Ballot(j)["Version"]=3);
        Fail(j=>Ballot(j)["Seal"]=Guid.NewGuid());
        Fail(j=>Ballot(j)["Votes"]![0]!["Weight"]=12);
        Fail(j=>Ballot(j)["Votes"]![0]!["Backs"]=!seal.Votes[0].Backs);
        Fail(j=>Ballot(j)["Votes"]![1]=Ballot(j)["Votes"]![0]!.DeepClone());
        Fail(j=>j["History"]![at]!["RestrictedTo"]=null);
        Fail(j=>j["History"]![at]!["RelatedEntityIds"]!.AsArray().RemoveAt(0));
    }
}
