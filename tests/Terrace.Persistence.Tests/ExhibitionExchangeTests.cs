using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class ExhibitionExchangeTests
{
    internal static WorldState ClosedShow()
    {
        var world = NorthernCircuitCampaign.Create();
        var owner = InternationalExchangeCatalogue.NorthStandCollective;
        var partner = PilotWorldGeography.NorthportAssembly;
        world.SelectOrganization(owner);
        var sim = new CampaignSimulator(world);
        var date = Enumerable.Range(2, 20).Select(days => world.CurrentDate.AddDays(days)).First(day =>
            sim.PreviewCommunityEvent(owner, CommunityEventKind.Culture, CommunityEventScale.Local, day).Funding.Any(item => item.UnavailableReason is null));
        sim.ScheduleCommunityEvent(owner, CommunityEventKind.Culture, CommunityEventScale.Local, date, null);
        var journey = sim.ArrangeInternationalProgram(owner, InternationalProgramKind.HostExchange, partner);
        sim.ConfirmMatchdayPlan(owner, journey.FixtureId, MatchdayPlanCatalog.HomeBanner);
        world.SelectOrganization(partner);
        sim.ConfirmMatchdayPlan(partner, journey.FixtureId, MatchdayPlanCatalog.InternationalCoach);
        world.SelectOrganization(owner);
        sim.AdvanceTo(world.Fixtures.Single(fixture => fixture.Id == journey.FixtureId).Date);
        var souvenir = Assert.Single(sim.CollectiblesOf(owner));
        sim.OpenMuseumExhibition(owner, new[] { souvenir.Id.Value });
        var exhibition = Assert.Single(sim.MuseumExhibitionsOf(owner));
        sim.AdvanceTo(world.CurrentDate.AddDays(MuseumCollaborationPolicy.MinimumExhibitionDays));
        sim.CloseMuseumExhibition(owner, exhibition.Id);
        var letter = Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        Assert.Equal(MuseumContactStatus.AwaitingReply, letter.Status);
        Assert.Equal(partner, letter.PartnerId);
        Assert.Empty(sim.MuseumExhibitionContactsOf(InternationalExchangeCatalogue.TidegateRopeCrew));
        Assert.Contains(letter.ContactId, sim.MatchdayPlanFor(partner, journey.FixtureId)!.Outcome!.Attendees);
        return world;
    }

    [Fact]
    public void A_shared_exchange_and_a_closed_exhibition_can_pay_for_a_second_evening_with_its_own_receipt()
    {
        var world = ClosedShow();
        var owner = world.SelectedOrganizationId!.Value;
        var partner = PilotWorldGeography.NorthportAssembly;
        var sim = new CampaignSimulator(world);
        var letter = Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        var directory = Directory.CreateTempSubdirectory("terrace-exhibition-exchange-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            sim = new CampaignSimulator(world);
            sim.AdvanceTo(letter.ReplyDueOn);
            var invitation = Assert.Single(sim.MuseumExhibitionContactsOf(owner));
            Assert.Equal(MuseumContactStatus.Invited, invitation.Status);
            var decision = invitation.InvitationId!.Value;
            Assert.NotNull(sim.ChoiceUnavailableReason(decision, MuseumCollaborationPolicy.FundFromCommunityFund));
            var cash = world.Organizations[owner].Cash;
            sim.ResolveEvent(decision, MuseumCollaborationPolicy.FundFromCash);
            var agreed = Assert.Single(sim.MuseumExhibitionContactsOf(partner));
            Assert.Equal(MuseumContactStatus.Agreed, agreed.Status);
            var evening = world.CommunityEvents.Single(item => item.Id == agreed.CommunityEventId);
            Assert.Equal(cash - evening.Cost, world.Organizations[owner].Cash);
            Assert.Contains(world.Transactions, payment => payment.Id == evening.TransactionId && payment.Amount == -evening.Cost);
            sim.AdvanceTo(evening.EventDate);
            var held = Assert.Single(sim.MuseumExhibitionContactsOf(owner));
            Assert.Equal(MuseumContactStatus.Held, held.Status);
            Assert.NotNull(held.OutcomeHistoryId);
            Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(decision, MuseumCollaborationPolicy.FundFromCash));
            store.Save(world, path);
            Assert.Equal(held, Assert.Single(new CampaignSimulator(store.Load(path)).MuseumExhibitionContactsOf(owner)));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
