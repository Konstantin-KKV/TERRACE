using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Owner,StandDesign Drawing,SectionFixture Game)
        SectionStart()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.SelectedOrganizationId!.Value;
        var cut=new DesignElement(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
            { SecondaryColour=DesignColour.White };
        var drawing=sim.SaveStandDesign(owner,null,"North bank",StandSurface.LowerId,[cut]);
        var game=sim.GroupSectionCalendar(owner).First(f=>f.Section.Game==SectionGame.Volleyball);
        return (world,sim,owner,drawing,game);
    }

    [Fact]
    public void SectionPrints_pause_rejects_stale_quotes_and_settles_one_paid_order_with_the_original_art()
    {
        var (world,game,owner,drawing,fixture)=SectionStart();
        var person=game.SectionVolunteers(owner,fixture.Day).First();
        var quote=game.ReviewSectionPrint(owner,fixture.Id,drawing.Id,1,person);
        var before=world.Organizations[owner].Cash;
        game.SetSocietyEnabled(false);
        Assert.Empty(game.GroupSectionCalendar(owner));
        Assert.Throws<InvalidOperationException>(()=>game.CommissionSectionPrint(quote));
        Assert.Equal(before,world.Organizations[owner].Cash);
        game.SetSocietyEnabled(true);
        var print=game.CommissionSectionPrint(quote);
        game.SetSocietyEnabled(false);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var copy=store.Load(path);
            var active=CampaignSimulator.ForLivePilot(copy);
            Assert.Empty(active.GroupSectionCalendar(owner));
            Assert.True(copy.SectionDuty(person,fixture.Day));
            active.AdvanceTo(fixture.Day.AddDays(45));
            store.Save(copy,path);
            var restored=store.Load(path);
            var done=Assert.Single(restored.SectionPrints);
            Assert.Equal(SectionDisplay.Shown,done.Result);
            Assert.Equal(print.Artwork,done.Artwork);
            Assert.Single(restored.Transactions,t=>t.Category==SectionPrint.DebitType);
            Assert.Single(restored.History,h=>h.Type==SectionPrint.SettledType);
            var back=CampaignSimulator.ForLivePilot(restored);
            Assert.Contains(done.Artwork,back.ShownEditions(owner));
            var display=Assert.Single(back.ArtAppearances(done.Design,done.Revision));
            Assert.Equal(done.Artwork,display.Edition.HistoryId);
            Assert.Equal(done.Volunteer,Assert.Single(display.Holders));
            Assert.Equal(done.Match,display.Hall!.Id);
            Assert.Equal(done.Evidence(display.Hall,true).Id,display.Report);
            Assert.Empty(back.GroupSectionCalendar(owner));
            back.SetSocietyEnabled(true);
            Assert.NotEmpty(back.GroupSectionCalendar(owner));
        });
    }

    [Fact]
    public void SectionPrints_unpaid_design_keeps_all_unrelated_ledgers_absent_across_reload()
    {
        var (world,_,_,_,_)=SectionStart();
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            var json=JsonNode.Parse(original)!.AsObject();
            foreach (var feature in new[]{"SectionPrints","MotifReviews","CivicLife"})
                Assert.False(json.ContainsKey(feature),feature);
            Assert.True((int)json["FormatVersion"]! < 76);
            store.Save(store.Load(path),path);
            Assert.Equal(original,File.ReadAllText(path));
        });
    }

    [Fact]
    public void SectionPrints_bind_original_art_and_charter_consent_to_one_paid_section_date()
    {
        var (world,sim,owner,drawing,game)=SectionStart();
        var group=world.Organizations[owner];
        var member=sim.SectionVolunteers(owner,game.Day).First();
        var calendar=sim.GroupSectionCalendar(owner).ToList();
        Assert.Equal(4,calendar.Select(c=>c.Section.Game).Distinct().Count());
        var hockey=calendar.First(f=>f.Section.Game==SectionGame.IceHockey);
        Assert.Equal(SectionLimit.Football,sim.ReviewSectionPrint(owner,hockey.Id,drawing.Id,1,member).Limit);
        var offer=sim.ReviewSectionPrint(owner,game.Id,drawing.Id,1,member);
        Assert.Null(offer.Limit);
        Assert.Equal(2,offer.Terms.Required);
        Assert.Equal(2,offer.Terms.Support);
        Assert.Equal(16m,offer.Terms.Cost);
        Assert.Equal(80m,offer.Terms.FootballReserve);
        var original=world.Transactions.Count;
        var order=sim.CommissionSectionPrint(offer);
        Assert.True(world.SectionDuty(member,game.Day));
        Assert.Equal(group.Cash-16,world.Organizations[owner].Cash);
        Assert.Equal(original+1,world.Transactions.Count);
        Assert.Equal(order.Payment(),world.Transactions.Last());
        Assert.Equal(SectionLimit.Workshop,sim.ReviewSectionPrint(owner,game.Id,drawing.Id,1,member).Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(offer));
        var revised=sim.SaveStandDesign(owner,drawing.Id,drawing.Name,StandSurface.LowerId,
            [drawing.Latest.Layers.Single() with { Colour=DesignColour.Blue }]);
        Assert.Equal(2,revised.Latest.Number);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active=store.Load(path);
            Assert.Equal(order,Assert.Single(active.SectionPrints));
            CampaignSimulator.ForLivePilot(active).AdvanceTo(game.Day);
            var done=Assert.Single(active.SectionPrints);
            Assert.Equal(SectionDisplay.Shown,done.Result);
            Assert.Equal(1,done.Revision);
            Assert.True(active.SectionDuty(member,game.Day));
            Assert.Equal(drawing.Latest.HistoryId,done.Artwork);
            Assert.Empty(active.PassportStamps.Where(s=>s.CharacterId==member));
            Assert.Single(active.Transactions.Where(t=>t.Category==SectionPrint.DebitType));
            Assert.Equal(2,active.History.Count(h=>h.Type is SectionPrint.OrderedType or SectionPrint.SettledType));
            Assert.All(active.History.Where(h=>h.Type is SectionPrint.OrderedType or SectionPrint.SettledType),
                h=>Assert.Equal(owner,Assert.Single(h.RestrictedTo!)));
            store.Save(active,path);
            var saved=File.ReadAllText(path);
            Assert.Equal(done,Assert.Single(store.Load(path).SectionPrints));
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(saved)!;
                Assert.Equal(76,root["FormatVersion"]!.GetValue<int>());
                change(root,root["SectionPrints"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=74);
            Reject((root,_)=>root["SectionPrints"]=null);
            Reject((_,p)=>p["Support"]=1);
            Reject((_,p)=>p["Revision"]=2);
            Reject((_,p)=>p["Treasury"]=70);
            Reject((_,p)=>p["Volunteer"]!["Value"]=group.LeaderId!.Value.Value);
            Reject((_,p)=>p["Result"]=null);
            Reject((root,_)=>root["Transactions"]!.AsArray().First(t=>
                t!["Category"]!.GetValue<string>()==SectionPrint.DebitType)!["Amount"]=-1);
            Reject((root,_)=>root["History"]!.AsArray().First(h=>
                h!["Type"]!.GetValue<string>()==SectionPrint.SettledType)!["RestrictedTo"]=null);
        });
    }

    [Fact]
    public void SectionPrints_separate_event_charges_and_hold_the_print_rota_after_filing()
    {
        var (world,sim,owner,drawing,game)=SectionStart();
        var member=sim.SectionVolunteers(owner,game.Day).First();
        var events=sim.GroupSectionCalendar(owner).ToList();
        var handball=events.First(f=>f.Section.Game==SectionGame.Handball);
        var next=events.First(f=>f.Section.Game==SectionGame.Volleyball && f.Day>handball.Day);
        SectionAllocation Review(SectionFixture fixture)=>sim.ReviewSectionPrint(owner,fixture.Id,drawing.Id,1,member);
        var first=sim.CommissionSectionPrint(Review(game));
        var later=Review(handball);
        Assert.Equal(first.Treasury-first.Cost,later.Terms.Treasury);
        sim.FileProject(owner,drawing.Id.Value,drawing.Latest.HistoryId,true);
        Assert.Equal(SectionLimit.Edition,Review(handball).Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(later));
        sim.FileProject(owner,drawing.Id.Value,drawing.Latest.HistoryId,false);
        var second=sim.CommissionSectionPrint(Review(handball));
        Assert.NotEqual(first.Payment().Id,second.Payment().Id);
        Assert.NotEqual(first.OrderId(),second.OrderId());
        Assert.Equal(first.Treasury-first.Cost-second.Cost,world.Organizations[owner].Cash);
        Assert.Equal(SectionLimit.Workshop,Review(next).Limit);
        sim.FileProject(owner,drawing.Id.Value,drawing.Latest.HistoryId,true);
        sim.AdvanceTo(game.Day);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var active=store.Load(path);
            Assert.Equal(SectionDisplay.Shown,active.SectionPrints[0].Result);
            Assert.Equal(second,active.SectionPrints[1]);
            Assert.True(active.FiledProject(drawing.Id.Value));
            Assert.Equal(new[]{first.Payment(),second.Payment()},
                active.Transactions.Where(t=>t.Category==SectionPrint.DebitType));
        });
    }

    [Theory]
    [InlineData(GovernanceKind.Democratic,2)]
    [InlineData(GovernanceKind.CollectiveCouncil,2)]
    [InlineData(GovernanceKind.SingleLeader,1)]
    public void SectionPrints_require_authority_an_eligible_delegate_and_real_cash(GovernanceKind rules,int votes)
    {
        var (world,sim,owner,drawing,game)=SectionStart();
        var member=sim.SectionVolunteers(owner,game.Day).First();
        var group=world.Organizations[owner] with { Governance=rules };
        world.Organizations[owner]=group;
        SectionAllocation Review()=>sim.ReviewSectionPrint(owner,game.Id,drawing.Id,1,member);
        var approved=Review();
        Assert.Null(approved.Limit);
        Assert.Equal(votes,approved.Terms.Required);
        var transactions=world.Transactions.Count(t=>t.Category==SectionPrint.DebitType);
        world.Organizations[owner]=group with { Cash=8 };
        Assert.Equal(SectionLimit.Money,Review().Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(approved));
        world.Organizations[owner]=group with { Cash=110 };
        var refusal=Review();
        Assert.Equal(SectionLimit.Vote,refusal.Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(refusal with { Limit=null }));
        world.Organizations[owner]=group with { LeaderId=null };
        Assert.Equal(SectionLimit.Authority,Review().Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(approved));
        world.Organizations[owner]=group;
        sim.BeginPersonalCareer(member);
        Assert.Empty(sim.GroupSectionCalendar(owner));
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(approved));
        sim.SetPersonalMode(false);
        Assert.Equal(SectionLimit.Volunteer,Review().Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(approved));
        Assert.Equal(transactions,world.Transactions.Count(t=>t.Category==SectionPrint.DebitType));
        Assert.Equal(group.Cash,world.Organizations[owner].Cash);
        Assert.Empty(world.SectionPrints);
    }

    [Fact]
    public void SectionPrints_keep_the_sunk_cost_when_a_delegate_takes_a_personal_ticket()
    {
        var (world,sim,owner,drawing,game)=SectionStart();
        var member=sim.SectionVolunteers(owner,game.Day).First();
        var order=sim.CommissionSectionPrint(sim.ReviewSectionPrint(owner,game.Id,drawing.Id,1,member));
        sim.BeginPersonalCareer(member);
        var offer=sim.SocietyCalendar().Single(o=>o.Game.Id==game.Id);
        sim.BuySocietyTicket(offer);
        sim.AdvanceTo(game.Day);
        Assert.Equal(SectionDisplay.Unavailable,world.SectionPrints[0].Result);
        Assert.False(world.SectionDuty(member,game.Day));
        Assert.Equal(SectionEntry.Present,world.Career!.SocietyDay(game.Day)!.Result!.Entry);
        Assert.Equal(order.Payment(),Assert.Single(world.Transactions.Where(t=>t.Category==SectionPrint.DebitType)));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var active=store.Load(path);
            Assert.Equal(SectionDisplay.Unavailable,Assert.Single(active.SectionPrints).Result);
            Assert.Equal(SectionEntry.Present,active.Career!.SocietyDay(game.Day)!.Result!.Entry);
        });
    }
}
