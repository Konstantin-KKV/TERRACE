using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CarriedPrint_one_original_breaks_a_split_vote_without_spending_the_football_reserve(bool tight)
    {
        var (world,game,owner,drawing,net)=SectionStart();
        var volunteer=game.SectionVolunteers(owner,net.Day).First();
        var original=game.CommissionSectionPrint(game.ReviewSectionPrint(owner,net.Id,drawing.Id,1,volunteer));
        var target=game.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Handball);
        SectionAllocation Quote(EventId? source=null)=>game.ReviewSectionPrint(owner,target.Id,drawing.Id,1,volunteer,source);
        Assert.Null(game.SectionCopy(Quote().Terms));
        Assert.Throws<InvalidOperationException>(()=>Quote(original.OrderId()));
        game.AdvanceTo(net.Day);
        var first=world.SectionPrints.Single();
        Assert.Equal(SectionDisplay.Shown,first.Result);
        Assert.Equal(10,first.Cells);
        var floor=Quote().Terms.FootballReserve;
        var limit=floor+target.Section.Price+80m;
        if(tight) game.Spend(owner,world.Organizations[owner].Cash-limit,"Existing commitments");
        var fresh=Quote();
        Assert.Equal(tight ? SectionLimit.Vote : (SectionLimit?)null,fresh.Limit);
        Assert.Equal(tight?1:2,fresh.Terms.Support);
        Assert.Equal(first,game.SectionCopy(fresh.Terms));
        var carry=Quote(first.OrderId());
        Assert.Null(carry.Limit);
        Assert.Equal(2,carry.Terms.Support);
        var mandate=carry.Terms.Carry!;
        Assert.Equal(2,mandate.Ballot.Count);
        Assert.Equal(80m,mandate.Ballot.Single(b=>b.Voter==Mikhail).Remake);
        Assert.Equal(0m,mandate.Ballot.Single(b=>b.Voter==volunteer).Remake);
        Assert.Equal(fresh.Terms.Support,mandate.Ballot.Count(b=>b.Supports(carry.Terms,fresh.Terms.Cost)));
        var payer=world.Organizations[owner].Cash;
        var debits=world.Transactions.Count;
        MotionSlot(world,tight ? "copy" : "choice");
        if(tight)
        {
            Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(fresh));
            Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(carry with
                {Terms=carry.Terms with {Carry=mandate with {Ballot=mandate.Ballot.Reverse().ToArray()}}}));
        }
        var paid=game.CommissionSectionPrint(carry);
        Assert.Equal(target.Section.Price,paid.Cost);
        Assert.Equal(payer-target.Section.Price,world.Organizations[owner].Cash);
        Assert.Equal(debits+1,world.Transactions.Count);
        Assert.Equal(-target.Section.Price,world.Transactions.Last().Amount);
        Assert.Null(game.SectionCopy(fresh.Terms));
        Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(carry));
        Assert.Equal(debits+1,world.Transactions.Count);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active=store.Load(path);
            Assert.Equal(paid,active.SectionPrints.Last());
            CampaignSimulator.ForLivePilot(active).AdvanceTo(target.Day);
            Assert.Equal(SectionDisplay.Shown,active.SectionPrints.Last().Result);
            Assert.Equal(2,active.Transactions.Count(t=>t.Category==SectionPrint.DebitType));
            Assert.Single(SectionCircuit.Earned(active.SectionPrints));
            store.Save(active,path,compress:false);
            Assert.Equal(active.SectionPrints,store.Load(path).SectionPrints);
            var originalSave=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(originalSave)!;
                Assert.Equal(315,root["FormatVersion"]!.GetValue<int>());
                change(root,root["SectionPrints"]![1]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=314);
            Reject((_,p)=>p["Carry"]=null);
            Reject((_,p)=>p["Carry"]!["Original"]!["Value"]=Guid.Empty);
            Reject((_,p)=>p["Carry"]!["Ballot"]![0]=null);
            Reject((_,p)=>p["Carry"]!["Ballot"]![1]=p["Carry"]!["Ballot"]![0]!.DeepClone());
            Reject((_,p)=>p["Carry"]!["Ballot"]![0]!["Remake"]=99);
            Reject((_,p)=>p["Volunteer"]!["Value"]=Mikhail.Value);
            Reject((root,_)=>root["Transactions"]!.AsArray().Last(t=>
                t!["Category"]!.GetValue<string>()==SectionPrint.DebitType)!["Amount"]=-18);
        });
    }
    [Fact]
    public void CarriedPrint_has_a_physical_owner_a_date_and_a_single_use_even_if_the_show_fails()
    {
        var (world,game,owner,drawing,net)=SectionStart();
        var volunteer=game.SectionVolunteers(owner,net.Day).First();
        var first=game.CommissionSectionPrint(game.ReviewSectionPrint(owner,net.Id,drawing.Id,1,volunteer));
        game.AdvanceTo(net.Day);
        var original=world.SectionPrints.Single();
        var hall=game.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Basketball);
        var third=game.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Handball);
        var fresh=game.ReviewSectionPrint(owner,hall.Id,drawing.Id,1,volunteer);
        var next=game.ReviewSectionPrint(owner,third.Id,drawing.Id,1,volunteer);
        var quote=fresh.Terms;
        Assert.Equal(original,game.SectionCopy(next.Terms));
        Assert.Null(game.SectionCopy(quote with { Volunteer=Mikhail }));
        Assert.Null(game.SectionCopy(quote with { Revision=2 }));
        Assert.Null(game.SectionCopy(quote with { Owner=default }));
        Assert.Null(game.SectionCopy(quote with { Artwork=default }));
        Assert.Null(game.SectionCopy(quote with { Day=net.Day.AddDays(6) }));
        Assert.Equal(original,game.SectionCopy(quote with { Day=net.Day.AddDays(28) }));
        Assert.Null(game.SectionCopy(quote with { Day=net.Day.AddDays(29) }));
        var spend=game.ReviewSectionPrint(owner,hall.Id,drawing.Id,1,volunteer,first.OrderId());
        var competing=game.ReviewSectionPrint(owner,third.Id,drawing.Id,1,volunteer,first.OrderId());
        game.CommissionSectionPrint(spend);
        Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(competing));
        Assert.Null(game.SectionCopy(next.Terms));
        game.BeginPersonalCareer(volunteer);
        game.BuySocietyTicket(game.SocietyCalendar().Single(o=>o.Game.Id==hall.Id));
        game.AdvanceTo(hall.Day);
        Assert.Equal(SectionDisplay.Unavailable,world.SectionPrints.Last().Result);
        Assert.Equal(SectionEntry.Present,world.Career!.SocietyDay(hall.Day)!.Result!.Entry);
        Assert.Empty(SectionCircuit.Earned(world.SectionPrints));
        var active=ReopenMotion(world);
        Assert.Equal(new[]{-16m,-hall.Section.Price},
            active.Transactions.Where(t=>t.Category==SectionPrint.DebitType).Select(t=>t.Amount));
        Assert.Equal(SectionDisplay.Unavailable,active.SectionPrints.Last().Result);
        Assert.False(CarriedPrint.Available(active.SectionPrints.Last() with { Result=SectionDisplay.Shown },next.Terms));
    }

    [Fact]
    public void CarriedPrint_cannot_use_protected_football_money_or_a_later_revision()
    {
        var (world,game,owner,drawing,net)=SectionStart();
        var volunteer=game.SectionVolunteers(owner,net.Day).First();
        var first=game.CommissionSectionPrint(game.ReviewSectionPrint(owner,net.Id,drawing.Id,1,volunteer));
        game.AdvanceTo(net.Day);
        var hall=game.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Handball);
        SectionAllocation Carry(int revision)=>game.ReviewSectionPrint(owner,hall.Id,drawing.Id,revision,volunteer,first.OrderId());
        var quote=Carry(1);
        game.SaveStandDesign(owner,drawing.Id,drawing.Name,StandSurface.LowerId,
            [drawing.Latest.Layers.Single() with { Colour=DesignColour.Blue }]);
        Assert.Throws<InvalidOperationException>(()=>Carry(2));
        game.Spend(owner,world.Organizations[owner].Cash-quote.Terms.FootballReserve-hall.Section.Price+1,"Existing commitments");
        var shortfall=Carry(1);
        Assert.Equal(SectionLimit.Vote,shortfall.Limit);
        Assert.Equal(0,shortfall.Terms.Support);
        Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(quote));
        Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(shortfall));
        Assert.Single(world.SectionPrints);
        Assert.Single(world.Transactions,t=>t.Category==SectionPrint.DebitType);
    }
}
