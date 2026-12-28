using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class AssociationPressureTests
{
    private static (WorldState World,CampaignSimulator Play,OrganizationId Id,AssemblyTerms Terms) Assembly(int seed)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var owner=world.SelectedOrganizationId!.Value;
        Months(world,60);
        var play=CampaignSimulator.ForLivePilot(world);
        Assert.Empty(play.UnionOffers(owner));
        play.AdvanceTo(world.CurrentDate.AddDays(14));
        Assert.True(play.CanReviveSelectedOrganization(owner));
        var terms=Assert.Single(play.UnionOffers(owner));
        return (world,play,owner,terms);
    }

    private static void UnionSlot(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_UNION_OUT") is not {Length:>0} folder) return;
        var path=Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:false);
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void Voluntary_union_keeps_original_register_balances_and_one_set_of_members_after_five_years(int seed)
    {
        var (world,play,source,offer)=Assembly(seed);
        var host=offer.Host;
        var balance=world.Organizations[host].Cash;
        var leader=world.Organizations[host].LeaderId;
        var money=world.Organizations[source].Cash;
        var note=world.LatestLifecycleRecord(source)!.Id;
        var before=world.History.Count;
        Assert.True(offer.Accepted());
        Assert.NotEmpty(offer.Leaving);
        Assert.Throws<InvalidOperationException>(()=>play.SubmitUnion(offer with {Treasury=0}));
        Assert.Throws<InvalidOperationException>(()=>play.SubmitUnion(offer with {Volunteers=offer.Volunteers.Reverse().ToArray()}));
        Assert.Equal(before,world.History.Count);
        UnionSlot(world,"willing-"+seed);
        var hold=Reload(world);
        var separate=CampaignSimulator.ForLivePilot(hold);
        separate.ReviveSelectedOrganization(source);
        Assert.Throws<InvalidOperationException>(()=>separate.SubmitUnion(offer));
        Assert.Equal(money,hold.Organizations[source].Cash);
        Assert.Equal(balance,hold.Organizations[host].Cash);
        Assert.Empty(hold.Unions);
        var signed=play.SubmitUnion(offer);
        Assert.Throws<InvalidOperationException>(()=>play.SubmitUnion(offer));
        Assert.Throws<InvalidOperationException>(()=>play.ReviveSelectedOrganization(source));
        Assert.False(play.IsPlayerControlled(source));
        var restored=Reload(world);
        Assert.Equal(OrganizationLifecycleStage.Merged,restored.LifecycleStageOf(source));
        Assert.Equal(StandPosition.Merged,restored.ActivityAtStand(source)!.Position);
        Assert.Equal(0m,restored.Organizations[source].Cash);
        Assert.Equal(balance+money,restored.Organizations[host].Cash);
        Assert.Equal(leader,restored.Organizations[host].LeaderId);
        Assert.Equal(2,restored.Transactions.Count(t=>t.Category==AssociationUnion.Category));
        Assert.Equal(0m,restored.Transactions.Where(t=>t.Category==AssociationUnion.Category).Sum(t=>t.Amount));
        foreach(var who in offer.Volunteers)
            Assert.Equal(host,Assert.Single(restored.Organizations.Values.Where(o=>
                o.Members.TryGetValue(who,out var status) && WorldState.IsCurrentMember(status))).Id);
        var after=CampaignSimulator.ForLivePilot(restored);
        var paper=signed.Paper().Id;
        Assert.Equal(note,Assert.Single(after.ArchiveLineage(host,paper)).Anchor);
        var warning=restored.LifecycleRecordsOf(source).First(e=>e.Type==OrganizationLifecycle.DeclineRecordedHistoryType);
        Assert.False(after.IsHistoryVisibleTo(warning,host));
        Assert.Contains(after.ArchiveLineage(source,note),l=>l.Group==host && l.Anchor==paper);
        var signedRecord=restored.History.Single(e=>e.Id==paper);
        Assert.Equal(new[]{source,host},signedRecord.RestrictedTo);
        Assert.False(after.IsHistoryVisibleTo(signedRecord,default));
        restored.SelectOrganization(host);
        after.AdvanceTo(offer.Day.AddYears(5));
        var later=Reload(restored);
        Assert.True(later.IsDissolved(source));
        Assert.Equal(paper,later.LatestLifecycleRecord(source)!.Id);
        Assert.Equal(0m,later.Organizations[source].Cash);
        Assert.Equal(2,later.Transactions.Count(t=>t.Category==AssociationUnion.Category));
        if (Environment.GetEnvironmentVariable("TERRACE_QA_UNION_LONG") == "1")
        {
            foreach (var years in new[] { 10, 25, 50 })
            {
                var simulator = CampaignSimulator.ForLivePilot(later);
                simulator.AdvanceTo(offer.Day.AddYears(years));
                later = Reload(later);
                Assert.Equal(OrganizationLifecycleStage.Merged, later.LifecycleStageOf(source));
                Assert.Equal(paper, Assert.Single(later.Unions).Paper().Id);
                Assert.Equal(0m, later.Organizations[source].Cash);
                Assert.Equal(2, later.Transactions.Count(t => t.Category == AssociationUnion.Category));
                Assert.DoesNotContain(later.Organizations[source].Members.Values, WorldState.IsCurrentMember);
                Console.WriteLine($"UNION LONG seed={seed} Y{years} date={later.CurrentDate:yyyy-MM-dd} host={later.Organizations[host].Cash}");
            }
        }
        Console.WriteLine($"UNION {seed} {offer.Day} support={offer.Support()}/{offer.Required} move={money} cash={balance+money} hostAfter={later.Organizations[host].Cash}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Either_side_of_an_unsettled_account_suspends_the_offer(bool payable)
    {
        var (world, sim, id, first) = Assembly(99);
        var cash = world.Organizations[id].Cash;
        // Inject an open account between quote and signature. It may be
        // either a liability or a receivable, even if it is not overdue.
        var open = new RelationshipFact(new RelationshipFactId(world.NextDeterministicGuid()),
            RelationshipFactKind.Obligation, payable ? id : first.Host, payable ? first.Host : id,
            "Outstanding account", world.CurrentDate, FactVisibility.Parties)
            { Amount = 10, DueOn = world.CurrentDate.AddDays(10) };
        world.RelationshipFacts.Add(open);
        Assert.Empty(sim.UnionOffers(id));
        Assert.Throws<InvalidOperationException>(() => sim.SubmitUnion(first));
        Assert.Equal(cash, world.Organizations[id].Cash);
        Assert.Empty(world.Unions);
        world.RelationshipFacts[^1] = open with { ResolvedOn = world.CurrentDate };
        Assert.True(Assert.Single(sim.UnionOffers(id)).Matches(first));
    }

    [Fact]
    public void A_split_host_vote_records_both_positions_without_moving_members()
    {
        var (world, sim, id, first) = Assembly(99);
        var voter = first.Votes.First(v => v.Supports).Person;
        sim.SetRelationship(new SetRelationshipCommand(voter, first.Volunteers[0], -25, 0, true));
        var divided = Assert.Single(sim.UnionOffers(id));
        Assert.Contains(divided.Votes, v => v.Supports);
        Assert.Contains(divided.Votes, v => !v.Supports && v.Person == voter);
        Assert.False(divided.Accepted());
        sim.SubmitUnion(divided);
        var later = Reload(world);
        Assert.Equal(divided.Votes, Assert.Single(later.Unions).Terms.Votes);
        Assert.Empty(later.Unions.Single().Entries);
        Assert.DoesNotContain(later.Transactions, t => t.Category == AssociationUnion.Category);
        Assert.True(CampaignSimulator.ForLivePilot(later).CanReviveSelectedOrganization(id));
    }

    [Fact]
    public void Host_objection_invalidates_quote_and_preserves_a_separate_revival()
    {
        var (world,sim,id,first)=Assembly(99);
        foreach(var voter in first.Votes)
            sim.SetRelationship(new SetRelationshipCommand(voter.Person,first.Volunteers[0],-25,0,true));
        var rejected=Assert.Single(sim.UnionOffers(id));
        Assert.False(rejected.Accepted());
        Assert.Throws<InvalidOperationException>(()=>sim.SubmitUnion(first));
        UnionSlot(world,"opposed");
        var cash=world.Organizations[id].Cash;
        sim.SubmitUnion(rejected);
        var restored=Reload(world);
        var live=CampaignSimulator.ForLivePilot(restored);
        Assert.Empty(live.UnionOffers(id));
        Assert.False(live.IsHistoryVisibleTo(restored.History.Single(e=>e.Id==first.Closure),first.Host));
        Assert.True(live.CanReviveSelectedOrganization(id));
        Assert.DoesNotContain(restored.Transactions,t=>t.Category==AssociationUnion.Category);
        live.ReviveSelectedOrganization(id);
        var active=Reload(restored);
        Assert.Equal(cash,active.Organizations[id].Cash);
        Assert.False(active.IsDissolved(id));
        Assert.Single(active.History,h=>h.Type==AssociationUnion.Refused);
    }

    [Fact]
    public void Predecessor_stock_remains_on_one_register_and_cannot_be_issued_by_the_successor()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        Months(world,51);
        var sim=CampaignSimulator.ForLivePilot(world);
        var member=world.Organizations[owner].Members.First(k=>k.Value==MembershipStatus.InactiveMember).Key;
        var stripe=new DesignElement(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
            { SecondaryColour=DesignColour.White };
        var art=sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[stripe],member);
        var proof=new GoodsProof(art.Id,1,GoodsKind.Patch,false,DesignColour.Red,DesignColour.White,"Берег",member);
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        Months(world,9);
        sim.AdvanceTo(world.CurrentDate.AddDays(14));
        var order=Assert.Single(world.GoodsRuns);
        var originals=order.OwnedCopies().ToArray();
        var proposal=Assert.Single(sim.UnionOffers(owner));
        Assert.Equal(6,proposal.Copies);
        Assert.True(proposal.Accepted());
        UnionSlot(world,"archive");
        sim.SubmitUnion(proposal);
        var restored=Reload(world);
        restored.SelectOrganization(proposal.Host);
        var host=CampaignSimulator.ForLivePilot(restored);
        Assert.Null(host.QuoteStall(job.Id,StallPrice.Standard,2));
        Assert.Equal(originals,Assert.Single(restored.GoodsRuns).OwnedCopies());
        Assert.Equal(owner,restored.GoodsRuns.Single().Owner);
        Assert.DoesNotContain(host.GroupCollection(proposal.Host),i=>i.Run==job.Id);
        Assert.Single(restored.Transactions,t=>t.Id==job.Debit);
    }

    [Fact]
    public void Altered_union_cannot_move_a_second_credit_or_rewrite_the_ballot()
    {
        var (world,sim,id,terms)=Assembly(99);
        var done=sim.SubmitUnion(terms);
        var path=Path.GetTempFileName();
        try
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Union(JsonNode j)=>j["Unions"]![0]!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
                j=>j["FormatVersion"]=261,
                j=>Union(j)["Terms"]!["Treasury"]=1,
                j=>Union(j)["Terms"]!["Votes"]![0]!["Supports"]=false,
                j=>Union(j)["Credit"]=done.Debit,
                j=>Union(j)["Entries"]!.AsArray().RemoveAt(0),
                j=>j["Unions"]=null,
                j=>j["Organizations"]!.AsArray().Single(o=>o!["Id"]!.GetValue<Guid>()==id.Value)!["Cash"]=terms.Treasury,
                j=>j["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==done.Credit)!["Amount"]=1})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(262,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        }
        finally { File.Delete(path); }
    }
}
