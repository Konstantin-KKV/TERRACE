using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class CashbookPaymentTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_debtor_keeps_an_unpaid_advance_and_the_creditor_never_owes_its_own_receivable(bool settle)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var lender = world.SelectedOrganizationId!.Value;
        var pressureIndex = world.HiddenMotives.FindIndex(item => item.Id == CampaignFactory.PilotFinancialPressureMotiveId);
        var pressure = world.HiddenMotives[pressureIndex];
        var borrower = pressure.OrganizationId;
        simulator.HoldOpenMeeting(lender, borrower);
        simulator.Execute(new ResolveEventCommand(Assert.Single(simulator.PendingPlayerEvents()).Id, "advance-funds"));
        var fact = Assert.Single(world.RelationshipFacts, entry => entry.From == borrower && entry.To == lender
            && entry.Kind == RelationshipFactKind.Obligation);
        var payable = Assert.Single(simulator.CashbookPaymentsOf(borrower));
        Assert.Equal(new CashbookPayment(fact.DueOn!.Value, fact.Amount, CashbookPaymentKind.DebtRepayment, lender, fact.SourceHistoryId), payable);
        Assert.Empty(simulator.CashbookPaymentsOf(lender));
        if (settle) world.HiddenMotives[pressureIndex] = pressure with { EndedOn = world.CurrentDate };
        simulator.AdvanceTo(payable.Due.AddDays(1));
        if (settle) Assert.Empty(simulator.CashbookPaymentsOf(borrower));
        else Assert.Equal(payable, Assert.Single(simulator.CashbookPaymentsOf(borrower)));
    }

    [Fact]
    public void The_next_rent_week_moves_after_actual_collection_and_ends_on_loss()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var lease = simulator.RentHeadquartersRoom(owner).Decision;
        var first = Assert.Single(simulator.CashbookPaymentsOf(owner));
        Assert.Equal(lease.HistoryId, first.Agreement);
        Assert.Equal(lease.EffectiveOn.AddDays(HeadquartersCatalog.RentPeriodDays), first.Due);
        simulator.AdvanceTo(first.Due);
        var second = Assert.Single(simulator.CashbookPaymentsOf(owner));
        Assert.Equal(first with { Due = first.Due.AddDays(HeadquartersCatalog.RentPeriodDays) }, second);
        simulator.Spend(owner, world.Organizations[owner].Cash, "Paper and ink");
        simulator.AdvanceTo(second.Due);
        Assert.Empty(simulator.CashbookPaymentsOf(owner));
    }
}
