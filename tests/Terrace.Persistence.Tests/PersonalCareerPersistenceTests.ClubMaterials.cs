using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // Use real admissions, consultation and a negotiated majority. Do not insert a synthetic settlement.
    private static (WorldState World, FileMaterialsCommand Claim) ClubOrder(string layout, bool earlier = false, bool withdraw = false,
        bool partial = false, bool stage = false)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var aida = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000002"));
        var sofia = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006"));
        foreach (var (member, sponsor) in new[] { (Nikita, aida), (sofia, Mikhail) })
        {
            sim.Execute(new NominateCandidateCommand(owner, member));
            Assert.True(sim.SeekRecommendation(owner, member, sponsor));
            sim.Execute(new AdmitCandidateCommand(owner, member));
        }
        var game = sim.UpcomingMatchdays(owner).First(f => sim.MatchdayVenueFor(owner,f.Id) == MatchdayVenue.Home);
        sim.Execute(new ConfirmMatchdayPlanCommand(owner, game.Id, MatchdayPlanCatalog.HomeBanner));
        var order = earlier ? sim.ConfirmChoreography(owner, game.Id, layout) : null;
        sim.Execute(new RaisePolicyQuestionCommand(owner, GovernancePolicy.ClubFundedMaterials));
        sim.Execute(new ConsultMembersCommand(owner));
        sim.Execute(new ChangeMembershipStatusCommand(owner, aida, MembershipStatus.ActiveMember));
        sim.Execute(new CallLeadershipReviewCommand(owner));
        var cash = world.Organizations[owner].Cash;
        Assert.True(sim.NegotiateLeadership(owner, new LeadershipSettlementTerms(Mikhail, PolicyPosition.For, aida)));
        var question = world.PolicyDisputes.Single(q => q.OrganizationId == owner && q.PolicyId == ClubMaterials.Policy);
        Assert.Equal(cash, world.Organizations[owner].Cash);
        if (stage) MotionSlot(ReopenMotion(world),"mandate");
        order ??= sim.ConfirmChoreography(owner, game.Id, layout);
        var claim = new FileMaterialsCommand(owner, question.Id, order.Id);
        Assert.Throws<InvalidOperationException>(() => sim.Execute(claim));
        if (withdraw) sim.Execute(new CancelChoreographyCommand(owner, game.Id, "Room unavailable"));
        if (partial) sim.Execute(new ChangeMembershipStatusCommand(owner, sofia, MembershipStatus.FormerMember));
        sim.AdvanceTo(game.Date);
        return (ReopenMotion(world), claim);
    }

    [Theory]
    [InlineData(ChoreographyCatalog.CoordinatedFlags, 60)]
    [InlineData(ChoreographyCatalog.CardStripes, 140)]
    public void ClubMaterials_repay_only_the_authorised_base_print_and_keep_private_proof(string layout, int cost)
    {
        var (world, claim) = ClubOrder(layout, stage: cost == 60);
        var owner = claim.Owner;
        var sim = new CampaignSimulator(world);
        var quote = Assert.Single(sim.EligibleMaterials(owner, claim.Agreement));
        Assert.Equal(claim.Display, quote.Id);
        var old = world.Transactions.Single(t => t.Id == quote.TransactionId);
        Assert.Equal(-cost, old.Amount);
        var opening = world.Organizations[owner].Cash;
        var other = world.Organizations.Keys.First(id => id != owner);
        Assert.Throws<InvalidOperationException>(() => sim.Execute(claim with { Owner = other }));
        Assert.Throws<InvalidOperationException>(() => sim.Execute(claim with { Display = default }));
        Assert.Throws<InvalidOperationException>(() => sim.Execute(claim with { Agreement = default }));
        MotionSlot(world, "offer-"+cost);
        sim.Execute(claim);
        var saved = ReopenMotion(world);
        var replay = new CampaignSimulator(saved);
        var proof = saved.Choreographies.Single(c => c.Id == quote.Id).ClubPayment!;
        Assert.Equal(opening + cost, saved.Organizations[owner].Cash);
        Assert.Contains(old, saved.Transactions);
        Assert.Equal(cost, saved.Transactions.Single(t => t.Id == proof.Transfer).Amount);
        Assert.NotNull(replay.HistoryTextFor(proof.Receipt,owner));
        Assert.Null(replay.HistoryTextFor(proof.Receipt,other));
        Assert.Empty(replay.EligibleMaterials(owner, claim.Agreement));
        Assert.Null(replay.AvailableClubOffer(owner));
        var end = (saved.Transactions.Count, saved.History.Count, saved.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(() => replay.Execute(claim));
        Assert.Equal(end, (saved.Transactions.Count, saved.History.Count, saved.Organizations[owner].Cash));
        MotionSlot(saved,"taken-"+cost);
    }

    [Fact]
    public void ClubMaterials_exclude_prior_orders_on_the_same_day_withdrawals_and_expired_receipts()
    {
        foreach (var (early,withdraw) in new[] { (true,false), (false,true), (false,false) })
        {
            var (world,claim) = ClubOrder(StandWork.Flags,early,withdraw);
            var sim = new CampaignSimulator(world);
            if (!early && !withdraw)
            {
                sim.AdvanceTo(world.CurrentDate.AddDays(ClubMaterials.Days - 1));
                Assert.Single(sim.EligibleMaterials(claim.Owner,claim.Agreement));
                sim.AdvanceTo(world.CurrentDate.AddDays(1));
            }
            Assert.Empty(sim.EligibleMaterials(claim.Owner,claim.Agreement));
            Assert.Throws<InvalidOperationException>(() => sim.Execute(claim));
        }
    }

    [Fact]
    public void ClubMaterials_do_not_cover_a_short_crew_or_allow_another_group_to_file()
    {
        var (few, refused) = ClubOrder(ClubMaterials.Cards,partial:true);
        Assert.Equal(ChoreographyResult.Partial, few.Choreographies.Single(c => c.Id == refused.Display).Outcome!.Result);
        Assert.Throws<InvalidOperationException>(() => new CampaignSimulator(few).Execute(refused));
        Assert.NotNull(new CampaignSimulator(few).AvailableClubOffer(refused.Owner));
        var (world,claim) = ClubOrder(StandWork.Flags);
        var actor = new CampaignSimulator(world);
        world.SelectOrganization(world.Organizations.Keys.First(id => id != claim.Owner));
        Assert.Null(actor.AvailableClubOffer(claim.Owner));
        Assert.Throws<InvalidOperationException>(() => actor.Execute(claim));
        world.SelectOrganization(claim.Owner);
        Assert.Single(actor.EligibleMaterials(claim.Owner,claim.Agreement));
        actor.BeginPersonalCareer(Nikita);
        Assert.Null(actor.AvailableClubOffer(claim.Owner));
        Assert.Throws<InvalidOperationException>(() => actor.Execute(claim));
    }

    [Fact]
    public void ClubMaterials_refuse_a_downgrade_or_a_forged_decision_amount_date_or_receipt()
    {
        var (world,claim) = ClubOrder(StandWork.Flags);
        new CampaignSimulator(world).Execute(claim);
        JsonNode Display(JsonNode root) => root["Choreographies"]!.AsArray().Single(n => n!["ClubPayment"] != null)!;
        JsonNode Credit(JsonNode root) => root["Transactions"]!.AsArray().Single(n => (string?)n!["Category"] == ClubMaterials.Category)!;
        JsonNode Entry(JsonNode root) => root["History"]!.AsArray().Single(n => (string?)n!["Type"] == ClubMaterials.Settled)!;
        foreach (var edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=312, j=>Display(j)["ClubPayment"]=null,
            j=>Display(j)["ClubPayment"]!["Agreement"]!["Value"]=Guid.Empty,
            j=>Display(j)["ClubPayment"]!["PaidOn"]="2026-07-01",
            j=>Credit(j)["Amount"]=140, j=>Credit(j)["Destination"]="elsewhere",
            j=>Entry(j)["RelatedEntityIds"]=new JsonArray(), j=>Entry(j)["RestrictedTo"]=null
        }) Assert.Throws<InvalidDataException>(() => ReopenMotion(world,edit,313));
    }
}
