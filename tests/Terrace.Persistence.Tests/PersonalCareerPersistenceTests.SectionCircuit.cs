using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_same_delegate_can_reuse_a_proven_edition_but_always_protects_the_football_booking(bool keepEdition)
    {
        var (world,game,owner,design,net)=SectionStart();
        var volunteer=game.SectionVolunteers(owner,net.Day).First();
        var second=game.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Handball);
        var first=game.CommissionSectionPrint(game.ReviewSectionPrint(owner,net.Id,design.Id,1,volunteer));
        if (!keepEdition)
            game.SaveStandDesign(owner,design.Id,design.Name,StandSurface.LowerId,
                [design.Latest.Layers.Single() with { Colour=DesignColour.Blue }]);
        game.CommissionSectionPrint(game.ReviewSectionPrint(owner,second.Id,design.Id,keepEdition?1:2,volunteer));
        var paid=SupporterYearbook.ForGroup(world,owner).HallBook(2026);
        Assert.Equal(2,paid.Count);
        Assert.Equal(0,SupporterYearbook.ForGroup(world,owner).Review(2026).Projects);
        Assert.All(paid,p=>Assert.True(p.Order && p.Citation==null));
        game.AdvanceTo(net.Day);
        Assert.DoesNotContain(SupporterYearbook.ForGroup(world,owner).HallBook(2026),p=>p.Citation!=null);
        game.AdvanceTo(second.Day.AddDays(1));
        var ledger=SupporterYearbook.ForGroup(world,owner).HallBook(2026);
        Assert.Equal(4,ledger.Count);
        var year=SupporterYearbook.ForGroup(world,owner).Review(2026);
        Assert.Equal(2,year.Projects);
        Assert.Equal(0,year.Visits);
        Assert.Equal(0,year.ClubProjects);
        Assert.Equal(34m,ledger.Where(h=>h.Order).Sum(h=>h.Print.Cost));
        Assert.All(ledger,h=>Assert.Equal("north-society",h.Society));
        Assert.Equal(2,ledger.Count(h=>!h.Order && h.Print.Result==SectionDisplay.Shown));
        Assert.Equal(keepEdition,ledger.Any(h=>h.Citation!=null));
        Assert.Empty(SectionCircuit.Earned(world.SectionPrints.Select(p=>p with {Result=SectionDisplay.Unavailable})));
        Assert.Empty(SectionCircuit.Earned(world.SectionPrints.Select(p=>p with {Game=net.Section.Game})));
        var next=game.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Handball);
        Assert.Null(SectionCircuit.ReturnVisit(world,owner,first.Artwork,default,second.Section.Game,next.Day));
        Assert.Null(SectionCircuit.ReturnVisit(world,owner,first.Artwork,volunteer,second.Section.Game,second.Day.AddDays(366)));
        if (keepEdition)
        {
            var honour=Assert.Single(ledger,h=>h.Citation!=null);
            Assert.Equal("north-seven",honour.Section);
            Assert.Equal(second.Day,honour.On);
            Assert.Equal(first.OrderId(),honour.Citation!.First.OrderId());
            Assert.NotNull(SectionCircuit.ReturnVisit(world,owner,first.Artwork,volunteer,second.Section.Game,second.Day.AddDays(365)));
        }
        game.SetSocietyEnabled(false);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var active=store.Load(path);
            Assert.Equal(ledger,SupporterYearbook.ForGroup(active,owner).HallBook(2026));
            var live=CampaignSimulator.ForLivePilot(active);
            live.SetSocietyEnabled(true);
            SectionAllocation Quote()=>live.ReviewSectionPrint(owner,next.Id,design.Id,1,volunteer);
            var plenty=Quote();
            var floor=plenty.Terms.FootballReserve;
            Assert.True(floor>0);
            live.Spend(owner,active.Organizations[owner].Cash-floor-plenty.Terms.Cost,"Existing commitments");
            var tight=Quote();
            Assert.Equal(keepEdition,tight.ReturningCrew!=null);
            Assert.Equal(keepEdition?null:SectionLimit.Vote,tight.Limit);
            Assert.Equal(plenty.Terms.Cost,tight.Terms.Cost);
            if (keepEdition)
            {
                Assert.Equal(2,tight.Terms.Support);
                var reloaded=store.Load(path);
                var accepted=CampaignSimulator.ForLivePilot(reloaded);
                accepted.SetSocietyEnabled(true);
                accepted.Spend(owner,reloaded.Organizations[owner].Cash-floor-plenty.Terms.Cost,"Existing commitments");
                accepted.CommissionSectionPrint(tight);
                Assert.Equal(floor,reloaded.Organizations[owner].Cash);
            }
            live.Spend(owner,1,"Postage");
            Assert.Equal(SectionLimit.Vote,Quote().Limit);
            Assert.Throws<InvalidOperationException>(()=>live.CommissionSectionPrint(tight));
            Assert.Equal(2,active.Transactions.Count(t=>t.Category==SectionPrint.DebitType));
        });
    }

    [Fact]
    public void A_December_order_and_a_January_display_belong_to_separate_years_and_only_the_commissioning_group()
    {
        var (world,game,owner,design,_)=SectionStart();
        game.AdvanceTo(new DateOnly(2026,12,16));
        var target=game.GroupSectionCalendar(owner).First(f=>f.Day.Year==2027 && f.Section.Game==SectionGame.Volleyball);
        var volunteer=game.SectionVolunteers(owner,target.Day).First();
        var paid=game.CommissionSectionPrint(game.ReviewSectionPrint(owner,target.Id,design.Id,1,volunteer));
        game.AdvanceTo(target.Day);
        var book=SupporterYearbook.ForGroup(world,owner);
        Assert.Equal(paid.OrderId(),Assert.Single(book.HallBook(2026)).Source);
        var outcome=Assert.Single(book.HallBook(2027));
        Assert.False(outcome.Order);
        Assert.Equal(0,book.Review(2026).Projects);
        Assert.Equal(1,book.Review(2027).Projects);
        Assert.Equal(target.Day,outcome.On);
        Assert.Equal(SectionDisplay.Shown,outcome.Print.Result);
        Assert.Null(outcome.Citation);
        var other=world.Organizations.Keys.First(id=>id!=owner);
        world.SelectOrganization(other);
        Assert.Empty(SupporterYearbook.ForGroup(world,other).HallBook(2027));
        Assert.Throws<InvalidOperationException>(()=>SupporterYearbook.ForGroup(world,owner));
    }
}
