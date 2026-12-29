using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Hangings_preserve_rail_wear_and_ticket_condition_at_each_opening()
    {
        var (world, sim, ticket, owner) = MemberTicket();
        sim.FilePassportKeepsake(ticket.Fixture, PassportKeepsakeKind.TicketCollection,"A private caption");
        var gift = sim.DonateTicket(ticket.Id,owner);
        sim.SetPersonalMode(false);
        var leader = world.Organizations[owner].LeaderId!.Value;
        var banner = sim.CreateBanner(owner,new BannerSpecification("Rail cloth","NORTH",BannerMaterial.PaintedCloth,
            DesignColour.Red,DesignColour.White,2,1,leader));
        var match = sim.UpcomingMatchdays(owner).First();
        sim.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.AwayRail);
        var same = new[] { banner.Id.Value,ticket.Id };
        sim.OpenMuseumExhibition(owner,same);
        var first = Assert.Single(sim.MuseumExhibitionsOf(owner));
        var opening = sim.ExhibitionLabelsOf(owner,first.Id);
        Assert.Equal(same,opening.Select(o=>o.Item));
        Assert.Equal(new ExhibitRecord(banner.Id.Value,banner.CreationHistoryId,100,null),opening[0]);
        Assert.Equal(new ExhibitRecord(ticket.Id,gift.Accession,ticket.Condition(first.OpenedOn),null),opening[1]);
        var rival = world.Organizations.Keys.First(id=>id!=owner);
        Assert.Empty(sim.ExhibitionLabelsOf(rival,first.Id));
        sim.SetPersonalMode(true);
        Assert.Empty(sim.ExhibitionLabelsOf(owner,first.Id));
        sim.SetPersonalMode(false);
        Assert.Empty(sim.ExhibitionLabelsOf(owner,banner.CreationHistoryId));
        MotionSlot(world,"hung");
        var sequence = world.IdentifierSequence;
        foreach (var flag in new[] { false, true })
        {
            Assert.Equal(CampaignSimulator.ClothOnShow,
                sim.BannerBookingUnavailableReason(owner,banner.Id,match.Id,flag));
            Assert.Throws<InvalidOperationException>(()=>sim.BookBanner(owner,banner.Id,match.Id,flag));
        }
        Assert.Equal(sequence,world.IdentifierSequence);
        sim.CloseMuseumExhibition(owner,first.Id);
        sim.BookBanner(owner,banner.Id,match.Id);
        sequence=world.IdentifierSequence;
        Assert.Equal(CampaignSimulator.ClothOnDuty,Assert.Throws<InvalidOperationException>(
            ()=>sim.OpenMuseumExhibition(owner,same)).Message);
        Assert.Equal(sequence,world.IdentifierSequence);
        MotionSlot(world,"promised");
        sim.AdvanceTo(match.Date);
        var use = Assert.Single(sim.GetBanner(banner.Id).Appearances);
        Assert.InRange(use.ConditionAfter,1,99);
        sim.OpenMuseumExhibition(owner,same);
        var worn = sim.MuseumExhibitionsOf(owner).Last();
        var funds = world.Organizations[owner].Cash;
        Assert.Equal(BannerRestorationBlock.Exhibition,sim.PreviewBannerRestoration(owner,banner.Id).Block);
        Assert.Throws<InvalidOperationException>(()=>sim.RestoreBanner(owner,banner.Id));
        Assert.Equal(funds,world.Organizations[owner].Cash);
        MotionSlot(world,"awaiting-repair");
        sim.CloseMuseumExhibition(owner,worn.Id);
        sim.RestoreBanner(owner,banner.Id);
        sim.OpenMuseumExhibition(owner,same);
        var repaired = sim.MuseumExhibitionsOf(owner).Last();
        Assert.Equal(worn.OpenedOn,repaired.OpenedOn);
        sim.CloseMuseumExhibition(owner,repaired.Id);
        sim.AdvanceTo(world.CurrentDate.AddYears(2));
        world=ReopenMotion(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var older = sim.ExhibitionLabelsOf(owner,worn.Id);
        Assert.Equal(opening,sim.ExhibitionLabelsOf(owner,first.Id));
        Assert.Equal(use.HistoryId,older[0].PreviousUse);
        Assert.Equal(use.ConditionAfter,older[0].Condition);
        Assert.Equal(100,sim.ExhibitionLabelsOf(owner,repaired.Id)[0].Condition);
        Assert.True(older[1].Condition>ticket.Condition(world.CurrentDate));
        Assert.Equal(older[1].Condition,ticket.Condition(worn.OpenedOn));
        MotionSlot(world,"hangings");
    }
}
