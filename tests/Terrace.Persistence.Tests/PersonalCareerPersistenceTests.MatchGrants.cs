using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Game,Fixture Fixture,MatchdayPlan Invoice)
        LocalInvoice(bool away)
    {
        var world=CircuitStarts.Create(99,false,PrintGroup);
        var game=CampaignSimulator.ForLivePilot(world);
        var fixture=world.Fixtures.Single(f=>f.Kind==FootballFixtureKind.Club &&
            (away?f.AwayClubId:f.HomeClubId)==world.Organizations[PrintGroup].ClubId &&
            f.Date==new DateOnly(2026,7,away?24:10));
        var booking=game.ConfirmMatchdayPlan(PrintGroup,fixture.Id,
            away?MatchdayPlanCatalog.AwayRail:MatchdayPlanCatalog.HomeBanner);
        return (world,game,fixture,booking);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MatchGrant_reconciles_attendance_an_ordinary_invoice_and_a_single_donor_release(bool away)
    {
        var (world,game,match,booking)=LocalInvoice(away);
        var id=booking.OrganizationId;
        Assert.Empty(game.ViewBranches(id).Sites);
        Assert.Empty(game.ViewFinances(id).Expenses);
        var fund=game.HoldFundraiser(id,away?BranchPolicy.AwayTravel:BranchPolicy.LocalBanner);
        Assert.Empty(game.MatchGrants(id));
        foreach (var old in BranchPolicy.Expenses)
        {
            Assert.Throws<InvalidOperationException>(()=>game.PayBudgetExpense(id,old.Id,null));
            Assert.Throws<InvalidOperationException>(()=>game.PayBudgetExpense(id,old.Id,fund.Id));
        }
        game.AdvanceTo(match.Date);
        var paid=world.Organizations[id].Cash;
        var grant=Assert.Single(game.MatchGrants(id));
        Assert.Equal(60,grant.Amount);
        Assert.Equal(away?106.20m:73.60m,grant.Invoice);
        var cash=paid+fund.Balance;
        var payments=world.Transactions.ToArray();
        Assert.Throws<InvalidOperationException>(()=>game.SettleMatchGrant(grant with { Amount=grant.Invoice }));
        Assert.Equal(payments,world.Transactions);
        var receipt=game.SettleMatchGrant(grant);
        Assert.Throws<InvalidOperationException>(()=>game.SettleMatchGrant(grant));
        Assert.Equal(cash,world.Organizations[id].Cash);
        Assert.Equal(0,world.RestrictedFunds.Single(f=>f.Id==fund.Id).Balance);
        Assert.Equal(grant.Invoice-grant.Amount,game.DuesPlan(id,match.Date.AddDays(1)).AnnualWork);
        Assert.Equal(payments,world.Transactions.Take(payments.Length));
        var transfer=Assert.Single(world.Transactions.Skip(payments.Length));
        Assert.Equal(grant.Amount,transfer.Amount);
        var history=world.History.Single(h=>h.Id==receipt);
        Assert.Equal(id,Assert.Single(history.RestrictedTo!));
        Assert.Contains(booking.TransactionId,history.RelatedEntityIds);
        Assert.Contains(transfer.Id,history.RelatedEntityIds);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var reloaded=store.Load(path);
            Assert.Equal(cash,reloaded.Organizations[id].Cash);
            var back=CampaignSimulator.ForLivePilot(reloaded);
            Assert.Empty(back.MatchGrants(id));
            Assert.Throws<InvalidOperationException>(()=>back.SettleMatchGrant(grant));
            back.AdvanceTo(match.Date.AddYears(5));
            store.Save(reloaded,path);
            var later=store.Load(path);
            Assert.Equal(transfer,Assert.Single(later.Transactions,t=>t.Category==MatchGrant.Account));
            Assert.Single(later.History,h=>h.Id==receipt);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MatchGrant_no_payment_for_cancelled_or_unrelated_expenses(bool cancel)
    {
        var (world,game,match,invoice)=LocalInvoice(true);
        var id=invoice.OrganizationId;
        var gifts=game.HoldFundraiser(id,cancel?BranchPolicy.AwayTravel:BranchPolicy.LocalBanner);
        if (cancel) game.CancelAwayTravel(id,match.Id);
        game.AdvanceTo(match.Date);
        Assert.Empty(game.MatchGrants(id));
        Assert.Equal(60,world.RestrictedFunds.Single(f=>f.Id==gifts.Id).Balance);
        Assert.DoesNotContain(world.Transactions,t=>t.Category==MatchGrant.Account);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MatchGrant_waiting_for_more_gifts_can_cover_the_bill_but_only_within_the_window(bool wait)
    {
        var (world,game,match,invoice)=LocalInvoice(false);
        var id=invoice.OrganizationId;
        game.HoldFundraiser(id,BranchPolicy.LocalBanner);
        game.AdvanceTo(match.Date);
        var stale=Assert.Single(game.MatchGrants(id));
        game.AdvanceTo(match.Date.AddDays(27));
        var raised=game.HoldFundraiser(id,BranchPolicy.LocalBanner);
        Assert.Throws<InvalidOperationException>(()=>game.SettleMatchGrant(stale));
        var current=Assert.Single(game.MatchGrants(id));
        Assert.Equal(invoice.Cost,current.Amount);
        Assert.Equal(120,current.Available);
        if (wait)
        {
            game.AdvanceTo(match.Date.AddDays(28));
            Assert.Empty(game.MatchGrants(id));
            Assert.Throws<InvalidOperationException>(()=>game.SettleMatchGrant(current));
            Assert.Equal(raised.Balance,world.RestrictedFunds.Single(f=>f.Id==raised.Id).Balance);
            return;
        }
        game.SettleMatchGrant(current);
        Assert.Empty(game.MatchGrants(id));
        Assert.Equal(120-invoice.Cost,world.RestrictedFunds.Single(f=>f.Id==raised.Id).Balance);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(120-invoice.Cost,store.Load(path).RestrictedFunds.Single(f=>f.Id==raised.Id).Balance);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(100,(int)json["FormatVersion"]!);
            foreach (var change in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=99,
                x=>x["RestrictedFunds"]![0]!["PurposeId"]=BranchPolicy.AwayTravel,
                x=>x["RestrictedFunds"]![0]!["Movements"]![2]!["ExpenseId"]=null,
                x=>x["RestrictedFunds"]![0]!["Movements"]![2]!["Amount"]=60,
                x=>x["History"]!.AsArray().First(h=>(string?)h!["Type"]==MatchGrant.Evidence)!["RestrictedTo"]=null,
                x=>x["History"]!.AsArray().First(h=>(string?)h!["Type"]==MatchGrant.Evidence)!["Description"]="other",
                x=>x["Transactions"]!.AsArray().First(t=>(string?)t!["Category"]==MatchGrant.Account)!["Source"]="elsewhere"
            })
            {
                var copy=json.DeepClone();
                change(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
