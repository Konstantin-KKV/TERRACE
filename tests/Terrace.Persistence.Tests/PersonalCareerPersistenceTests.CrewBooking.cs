using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, Fixture Away) CrewDesk(int cash, bool trained = true)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(CopyGroup);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(CopyEditor);
        if (trained)
            for (int i = 0; i < 3; i++)
            {
                game.DoPersonalActivity(PersonalActionKind.Study);
                game.AdvanceTo(world.CurrentDate.AddDays(1));
            }
        var away = game.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[CopyEditor].ClubAffinity);
        game.AdvanceTo(away.Date.AddDays(-2));
        // Controlled comparison of the last fare with the council reserve.
        world.Organizations[CopyGroup] = world.Organizations[CopyGroup] with { Cash = cash };
        return (world, game, away);
    }

    [Theory]
    [InlineData(89, true, false)]
    [InlineData(90, true, true)]
    [InlineData(100, true, true)]
    [InlineData(110, false, false)]
    public void CrewBooking_protects_only_actionable_unpaid_group_departures(int cash, bool shortfall, bool stop)
    {
        var (world, game, away) = CrewDesk(cash);
        var offer = game.PersonalAwayOffers(away.Id).Single(o => o.Group == CopyGroup);
        Assert.Null(offer.Journey);
        Assert.False(offer.TransportPaid);
        Assert.Equal(shortfall, offer.TransportShortfall);
        Assert.Null(game.SignedDeparture(CopyGroup, away.Id));
        if (cash == 100) SavePriorities(world, "crew-sign");
        if (cash == 89) SavePriorities(world, "crew-gap");
        game.CommitPersonalAwayDay(away.Id, AwayDayChoice.WithGroup, CopyGroup);
        var possible = game.SignedDeparture(CopyGroup, away.Id);
        if (cash == 89)
        {
            Assert.Null(possible);
            Assert.Equal(1, game.PersonalGroupTravelOffers(CopyGroup,away.Id)
                .Single(x => x.Option.Id == MatchdayPlanCatalog.AwayRail).FundingGap);
        }
        else
        {
            Assert.Equal(90, possible!.Fare);
            Assert.Equal(away.Date.AddDays(-1), possible.LastDay);
            Assert.Contains(game.DecisionJournal(), d => d.Topic == DecisionTopic.CrewBooking && d.Crew == possible);
        }
        if (cash == 100) SavePriorities(world, "crew-wait");
        var before = game.AdvanceToDecision();
        Assert.Equal(stop ? 1 : 2, before.DaysAdvanced);
        if (stop)
        {
            var entry = game.DecisionStop()!;
            Assert.Equal(DecisionTopic.CrewBooking, entry.Topic);
            Assert.Equal(away.Id, entry.Fixture);
            Assert.Equal(90m, entry.Crew!.Fare);
            Assert.Equal(0, game.AdvanceToDecision().DaysAdvanced);
            var held = ReopenMotion(world);
            var restored = CampaignSimulator.ForLivePilot(held);
            Assert.Equal(entry, restored.DecisionStop());
            if (cash == 100) SavePriorities(held, "crew-last");
            var preview = restored.PersonalGroupTravelOffers(CopyGroup, away.Id)
                .Single(f => f.Option.Id == entry.Crew.Option);
            var quote = new CrewQuote(CopyGroup, away.Id, held.CurrentDate, entry.Crew.Hours, preview);
            var hours = restored.PersonalFreeHours(held.CurrentDate);
            var own = held.PersonalBalance(CopyEditor);
            var plan = restored.ArrangeFromQuote(quote);
            Assert.Throws<InvalidOperationException>(() => restored.ArrangeFromQuote(quote));
            Assert.Equal(hours - entry.Crew.Hours, restored.PersonalFreeHours(held.CurrentDate));
            Assert.Equal(own, held.PersonalBalance(CopyEditor));
            Assert.Equal(cash - 90, held.Organizations[CopyGroup].Cash);
            Assert.Equal(90m, plan.Cost);
            Assert.Null(restored.SignedDeparture(CopyGroup, away.Id));
            Assert.Equal(1, restored.AdvanceToDecision().DaysAdvanced);
            Assert.Equal(AwayDayResult.Travelled, Assert.Single(ReopenMotion(held).Career!.AwayDays!).Result);
            // The very same date can still be deliberately passed.
            game.AdvanceTo(away.Date);
        }
        Assert.Equal(cash == 110 ? AwayDayResult.Travelled : AwayDayResult.NoTransport,
            Assert.Single(ReopenMotion(world).Career!.AwayDays!).Result);
    }

    [Fact]
    public void CrewBooking_changes_neither_authority_nor_the_final_choice()
    {
        var (world, sim, away) = CrewDesk(100, false);
        sim.CommitPersonalAwayDay(away.Id, AwayDayChoice.WithGroup, CopyGroup);
        Assert.Null(sim.SignedDeparture(CopyGroup, away.Id));
        Assert.DoesNotContain(sim.DecisionJournal(), d => d.Topic == DecisionTopic.CrewBooking);
        Assert.Throws<InvalidOperationException>(() => sim.PersonalGroupTravelOffers(CopyGroup, away.Id));
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayDay(away.Id, AwayDayChoice.AtHome));
        Assert.Equal(2, sim.AdvanceToDecision().DaysAdvanced);
        Assert.Equal(AwayDayResult.NoTransport, Assert.Single(world.Career!.AwayDays!).Result);
    }

    [Fact]
    public void CrewBooking_requotes_the_actual_treasury_before_payment()
    {
        var (world, sim, away) = CrewDesk(100);
        sim.CommitPersonalAwayDay(away.Id, AwayDayChoice.WithGroup, CopyGroup);
        var offer = sim.SignedDeparture(CopyGroup, away.Id)!;
        var terms = sim.PersonalGroupTravelOffers(CopyGroup, away.Id).Single(o => o.Option.Id == offer.Option);
        var quote = new CrewQuote(CopyGroup, away.Id, world.CurrentDate, offer.Hours, terms);
        var payments = world.Transactions.Count;
        world.Organizations[CopyGroup] = world.Organizations[CopyGroup] with { Cash = 101 };
        Assert.Throws<InvalidOperationException>(() => sim.ArrangeFromQuote(quote));
        world.Organizations[CopyGroup] = world.Organizations[CopyGroup] with { Cash = 100 };
        Assert.Throws<InvalidOperationException>(() => sim.ArrangeFromQuote(quote with { Hours = 0 }));
        Assert.Equal(payments, world.Transactions.Count);
        sim.AdvanceTo(away.Date.AddDays(-1));
        Assert.Throws<InvalidOperationException>(() => sim.ArrangeFromQuote(quote));
        Assert.Null(sim.MatchdayPlanFor(CopyGroup, away.Id));
    }
}
