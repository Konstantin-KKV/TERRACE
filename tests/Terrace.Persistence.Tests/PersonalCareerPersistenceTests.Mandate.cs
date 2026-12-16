using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static CharacterId MandateSigner(WorldState world, bool neutral) =>
        world.Characters.Values.Single(c => c.Name == (neutral ? "Damián Lucero" : "Ileana Ortúzar")).Id;

    private static void ResolveMandate(WorldState world, CampaignSimulator game, bool neutral)
    {
        game.BeginPersonalCareer(MandateSigner(world, neutral));
        var proposed = game.TablePersonalQuestion(PrintGroup, TerraceMandate.Id);
        Assert.Equal(2, proposed.DeclaredStances.Count);
        Assert.All(proposed.DeclaredStances, s => Assert.Contains(world.CharacterBeliefs,
            b => b.CharacterId == s.CharacterId && b.Dimension == BeliefDimension.PoliticalActivism && b.IsDeclared));
        Assert.Null(world.Decision(PrintGroup));
        Assert.Throws<InvalidOperationException>(() => game.VoteInPersonalCouncil(PrintGroup, PolicyPosition.For));
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var side = neutral ? PolicyPosition.For : PolicyPosition.Against;
        var ballot = game.VoteInPersonalCouncil(PrintGroup, side);
        Assert.Equal(side, ballot.Decision);
        Assert.Equal(neutral ? (3,1) : (1,3), (ballot.For,ballot.Against));
        Assert.Equal(side, world.Decision(PrintGroup)!.SettledPosition);
        Assert.NotNull(game.PersonalAgendaBlock(PrintGroup, TerraceMandate.Id));
        game.SetPersonalMode(false);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandMandate_separates_a_members_vote_from_signed_art_and_payment(bool neutral)
    {
        var (world, game, design, home) = Hearing();
        var original = world.CharacterBeliefs.ToArray();
        var members = world.Organizations[PrintGroup].Members.ToArray();
        var money = world.Organizations[PrintGroup].Cash;
        var layout = StandDesignCatalog.LayoutIdFor(design.Id,1);
        MotifReview? Proposal(MotifMotion motion) => game.ProposeMotif(design.Id,1,home.Id,motion);
        game.HoldMotifVote(Proposal(MotifMotion.Submit)!);
        Assert.Null(Proposal(MotifMotion.Civic));
        ResolveMandate(world,game,neutral);
        Assert.Equal(original,world.CharacterBeliefs);
        Assert.Equal(members,world.Organizations[PrintGroup].Members);
        Assert.NotNull(Proposal(MotifMotion.Programme));
        Assert.NotNull(Proposal(MotifMotion.AsDrawn));
        Assert.Equal(neutral,Proposal(MotifMotion.Civic) == null);
        Assert.Equal(CampaignSimulator.LocalReview,game.ChoreographyUnavailableReason(PrintGroup,home.Id,layout));
        var approval = Proposal(neutral ? MotifMotion.Programme : MotifMotion.Civic)!;
        Assert.Equal(MotifVerdict.Accepted,approval.Verdict);
        if (!neutral)
        {
            Assert.Equal(3, approval.Support);
            Assert.Contains(approval.Voices,v => v.Voter == MandateSigner(world,false) && v.Position == MotifPosition.Remove);
        }
        game.HoldMotifVote(approval);
        Assert.Throws<InvalidOperationException>(() => game.HoldMotifVote(approval));
        Assert.Equal(money,world.Organizations[PrintGroup].Cash);
        game.ConfirmChoreography(PrintGroup,home.Id,layout);
        var order = Assert.Single(world.Choreographies);
        Assert.Equal(money - order.Cost, world.Organizations[PrintGroup].Cash);
        Assert.Equal(game.EstimateStandDesign(design.Id,1).PreparationDays+1,order.Design!.PreparationDays);
        game.AdvanceTo(home.Date);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var file = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(98,(int)file["FormatVersion"]!);
            var loaded = store.Load(path);
            Assert.Equal(world.Decision(PrintGroup)!.SettledHistoryId,loaded.Decision(PrintGroup)!.SettledHistoryId);
            Assert.Equal(approval.Entry().Id, loaded.MotifReviews.Last().Entry().Id);
            Assert.Equal(order.TransactionId, Assert.Single(loaded.Choreographies).TransactionId);
            Assert.NotNull(Assert.Single(loaded.Choreographies).Outcome);
            Assert.Equal(original,loaded.CharacterBeliefs);
        });
    }

    [Fact]
    public void StandMandate_invalid_minutes_changed_labels_and_forged_decisions_fail_closed()
    {
        var (world, game, design, home) = Hearing();
        ResolveMandate(world,game,false);
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Submit)!);
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Civic)!);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            _ = store.Load(path);
            foreach (var corrupt in new Action<JsonNode>[] {
                x => x["FormatVersion"]=97,
                x => x["PolicyDisputes"]![0]!["ForLabel"]="Other",
                x => x["PolicyDisputes"]![0]!["ForWhenPositive"]=true,
                x => x["PolicyDisputes"]![0]!["SettledPosition"]=0,
                x => x["PolicyDisputes"]![0]!["SettledHistoryId"]=Guid.Empty,
                x => x["History"]!.AsArray().Single(r=>(string?)r!["Type"]=="PolicySettled")!["RestrictedTo"]=null,
                x => x["History"]!.AsArray().Single(r=>(string?)r!["Type"]=="PolicyQuestionRaised")!["RelatedEntityIds"]=new JsonArray(),
                x => x["MotifReviews"]![1]!["Motion"]=2,
                x => x["Organizations"]!.AsArray().Single(g=>(Guid)g!["Id"]! == PrintGroup.Value)!["Principles"]=new JsonArray()
            })
            {
                var copy = json.DeepClone();
                corrupt(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void StandMandate_an_even_split_cannot_authorise_an_appeal_and_a_lapse_costs_real_time()
    {
        var (world,game,design,_) = Hearing();
        game.BeginPersonalCareer(MandateSigner(world,true));
        var q = game.TablePersonalQuestion(PrintGroup,TerraceMandate.Id);
        for (int i=0;i<3;i++)
        {
            game.AdvanceTo(world.CurrentDate.AddDays(7));
            var ballot = game.VoteInPersonalCouncil(PrintGroup,PolicyPosition.Against);
            Assert.Equal((2,2),(ballot.For,ballot.Against));
            Assert.Null(ballot.Decision);
        }
        Assert.Equal(PolicyDisputeStatus.Lapsed,world.PolicyDisputes.Single(d=>d.Id==q.Id).Status);
        Assert.Null(world.Decision(PrintGroup));
        Assert.Equal(4,world.Career!.Duties!.Count);
        game.SetPersonalMode(false);
        var home = world.Fixtures.First(f=>f.HomeClubId==world.Organizations[PrintGroup].ClubId &&
            f.Kind==FootballFixtureKind.Club && f.Date>world.CurrentDate.AddDays(5));
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Submit)!);
        Assert.Null(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Civic));
        Assert.NotNull(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Programme));
        WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            Assert.Null(store.Load(path).Decision(PrintGroup));
        });
    }

    [Fact]
    public void StandMandate_annual_reversal_preserves_paid_work_but_blocks_an_unpaid_appeal()
    {
        var (world, game, design, home) = Hearing();
        ResolveMandate(world,game,false);
        var first = world.Decision(PrintGroup)!;
        var layout = StandDesignCatalog.LayoutIdFor(design.Id,1);
        void Approve(Fixture match)
        {
            game.HoldMotifVote(game.ProposeMotif(design.Id,1,match.Id,MotifMotion.Submit)!);
            game.HoldMotifVote(game.ProposeMotif(design.Id,1,match.Id,MotifMotion.Civic)!);
        }
        Approve(home);
        game.ConfirmChoreography(PrintGroup,home.Id,layout);
        var receipt = world.Choreographies.Single(c=>c.FixtureId==home.Id).TransactionId;
        game.AdvanceTo(first.SettledOn!.Value.AddDays(364));
        game.SetPersonalMode(true);
        Assert.NotNull(game.PersonalAgendaBlock(PrintGroup,TerraceMandate.Id));
        game.SetPersonalMode(false);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var fixture = world.Fixtures.Where(f=>f.HomeClubId==home.HomeClubId && f.Kind==FootballFixtureKind.Club &&
            f.Date>world.CurrentDate.AddDays(12)).OrderBy(f=>f.Date).First();
        Approve(fixture);
        game.ChangeMembershipStatus(PrintGroup, MandateSigner(world,true), MembershipStatus.InactiveMember);
        game.SetPersonalMode(true);
        game.TablePersonalQuestion(PrintGroup,TerraceMandate.Id);
        Assert.Equal(first.Id,world.Decision(PrintGroup)!.Id);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var reversal = game.VoteInPersonalCouncil(PrintGroup,PolicyPosition.For);
        Assert.Equal(PolicyPosition.For,reversal.Decision);
        Assert.Equal(3,reversal.For+reversal.Against+reversal.Abstentions);
        game.SetPersonalMode(false);
        Assert.Equal(CampaignSimulator.LocalMandate,game.ChoreographyUnavailableReason(PrintGroup,fixture.Id,layout));
        Assert.Throws<InvalidOperationException>(()=>game.ConfirmChoreography(PrintGroup,fixture.Id,layout));
        WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var next=store.Load(path);
            Assert.Equal(PolicyPosition.For,next.Decision(PrintGroup)!.SettledPosition);
            Assert.Equal(receipt, next.Choreographies.Single(c=>c.FixtureId==home.Id).TransactionId);
            var confirmation = next.Choreographies.Single(c => c.FixtureId == home.Id).ConfirmationHistoryId;
            Assert.Equal(first.SettledHistoryId,next.RuleAtReceipt(PrintGroup,confirmation));
            Assert.Null(next.RuleAtReceipt(next.Organizations.Keys.First(id=>id!=PrintGroup),confirmation));
            Assert.DoesNotContain(TerraceMandate.OpenRule,next.Organizations[PrintGroup].Principles);
            Assert.Contains(TerraceMandate.NeutralRule,next.Organizations[PrintGroup].Principles);
            Assert.Equal(2,next.PolicyDisputes.Count(TerraceMandate.IsPolicy));
            Assert.Equal(CampaignSimulator.LocalMandate,CampaignSimulator.ForLivePilot(next)
                .ChoreographyUnavailableReason(PrintGroup,fixture.Id,layout));
        });
    }

    [Fact]
    public void StandMandate_strong_objections_do_not_imply_support_for_every_print()
    {
        var (world, game, design, home) = Hearing();
        ResolveMandate(world,game,false);
        // Controlled sensitivity case. Only the salience of one undeclared
        // objection differs. The general vote and mixed electorate stay fixed.
        var index = world.CharacterBeliefs.FindIndex(b=>!b.IsDeclared && b.Dimension==BeliefDimension.PoliticalActivism && b.Value<0);
        world.CharacterBeliefs[index]=world.CharacterBeliefs[index] with {Value = -65};
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Submit)!);
        var motion = game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Civic)!;
        Assert.Equal(2,motion.Support);
        Assert.Equal(MotifVerdict.Rejected,motion.Verdict);
        game.HoldMotifVote(motion);
        Assert.Null(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Civic));
        Assert.Empty(world.Choreographies);
        Assert.Equal(4,world.Organizations[PrintGroup].Members.Count);
        Assert.Equal(PolicyPosition.Against,world.Decision(PrintGroup)!.SettledPosition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandMandate_settlement_uses_the_question_before_the_council_when_it_votes(bool leadFirst)
    {
        var (world, game, _, _) = Hearing();
        if (leadFirst) game.CallLeadershipReview(PrintGroup);
        var motion = game.RaisePolicyQuestion(PrintGroup, TerraceMandate.Id);
        if (!leadFirst) game.CallLeadershipReview(PrintGroup);
        var leader = world.Organizations[PrintGroup].LeaderId!.Value;
        var accepted = game.NegotiateLeadership(PrintGroup,
            new LeadershipSettlementTerms(leader,PolicyPosition.For,MandateSigner(world,true)));
        Assert.True(accepted);
        Assert.Equal(motion.Id, world.Decision(PrintGroup)!.Id);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded = store.Load(path);
            Assert.Equal(PolicyPosition.For,loaded.Decision(PrintGroup)!.SettledPosition);
            Assert.Contains(TerraceMandate.NeutralRule,loaded.Organizations[PrintGroup].Principles);
        });
    }
}
