using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class JointCoverTests
{
    internal static (WorldState World, CampaignSimulator Sim, ArtBrief Terms) FirstIssue(bool deploy=true,bool photograph=false)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var artist=sim.CareerChoices().Single(c=>c.Name=="Yuri Gromov").Id;
        sim.BeginPersonalCareer(artist);
        var terms=sim.DesignOffer(false,true)!;
        var job=sim.AnswerDesignOffer(terms,true);
        var motif=new ArtCut("White band",10,DesignColour.Red,DesignColour.White,ArtMotif.Band,DesignMaterial.Paper,0);
        sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(motif).Study!,true);
        sim.BookPersonalTrip(terms.Fixture,PersonalTravel.HomeTicket);
        sim.SetPersonalMode(false);
        world.SelectOrganization(terms.Client);
        if (deploy) sim.ConfirmChoreography(terms.Client,terms.Fixture,StandDesignCatalog.LayoutIdFor(world.StandDesigns.Single().Id,1));
        sim.SetPersonalMode(true);
        var date=world.Fixtures.Single(f=>f.Id==terms.Fixture).Date;
        sim.AdvanceTo(date);
        sim.DraftDispatch(terms.Fixture,PressDesk.InTheEnd,"We held up our first two-colour band.");
        sim.PublishDispatch(terms.Fixture);
        if (photograph)
        {
            sim.AdvanceTo(date.AddDays(1));
            var image=sim.DevelopDisplay(sim.FrameDisplay(terms.Fixture,PressLens.Detail)!);
            sim.ShareDispatch(terms.Fixture,image.Id);
        }
        else sim.ShareDispatch(terms.Fixture);
        sim.AdvanceTo(date.AddDays(1));
        return (world,sim,terms);
    }

    [Theory]
    [InlineData(PrintSupplier.Express,8,3)]
    [InlineData(PrintSupplier.Cooperative,20,3)]
    [InlineData(PrintSupplier.CopyShop,40,4)]
    public void Original_commission_can_fund_a_joint_issue_but_only_real_sales_pay_the_coauthor(PrintSupplier supplier,int qty,int price)
    {
        var (world,sim,terms)=FirstIssue();
        var co=terms.Contributor!.Value;
        var before=world.PersonalBalance(co);
        var ordinary=sim.QuotePublication(terms.Fixture,qty,price,supplier);
        var quote=sim.QuotePublication(terms.Fixture,qty,price,supplier,true);
        Assert.True(quote.High>=ordinary.High);
        Assert.Equal(ordinary.Required,quote.Required);
        var order=sim.OrderPublication(terms.Fixture,qty,price,supplier,true);
        Assert.Equal(co,order.Cover!.Partner);
        Assert.Equal(before,world.PersonalBalance(co));
        var store=new JsonCampaignStore();
        var path=Path.GetTempFileName();
        try
        {
            store.Save(world,path);
            var paid=store.Load(path);
            var next=CampaignSimulator.ForLivePilot(paid);
            next.AdvanceTo(order.Due!.Value);
            if (paid.Career!.Press!.Publication!.Last().CanDiscount) next.ManagePublication(PrintAction.Markdown);
            next.AdvanceTo(order.Due.Value.AddDays(7));
            var ledger=paid.Career.Press.Publication!;
            var sales=ledger.Sum(r=>r.Revenue);
            var share=ledger.Sum(r=>r.Royalty);
            Assert.Equal(sales*.25m,share);
            Assert.Equal(before+share,paid.PersonalBalance(co));
            Assert.Equal(sales-share,ledger.Last().Till);
            Assert.Equal(sales-share,next.ManagePublication(PrintAction.Close).Transfer);
            Assert.Throws<InvalidOperationException>(()=>next.ManagePublication(PrintAction.Close));
            store.Save(paid,path);
            var loaded=store.Load(path);
            Assert.Equal(before+share,loaded.PersonalBalance(co));
            var original=File.ReadAllText(path);
            var node=JsonNode.Parse(original)!;
            Assert.Equal(71,(int)node["FormatVersion"]!);
            void Reject(Action<JsonNode> edit)
            {
                var altered=JsonNode.Parse(original)!;
                edit(altered);
                File.WriteAllText(path,altered.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(n=>n["FormatVersion"]=66);
            Reject(n=>n["PersonalCareer"]!["Press"]!["Publication"]![0]!["Cover"]!["OpeningReach"]=40);
            if (share>0)
                Reject(n=>n["Transactions"]!.AsArray().First(t=>(string?)t!["Category"]==JointCover.PaymentCategory)!["Amount"]=22);
            Console.WriteLine($"JOINT {supplier} qty={qty} cost={order.Expense} sold={ledger.Sum(r=>r.Sold)} gross={sales} partner={share}");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void An_unperformed_design_has_no_right_to_the_stall_and_a_cancelled_one_pays_no_share()
    {
        var (_,unused,brief)=FirstIssue(false);
        Assert.Throws<InvalidOperationException>(()=>unused.OrderPublication(brief.Fixture,8,3,joint:true));
        var (world,sim,job)=FirstIssue();
        sim.OrderPublication(job.Fixture,20,3,joint:true);
        var closed=sim.ManagePublication(PrintAction.Close);
        Assert.Equal(20,closed.Discarded);
        Assert.DoesNotContain(world.Transactions,t=>t.Category==JointCover.PaymentCategory);
    }
}
