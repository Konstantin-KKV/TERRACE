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
        Assert.Null(game.PreviousAppealCrew(PrintGroup,fixture.Id));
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

    private static CharacterId HesitantCarrier(WorldState world) =>
        world.Characters.Values.Single(c => c.Name == "Inés Calderón").Id;

    [Theory]
    [InlineData(-2)]
    [InlineData(0)]
    [InlineData(2)]
    public void Stand_trail_a_private_member_can_abstain_and_earn_the_editor_duty(int opinion)
    {
        var (world,game,_,_)=Hearing();
        var member=HesitantCarrier(world);
        game.BeginPersonalCareer(member);
        var topic=CivicTopic.PoliticalActivism;
        game.ReflectOn(new(topic,opinion,Importance.High,Importance.High,Disclosure.Private));
        game.TablePersonalQuestion(PrintGroup,TerraceMandate.Id);
        var born=world.CurrentDate;
        var beliefs=world.CharacterBeliefs.ToArray();
        for (int week=0;week<3;week++)
        {
            game.AdvanceTo(born.AddDays(7*week+1));
            if (week==1)
            {
                var poll=game.VoteInPersonalCouncil(PrintGroup,PolicyPosition.Uncommitted);
                Assert.Equal((1,2,1),(poll.For,poll.Against,poll.Abstentions));
                Assert.Null(poll.Decision);
            }
            Assert.Null(new CivicProfile(world,member).Introduction(topic));
            var status=game.PrintPractice();
            Assert.Equal((week,false,false,3,6),status);
            Assert.NotNull(game.PersonalDutyBlock(PrintGroup,CareerDutyKind.EditIssue));
            var wallet=world.PersonalBalance(member);
            var fund=world.Organizations[PrintGroup].Cash;
            var free=game.PersonalFreeHours(world.CurrentDate);
            var health=world.Career!.Health;
            if(week==2) MotionSlot(world,"editor-"+(opinion+2));
            game.DoPersonalActivity(PersonalActionKind.Volunteer);
            Assert.Equal(health-status.Health,world.Career.Health);
            Assert.Equal(free-status.Hours,game.PersonalFreeHours(world.CurrentDate));
            Assert.Equal(wallet,world.PersonalBalance(member));
            Assert.Equal(fund,world.Organizations[PrintGroup].Cash);
            Assert.True(game.PrintPractice().ThisWeek);
            Assert.Throws<InvalidOperationException>(()=>game.DoPersonalActivity(PersonalActionKind.Volunteer));
            world=CivicSave(world);
            game=CampaignSimulator.ForLivePilot(world);
            Assert.Equal(week+1,game.PrintPractice().Weeks);
        }
        Assert.True(game.PrintPractice().Trained);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(3,game.PrintPractice().Weeks);
        var balance=world.Organizations[PrintGroup].Cash;
        var book=game.EditPersonalIssue(PrintGroup,"By the pier","The last ferry leaves after the match.",20);
        Assert.Equal(member,book.EditorId);
        Assert.Equal(balance-book.Cost,world.Organizations[PrintGroup].Cash);
        var saved=CivicSave(world);
        Assert.Equal(book,Assert.Single(saved.FanzineIssues));
        Assert.Equal(beliefs,saved.CharacterBeliefs);
        Assert.Null(new CivicProfile(saved,member).Introduction(topic));
        Assert.Null(saved.Decision(PrintGroup));
        Assert.Equal(PolicyPosition.Uncommitted,Assert.Single(saved.Career!.Duties!,d=>d.Ballot!=null).Ballot!.Vote);
    }

    [Fact]
    public void StandMandate_abstention_delays_authority_and_the_rejected_text_can_be_removed_once()
    {
        var (world, game, design, home) = Hearing();
        game.BeginPersonalCareer(HesitantCarrier(world));
        Assert.Throws<ArgumentOutOfRangeException>(() => game.VoteInPersonalCouncil(PrintGroup, PolicyPosition.Uncommitted));
        game.TablePersonalQuestion(PrintGroup, TerraceMandate.Id);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var poll = game.VoteInPersonalCouncil(PrintGroup, PolicyPosition.Uncommitted);
        Assert.Equal((1,2,1), (poll.For,poll.Against,poll.Abstentions));
        Assert.Null(poll.Decision);
        Assert.Null(world.Decision(PrintGroup));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(poll,store.Load(path).Career!.Duties!.Last().Ballot);
            var file = JsonNode.Parse(File.ReadAllText(path))!;
            file["PersonalCareer"]!["Duties"]![1]!["Ballot"]!["Abstentions"]=0;
            File.WriteAllText(path,file.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(PolicyPosition.Against,game.VoteInPersonalCouncil(PrintGroup,PolicyPosition.Against).Decision);
        game.ReflectOn(new(CivicTopic.PoliticalActivism,-2,Importance.High,Importance.Medium,Disclosure.Private));
        game.SetPersonalMode(false);
        var distinct = new CampaignSimulator.StandOpinions(PolicyPosition.Against,1,1,0,2);
        Assert.Equal(distinct,game.StandOpinionOf(PrintGroup));
        var cash = world.Organizations[PrintGroup].Cash;
        MotifReview? Proposal(MotifMotion motion) => game.ProposeMotif(design.Id,1,home.Id,motion);
        game.HoldMotifVote(Proposal(MotifMotion.Submit)!);
        var appeal = Proposal(MotifMotion.Civic)!;
        Assert.Equal((2,MotifVerdict.Rejected), (appeal.Support,appeal.Verdict));
        game.HoldMotifVote(appeal);
        Assert.Null(Proposal(MotifMotion.Civic));
        Assert.Null(Proposal(MotifMotion.AsDrawn));
        Assert.Null(Proposal(MotifMotion.Charter));
        var culture = Proposal(MotifMotion.Programme)!;
        Assert.Equal((appeal.Entry().Id,MotifVerdict.Accepted),(culture.Previous!.Value,culture.Verdict));
        game.HoldMotifVote(culture);
        Assert.Null(Proposal(MotifMotion.Programme));
        Assert.Equal(cash,world.Organizations[PrintGroup].Cash);
        game.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        var print = world.Choreographies.Single(c=>c.FixtureId==home.Id);
        Assert.Equal(cash-print.Cost,world.Organizations[PrintGroup].Cash);
        game.AdvanceTo(home.Date);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded=store.Load(path);
            Assert.Equal(new[]{MotifMotion.Submit,MotifMotion.Civic,MotifMotion.Programme},loaded.MotifReviews.Select(r=>r.Motion));
            var resolved=loaded.Choreographies.Single(c=>c.FixtureId==home.Id);
            Assert.Equal(print.TransactionId,resolved.TransactionId);
            Assert.Equal(4,resolved.Outcome!.OrganizerParticipants.Count);
            Assert.Equal(distinct,CampaignSimulator.ForLivePilot(loaded).StandOpinionOf(PrintGroup));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandMandate_a_repeat_needs_a_trusted_fellow_carrier_in_the_panel(bool meet)
    {
        var (world,game,design,next)=Hearing();
        var home = world.Fixtures.Single(f=>f.HomeClubId==next.HomeClubId && f.Kind==FootballFixtureKind.Club &&
            f.Date==new DateOnly(2026,7,10));
        game.BeginPersonalCareer(HesitantCarrier(world));
        game.TablePersonalQuestion(PrintGroup,TerraceMandate.Id);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(PolicyPosition.Against,game.VoteInPersonalCouncil(PrintGroup,PolicyPosition.Against).Decision);
        game.SetPersonalMode(false);
        MotifReview Offer(Fixture match,MotifMotion motion) => game.ProposeMotif(design.Id,1,match.Id,motion)!;
        game.HoldMotifVote(Offer(home,MotifMotion.Submit));
        game.HoldMotifVote(Offer(home,MotifMotion.Civic));
        game.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        Assert.Null(game.PreviousAppealCrew(PrintGroup,next.Id));
        game.AdvanceTo(home.Date);
        var crew=game.PreviousAppealCrew(PrintGroup,next.Id);
        Assert.NotNull(crew);
        Assert.Equal(4,crew.OrganizerParticipants.Count);
        game.HoldMotifVote(Offer(next,MotifMotion.Submit));
        var first=Offer(next,MotifMotion.Civic);
        Assert.Equal(MotifVerdict.Rejected,first.Verdict);
        game.SetPersonalMode(true);
        for (int i=0;i<2;++i)
        {
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            if (meet) game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,PrintGroup,MandateSigner(world,true));
        }
        game.SetPersonalMode(false);
        var motion = Offer(next,MotifMotion.Civic);
        Assert.Equal(meet ? MotifVerdict.Accepted : MotifVerdict.Rejected,motion.Verdict);
        Assert.Throws<InvalidOperationException>(()=>game.HoldMotifVote(first));
        game.HoldMotifVote(motion);
        if (!meet) game.HoldMotifVote(Offer(next,MotifMotion.Programme));
        game.ConfirmChoreography(PrintGroup,next.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        game.AdvanceTo(next.Date);
        WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var loaded=store.Load(path);
            Assert.Equal(2,loaded.Choreographies.Count(c=>c.OrganizationId==PrintGroup && c.Outcome!=null));
            Assert.Equal(meet ? MotifMotion.Civic : MotifMotion.Programme,loaded.MotifReviews.Last().Motion);
        });
    }

    [Fact]
    public void StandMandate_current_opinions_follow_disclosure_and_active_membership_without_rewriting_minutes()
    {
        var (world,game,_,_) = Hearing();
        ResolveMandate(world,game,false);
        var minutes=world.Decision(PrintGroup)!;
        Assert.Equal(new CampaignSimulator.StandOpinions(PolicyPosition.Against,1,1,0,2),game.StandOpinionOf(PrintGroup));
        game.SetPersonalMode(true);
        game.ReflectOn(new(CivicTopic.PoliticalActivism,0,Importance.High,Importance.High,Disclosure.Private));
        game.SetPersonalMode(false);
        Assert.Equal(new CampaignSimulator.StandOpinions(PolicyPosition.Against,0,1,0,3),game.StandOpinionOf(PrintGroup));
        game.ChangeMembershipStatus(PrintGroup, MandateSigner(world,true), MembershipStatus.InactiveMember);
        Assert.Equal(new CampaignSimulator.StandOpinions(PolicyPosition.Against,0,0,0,3),game.StandOpinionOf(PrintGroup));
        Assert.Equal(minutes,world.Decision(PrintGroup));
        Assert.Equal(2,minutes.DeclaredStances.Count);
    }
}
