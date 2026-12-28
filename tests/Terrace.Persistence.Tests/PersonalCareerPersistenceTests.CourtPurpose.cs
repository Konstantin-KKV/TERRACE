using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CourtPurpose.Football,CourtClass.Football)]
    [InlineData(CourtPurpose.Fitness,CourtClass.Fitness)]
    public void Directed_stub_sales_preserve_the_same_bids_but_pay_different_local_classes(CourtPurpose use,CourtClass sport)
    {
        var (world,sim,ticket)=StubCareer();
        Assert.Throws<InvalidOperationException>(()=>sim.OfferTicketForCharity(ticket.Id,StubReserve.Open,(CourtPurpose)999));
        var ordinary=CoastsLoad(world);
        var original=CampaignSimulator.ForLivePilot(ordinary).OfferTicketForCharity(ticket.Id,StubReserve.Open);
        var order=sim.OfferTicketForCharity(ticket.Id,StubReserve.Open,use);
        Assert.Equal(original.Winner(world.RandomSeed,[]),order.Winner(world.RandomSeed,[]));
        var held=CoastsLoad(world);
        var resumed=CampaignSimulator.ForLivePilot(held);
        Assert.Equal(0m,held.Career!.Charity!.Balance(use));
        resumed.AdvanceTo(order.Ends().AddDays(40));
        var project=held.Career.Charity;
        var sale=Assert.Single(project.Auctions);
        var credit=Assert.Single(held.Transactions,t=>t.Category==StubAuction.Credit);
        Assert.Equal(sale.Result!.Amount,credit.Amount);
        Assert.Equal(StubAuction.Fund(project.Venue,use),credit.Destination);
        Assert.NotEmpty(project.Grants);
        Assert.All(project.Grants,g=>
        {
            Assert.Equal(use,g.Purpose);
            Assert.Equal(sport,CourtSlot.At(project.Venue,g.Day)!.Value.Class);
            Assert.Equal(credit.Destination,Assert.Single(held.Transactions,t=>t.Id==g.Debit).Source);
        });
        Assert.Equal(project.Balance(),project.Balance(use));
        Assert.Equal(0m,project.Balance(CourtPurpose.AnyClass));
        Assert.InRange(project.Balance(),0m,credit.Amount);
        Assert.Throws<InvalidOperationException>(()=>resumed.OfferTicketForCharity(ticket.Id,StubReserve.Open));
        Console.WriteLine($"PURPOSE {use} receipts={credit.Amount} places={project.Grants.Count} left={project.Balance()} on={project.Grants[0].Day:yyyy-MM-dd}");
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(held,path);
            var text=File.ReadAllText(path);
            Assert.Equal(258,JsonNode.Parse(text)!["FormatVersion"]!.GetValue<int>());
            var restored=store.Load(path);
            Assert.Equal(project.Grants,restored.Career!.Charity!.Grants);
            Assert.Equal(held.Transactions,restored.Transactions);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(text)!;
                change(root,root["PersonalCareer"]!["Charity"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=257);
            Reject((_,fund)=>fund["Auctions"]![0]!["Purpose"]=0);
            Reject((_,fund)=>fund["Grants"]![0]!["Purpose"]=0);
            Reject((_,fund)=>fund["Auctions"]![0]!["Purpose"]=99);
            Reject((_,fund)=>fund["Grants"]![0]!["Purpose"]=99);
            Reject((node,_)=>node["Transactions"]!.AsArray().First(t=>
                t!["Category"]!.GetValue<string>()==StubAuction.Credit)!["Destination"]=StubAuction.Fund(project.Venue));
        });
    }

    [Fact]
    public void Directed_stub_balances_never_cross_discipline_or_blend_part_payments()
    {
        decimal any=4m;
        decimal Funds(CourtPurpose p)=>p switch { CourtPurpose.Fitness=>90m,CourtPurpose.Football=>6m,_=>any };
        Assert.Null(CourtCharity.Funding(CourtClass.Football,8m,Funds));
        any=8m;
        Assert.Equal(CourtPurpose.AnyClass,CourtCharity.Funding(CourtClass.Football,8m,Funds));
        Assert.Equal(CourtPurpose.Fitness,CourtCharity.Funding(CourtClass.Fitness,4m,Funds));
        Assert.Null(CourtCharity.Funding(CourtClass.Wrestling,3m,Funds));
    }
}
