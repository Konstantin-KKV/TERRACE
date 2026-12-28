using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Owner,Fixture First,StandDesignId Design) Origin(bool seasonTicket=false)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var first = sim.UpcomingMatchdays(owner).First();
        if(seasonTicket)
        {
            sim.BeginPersonalCareer(world.Organizations[owner].LeaderId!.Value);
            sim.BuyHomeBook(sim.PreviewHomeBook(first.Id)!);
            sim.BuyHomeBook(sim.PreviewHomeBook(first.Id)!);
            sim.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
            sim.SetPersonalMode(false);
        }
        var stripe = new DesignElement(DesignElementKind.Cards,0,0,1,12,DesignColour.Red,DesignMaterial.Card)
        {
            SecondaryColour = DesignColour.White, LayerId = Guid.Parse("93010000-0000-0000-0000-000000000001")
        };
        var design = sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[stripe]);
        sim.ConfirmChoreography(owner,first.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        Assert.Equal(EndBlock.NoWitness,sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!.Block);
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        var quote = sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!;
        Assert.Null(quote.Block);
        Assert.Equal(first.Id,quote.First!.Fixture);
        Assert.Equal(StandSurface.LowerId,quote.First.Sector);
        return (world,sim,owner,first,design.Id);
    }

    private static void Saved(WorldState world,Action<string,JsonCampaignStore> run)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            run(path,store);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Home_exchange_transferred_pass_uses_only_the_new_ground_inventory()
    {
        var (world,sim,g,first,_)=Origin(true);
        var move=sim.FileEnd(sim.ReviewEnd(g,HeritageGoal.MuseumPlate,true)!);
        var next=world.Fixtures.First(f=>GroundTransfer.Home(f) && f.Date>move.LastMatch);
        sim.SetPersonalMode(true);
        sim.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
        var stock=sim.HomePlaces(next.Id)!;
        Assert.Equal(GroundTransfer.Wharf.Id,stock.Ground);
        Assert.Equal(new[]{4,0,2},stock.Inventory.Select(s=>s.Places));
        Assert.Null(stock.Inventory.Single(s=>s.Section==HomeSection.Gallery).Option);
        sim.ExchangeHome(stock.Inventory.Single(s=>s.Section==HomeSection.Level).Option!);
        Saved(world,(path,store)=>
        {
            var revised=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(revised);
            play.AdvanceTo(next.Date);
            Assert.True(play.HomePlaces(next.Id)!.Used);
            Assert.Equal(GroundTransfer.Wharf.Name,revised.PassportStamps.Single(s=>s.FixtureId==next.Id &&
                s.CharacterId==revised.Career!.CharacterId).Ground);
        });
    }

    [Fact]
    public void Home_access_future_dates_move_without_a_second_debit_or_rewriting_the_original_ground()
    {
        var (world,sim,owner,first,_)=Origin(true);
        var move=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        var last=world.Fixtures.First(f=>GroundTransfer.Home(f) && f.Date>move.LastMatch);
        sim.SetPersonalMode(true);
        Saved(world,(path,store)=>
        {
            var next=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(next);
            var card=next.Career!.HomeBooks!.Single();
            var actor=next.Career.CharacterId;
            var price=next.PersonalBalance(actor);
            Assert.Equal(GroundTransfer.Bank,next.GroundIdOf(first));
            Assert.Equal(GroundTransfer.Wharf.Id,next.GroundIdOf(last));
            Assert.All(card.Pass!.Places,p=>Assert.Equal(GroundTransfer.Bank,p.Ground));
            Assert.Equal(0m,play.PersonalTripOffers(last.Id).Single().Cost);
            play.BookPersonalTrip(last.Id,PersonalTravel.HomeTicket);
            Assert.Equal(price,next.PersonalBalance(actor));
            play.AdvanceTo(last.Date);
            store.Save(next,path);
            var end=store.Load(path);
            var used=end.Career!.Trips;
            Assert.Equal(2,used.Count);
            Assert.All(used,t=>Assert.Equal(card.Pass.Payment,t.TransactionId));
            Assert.Single(end.Transactions,t=>t.Id==card.Pass.Payment);
            Assert.Single(end.PassportStamps,s=>s.CharacterId==actor && s.FixtureId==first.Id);
            Assert.Single(end.PassportStamps,s=>s.CharacterId==actor && s.FixtureId==last.Id);
            Assert.Equal(GroundTransfer.Bank,end.Career.HomeBooks!.Single().Pass!.Places.Last().Ground);
            Assert.Equal(GroundTransfer.Wharf.Id,end.GroundIdOf(last));
        });
    }

    [Fact]
    public void Heritage_no_intervention_and_future_prepaid_design_keep_the_original_ground()
    {
        var (world,sim,owner,_,design) = Origin();
        var review = sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!;
        var later = world.Fixtures.First(f => GroundTransfer.Home(f) && f.Date > review.LastMatch);
        sim.ConfirmChoreography(owner,later.Id,StandDesignCatalog.LayoutIdFor(design,1));
        Assert.Equal(EndBlock.PriorBooking,sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!.Block);
        Assert.Throws<InvalidOperationException>(() => sim.FileEnd(review));
        sim.AdvanceTo(later.Date.AddDays(1));
        Assert.Empty(world.History.Where(h => h.Type == GroundTransfer.FiledKind));
        Assert.Equal(GroundTransfer.Bank,world.GroundIdOf(later));
        Assert.False(world.Venues.ContainsKey(GroundTransfer.Wharf.Id));
        Saved(world,(path,store) =>
        {
            Assert.DoesNotContain("OldEnd",File.ReadAllText(path));
            Assert.Null(store.Load(path).OldEnd);
        });
    }

    [Fact]
    public void Heritage_preserves_a_withdrawn_design_and_never_uses_it_as_the_final_display()
    {
        var (world,sim,owner,_,design) = Origin();
        var petition = sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!);
        sim.ConfirmMatchdayPlan(owner,petition.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,petition.Farewell,StandDesignCatalog.LayoutIdFor(design,1));
        sim.CancelChoreography(owner,petition.Farewell,"Withdrawn by the steward");
        sim.AdvanceTo(petition.ClosedOn());
        var retained = Assert.Single(world.Choreographies,c => c.FixtureId == petition.Farewell);
        Assert.NotNull(retained.Cancellation);
        Assert.Null(retained.Outcome);
        Assert.Equal(HeritageDecision.NoSectorDisplay,world.OldEnd!.Settlement!.Review.Decision);
        Assert.Single(world.Transactions,t => t.Id == retained.TransactionId && t.Amount == -retained.Cost);
        Saved(world,(path,store) =>
        {
            var restored = store.Load(path);
            Assert.Equal(retained.Cancellation,restored.Choreographies.Single(c => c.Id == retained.Id).Cancellation);
            Assert.Null(restored.OldEnd!.Settlement!.Debit);
        });
    }

    [Theory]
    [InlineData(HeritageGoal.MuseumPlate,false,false,HeritageDecision.NoReturningWitness)]
    [InlineData(HeritageGoal.MuseumPlate,true,false,HeritageDecision.Acquired)]
    [InlineData(HeritageGoal.PreserveGate,true,false,HeritageDecision.NoSectorDisplay)]
    [InlineData(HeritageGoal.PreserveGate,true,true,HeritageDecision.Protected)]
    public void Heritage_actual_attendance_and_returning_art_control_the_independent_decision(
        HeritageGoal goal,bool attend,bool repeat,HeritageDecision expected)
    {
        var (world,sim,owner,first,design) = Origin();
        var quote = sim.ReviewEnd(owner,goal,true)!;
        var petition = sim.FileEnd(quote);
        Assert.Throws<InvalidOperationException>(() => sim.FileEnd(quote));
        var later = world.Fixtures.First(f => GroundTransfer.Home(f) && f.Date > petition.LastMatch);
        Assert.Equal(GroundTransfer.Bank,world.GroundIdOf(first));
        Assert.Equal(GroundTransfer.Wharf.Id,world.GroundIdOf(later));
        Assert.Equal(GroundTransfer.Bank,world.GroundIdOf(world.Fixtures.Single(f => f.Id == petition.Farewell)));
        Assert.Throws<InvalidOperationException>(() => sim.OpenMuseumExhibition(owner,[petition.Plate()]));
        if (attend) sim.ConfirmMatchdayPlan(owner,petition.Farewell,MatchdayPlanCatalog.HomeBanner);
        if (repeat) sim.ConfirmChoreography(owner,petition.Farewell,StandDesignCatalog.LayoutIdFor(design,1));
        sim.ConfirmMatchdayPlan(owner,later.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(petition.LastMatch);
        Assert.Null(world.OldEnd!.Settlement);
        var farewell = Assert.Single(world.History,h => h.Type == GroundTransfer.FarewellKind);
        Assert.Equal(farewell.Id,world.OldEnd.FarewellRecord);
        Assert.Equal(attend,world.Memories.Any(m => m.HistoricalEventId == farewell.Id));
        Saved(world,(path,store) =>
        {
            var resumed = store.Load(path);
            var active = CampaignSimulator.ForLivePilot(resumed);
            active.AdvanceTo(petition.ClosedOn());
            var decision = resumed.OldEnd!.Settlement!;
            Assert.Equal(expected,decision.Review.Decision);
            Assert.Equal(expected is HeritageDecision.Acquired or HeritageDecision.Protected,decision.Debit != null);
            Assert.True(decision.Review.Collected > 0);
            if (decision.Debit != null)
                Assert.Equal(-petition.Target(),resumed.Transactions.Single(t => t.Id == decision.Debit).Amount);
            if (expected == HeritageDecision.Acquired)
            {
                active.OpenMuseumExhibition(owner,[petition.Plate()]);
                Assert.Throws<InvalidOperationException>(() => active.OpenMuseumExhibition(owner,[petition.Plate()]));
                var other = resumed.Organizations.Keys.First(id => id != owner);
                Assert.Throws<InvalidOperationException>(() => active.OpenMuseumExhibition(other,[petition.Plate()]));
            }
            else Assert.Throws<InvalidOperationException>(() => active.OpenMuseumExhibition(owner,[petition.Plate()]));
            active.AdvanceTo(later.Date.AddDays(2));
            Assert.Contains(resumed.PassportStamps,s => s.FixtureId == first.Id && s.Ground == "North Bank Ground");
            Assert.Contains(resumed.PassportStamps,s => s.FixtureId == later.Id && s.Ground == GroundTransfer.Wharf.Name);
            Assert.Single(resumed.History,h => h.Type == GroundTransfer.ClosedKind);
            var anniversary = first.Date.AddYears(1);
            active.AdvanceTo(anniversary);
            Assert.Equal(anniversary,active.EndAnniversaryFor(owner));
            var note = active.PublishEndAnniversary(owner,anniversary);
            Assert.Throws<InvalidOperationException>(() => active.PublishEndAnniversary(owner,anniversary));
            Assert.Equal(-8m,resumed.Transactions.Single(t => t.Id == note.Debit).Amount);
            active.AdvanceTo(anniversary.AddDays(14));
            Assert.Null(active.EndAnniversaryFor(owner));
            store.Save(resumed,path,compress:true);
            var loaded = store.Load(path);
            Assert.Equal(decision,loaded.OldEnd!.Settlement);
            Assert.Equal(note,Assert.Single(loaded.OldEnd.Editions));
            Assert.Equal(expected == HeritageDecision.Acquired,loaded.OldEnd.OwnsPlate(owner,petition.Plate()));
        });
    }

    [Fact]
    public void Heritage_declined_match_and_insufficient_member_income_keep_funding_separate()
    {
        var (world,sim,owner,_,design) = Origin();
        sim.AdvanceTo(new DateOnly(2026,7,18));
        var petition = sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.PreserveGate,false)!);
        sim.ConfirmMatchdayPlan(owner,petition.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,petition.Farewell,StandDesignCatalog.LayoutIdFor(design,1));
        sim.AdvanceTo(petition.ClosedOn());
        var decision = world.OldEnd!.Settlement!;
        Assert.True(decision.Review.Collected < petition.Target());
        Assert.Equal(HeritageDecision.Unfunded,decision.Review.Decision);
        Assert.Null(decision.Debit);
        Assert.Single(world.Transactions,t => t.Category == GroundTransfer.Filing);
        Assert.DoesNotContain(world.Transactions,t => t.Category == GroundTransfer.Conservation);
    }

    [Fact]
    public void Ground_retrospective_uses_the_dated_venue_and_never_uses_an_unpublished_display()
    {
        var (world,sim,owner,first,design)=Origin();
        Assert.Null(sim.DisplayRetrospective(owner));
        var site=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!);
        sim.ConfirmMatchdayPlan(owner,site.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,site.Farewell,StandDesignCatalog.LayoutIdFor(design,1));
        sim.AdvanceTo(site.ClosedOn());
        var job=sim.RestoreGate(sim.ReviewGate(owner,GateContract.Regular)!);
        sim.AdvanceTo(first.Date.AddYears(1));
        var after=world.OldEnd!;
        var news=sim.DisplayRetrospective(owner)!;
        Assert.Equal(site.First.Report,news.Report);
        Assert.Equal(site.First.On,news.Day);
        Assert.Equal(first.Id,news.Fixture);
        Assert.Equal(GroundTransfer.Bank,news.Site);
        Assert.True(news.Participants>0);
        Assert.NotEqual(job.Order,news.Report);
        Assert.Null(sim.PublishedNewsItem(owner,after.Refit!.Reopened!.Value));
        Saved(world,(path,store)=>
        {
            var restored=store.Load(path);
            var active=CampaignSimulator.ForLivePilot(restored);
            Assert.Equal(news,active.DisplayRetrospective(owner));
            if(Environment.GetEnvironmentVariable("TERRACE_QA_RETRO_OUT") is { } folder)
                store.Save(restored,Path.Combine(folder,"ground.json.gz"),compress:true);
            var index=restored.History.FindIndex(h=>h.Id==news.Report);
            restored.History[index]=restored.History[index] with {RestrictedTo=[owner]};
            Assert.Null(active.DisplayRetrospective(owner));
            active.AdvanceTo(site.LastMatch.AddYears(1));
            Assert.Equal(after.Settlement!.Review.Art,active.DisplayRetrospective(owner)!.Report);
        });
    }

    [Theory]
    [InlineData(GateContract.Regular,26,14,8)]
    [InlineData(GateContract.Express,29,3,4)]
    public void Gate_repairs_change_the_anniversary_cost_preserving_two_real_revisions(GateContract method,int price,int days,int firstCost)
    {
        var (world,sim,owner,first,design)=Origin();
        Assert.Null(sim.ReviewGate(owner,method));
        var plan=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!);
        StandDesign Revision(DesignColour colour)
        {
            var layer=new DesignElement(DesignElementKind.Cards,0,0,2,12,colour,DesignMaterial.Card)
            {SecondaryColour=DesignColour.White,LayerId=Guid.Parse("93010000-0000-0000-0000-000000000001")};
            return sim.SaveStandDesign(owner,design,"North",StandSurface.LowerId,[layer]);
        }
        var second=Revision(DesignColour.Blue);
        sim.ConfirmMatchdayPlan(owner,plan.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,plan.Farewell,StandDesignCatalog.LayoutIdFor(design,2));
        sim.AdvanceTo(plan.ClosedOn());
        var original=world.OldEnd!;
        Assert.Equal(HeritageDecision.Protected,original.Settlement!.Review.Decision);
        var stale=sim.ReviewGate(owner,method)!;
        var third=Revision(DesignColour.Green);
        var birthday=first.Date.AddYears(1);
        sim.AdvanceTo(birthday.AddDays(-7));
        Assert.Throws<InvalidOperationException>(()=>sim.RestoreGate(stale));
        if(method==GateContract.Regular && Environment.GetEnvironmentVariable("TERRACE_QA_GATE_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,"old.json.gz"),compress:true);

        var quote=sim.ReviewGate(owner,method)!;
        var works=sim.RestoreGate(quote);
        Assert.Throws<InvalidOperationException>(()=>sim.RestoreGate(quote));
        Assert.Equal(quote.Cash-price,world.Organizations[owner].Cash);
        Assert.Equal(world.CurrentDate.AddDays(days),works.Due());
        Assert.False(world.OldEnd!.OwnsPlate(owner,plan.Plate()));
        Saved(world,(path,store)=>
        {
            var loaded=store.Load(path);
            var active=CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(works,loaded.OldEnd!.Refit);
            Assert.Null(active.ReviewGate(owner,method));
            active.AdvanceTo(birthday);
            var firstIssue=active.PublishEndAnniversary(owner,birthday);
            Assert.Equal(-(decimal)firstCost,loaded.Transactions.Single(t=>t.Id==firstIssue.Debit).Amount);
            if(method==GateContract.Regular) Assert.Null(loaded.OldEnd!.Refit!.Reopened);
            active.AdvanceTo(birthday.AddYears(1));
            var later=active.PublishEndAnniversary(owner,loaded.CurrentDate);
            Assert.Equal(-4m,loaded.Transactions.Single(t=>t.Id==later.Debit).Amount);
            var proof=Assert.Single(loaded.History,h=>h.Type==GateRefit.Open);
            Assert.Equal(works.Due(),proof.Date);
            Assert.Contains(original.First.Report.Value,proof.RelatedEntityIds);
            Assert.Contains(second.Revisions[0].HistoryId.Value,proof.RelatedEntityIds);
            Assert.Contains(second.Revisions[1].HistoryId.Value,proof.RelatedEntityIds);
            Assert.DoesNotContain(third.Revisions[2].HistoryId.Value,proof.RelatedEntityIds);
            Assert.False(active.IsHistoryVisibleTo(proof,loaded.Organizations.Keys.First(x=>x!=owner)));
            store.Save(loaded,path);
            Assert.Equal(proof.Id,store.Load(path).OldEnd!.Refit!.Reopened);
            var json=File.ReadAllText(path);
            void Reject(Action<JsonNode> mutate)
            {
                var node=JsonNode.Parse(json)!;
                mutate(node);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(n=>n["OldEnd"]!["Refit"]!["Reopened"]=null);
            Assert.Equal(212,JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>());
            Reject(n=>n["FormatVersion"]=81);
            Reject(n=>n["OldEnd"]!["Refit"]!["Contract"]=44);
            Reject(n=>n["OldEnd"]!["Refit"]!["Started"]="2027-01-01");
            Reject(n=>n["History"]!.AsArray().Single(r=>r!["Type"]!.GetValue<string>()==GateRefit.Open)!["RelatedEntityIds"]![8]=Guid.NewGuid());
        });
    }

    [Fact]
    public void Heritage_rejects_rewritten_dates_venue_sale_and_false_evidence()
    {
        var (world,sim,owner,_,_) = Origin();
        var plan = sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        sim.ConfirmMatchdayPlan(owner,plan.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(plan.ClosedOn());
        sim.OpenMuseumExhibition(owner,[plan.Plate()]);
        Saved(world,(path,store) =>
        {
            var json = File.ReadAllText(path);
            Assert.Equal(81,JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>());
            Assert.Equal(plan.First,store.Load(path).OldEnd!.First);
            void Reject(Action<JsonNode,JsonNode> mutate)
            {
                var node = JsonNode.Parse(json)!;
                mutate(node,node["OldEnd"]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_) => node["FormatVersion"] = 77);
            Reject((node,_) => node["OldEnd"] = null);
            Reject((_,file) => file["First"]!["Witness"]!["Value"] = Guid.Empty);
            Reject((_,file) => file["First"]!["Sector"] = StandSurface.CentreId);
            Reject((_,file) => file["LastMatch"] = plan.Filed.ToString("yyyy-MM-dd"));
            Reject((_,file) => file["Settlement"]!["Debit"] = plan.Fee);
            Reject((_,file) => file["Settlement"]!["Review"]!["Collected"] = 5000);
            Reject((_,file) => file["Settlement"]!["Review"]!["Decision"] = (int)HeritageDecision.Protected);
            Reject((node,_) => node["Venues"]!.AsArray().Single(v =>
                v!["Name"]!.GetValue<string>() == GroundTransfer.Wharf.Name)!["Name"] = "Pretend");
            Reject((node,_) => node["Transactions"]!.AsArray().Single(t =>
                t!["Category"]!.GetValue<string>() == GroundTransfer.Transfer)!["Amount"] = 1);
            Reject((node,_) => node["History"]!.AsArray().Single(h =>
                h!["Type"]!.GetValue<string>() == "MuseumExhibitionOpened")!["RelatedEntityIds"]![0] = Guid.Empty);
        });
    }
}
