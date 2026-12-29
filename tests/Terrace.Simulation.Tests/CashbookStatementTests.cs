using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public class CashbookStatementTests
{
    private static FinancialTransaction Move(int month, decimal amount, string category) =>
        new(Guid.NewGuid(), new DateOnly(2026, month, 5), amount, "A", "B", category);

    [Fact]
    public void Zero_net_keeps_both_receipts_and_excludes_fund_only_dates()
    {
        var credit = Move(6, 39.75m, "Membership dues");
        var item = Move(6, -39.75m, "Printing");
        var grant = Move(7, 85m, "Restricted");
        var paper = Move(8, -20.50m, "Paper");
        FinancialTransaction[] rows = [paper, grant, item, credit];
        var after = new Dictionary<Guid, decimal> { [credit.Id] = 51.75m, [item.Id] = 12m, [paper.Id] = 1.50m };
        var days = CashbookDay.FromBook(rows, t => t == grant ? 0 : t.Amount, after).ToList();
        Assert.Equal(2, days.Count);
        Assert.Equal(credit.Date, days[0].Date);
        Assert.Equal(12, days[0].Opening);
        Assert.Equal(12, days[0].Closing);
        Assert.Equal(0, days[0].Net);
        Assert.Equal(39.75m, days[0].Inflow);
        Assert.Equal(39.75m, days[0].Outflow);
        Assert.Equal(new[] { item, credit }, days[0].Entries);
        Assert.Equal(22m, days[1].Opening);
        Assert.Equal(1.50m, days[1].Closing);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Unreconciled_day_shows_turnover_without_an_invented_balance(int damage)
    {
        var credit = Move(1, 25m, "Release");
        var item = Move(1, -70m, "Train");
        var cash = new Dictionary<Guid, decimal> { [item.Id] = 6m };
        if (damage > 0) cash[credit.Id] = 71m;
        var day = Assert.Single(CashbookDay.FromBook([item, credit], t => t.Amount, damage < 0 ? null : cash));
        Assert.Null(day.Closing);
        Assert.Null(day.Opening);
        Assert.Equal(-45m, day.Net);
        Assert.Equal(2, day.Entries.Count);
    }

    [Fact]
    public void SameDayRefundAndChargesReconcileWithoutDoubleCountingDuesOrFunds()
    {
        var refund = Move(8, 40, "Refund");
        var ticket = Move(8, -90, "Travel");
        var grant = Move(8, -600, "Restricted");
        var dues = Move(6, 25, "Membership dues");
        var spent = Move(6, -5, "Postage");
        var rows = new[] { refund, ticket, Move(8, -25, "Travel"), grant, dues, spent };
        var balances = new Dictionary<Guid, decimal> { [refund.Id] = 45, [dues.Id] = 120 };
        var pages = CashbookMonth.FromBook(rows, e => e == grant ? 0m : e.Amount, balances);
        Assert.Equal(2, pages.Count);
        Assert.Equal(8, pages[0].Month.Month);
        Assert.Equal(120m, pages[0].Opening);
        Assert.Equal(45m, pages[0].Closing);
        Assert.Equal(40m, pages[0].Inflow);
        Assert.Equal(115m, pages[0].Outflow);
        Assert.Equal(115m, Assert.Single(pages[0].Spending).Value);
        Assert.Equal(100m, pages[1].Opening);
        Assert.Equal(pages[1].Closing, pages[0].Opening);
        Assert.Equal(25m, pages[1].MemberDues);
        Assert.Equal(25m, pages[1].Inflow);
    }

    [Fact]
    public void LargeOldBooksWithoutTrustworthyBalancesStillHaveKnownMovements()
    {
        var rows = Enumerable.Range(1, 15000).Select(_ => Move(1, -0.01m, "Print")).ToArray();
        var page = Assert.Single(CashbookMonth.FromBook(rows, e => e.Amount, null));
        Assert.Null(page.Opening);
        Assert.Null(page.Closing);
        Assert.Equal(150m, page.Outflow);
        Assert.Equal(150m, page.Spending["Print"]);
        Assert.Empty(CashbookMonth.FromBook([], e => e.Amount, null));
    }
}
