using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Overlap84_issued_shirt_ground_lettering_and_bilateral_terms_survive_the_same_farewell()
    {
        var world = CivicPilot.Create(99,coast:CoastStart.Application);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var first = sim.UpcomingMatchdays(owner).First();
        var layer = new DesignElement(DesignElementKind.Text,1,1,1,5,DesignColour.Red,DesignMaterial.Cloth)
            { Text = "СЕВЕР", LayerId = Guid.NewGuid(), Typeface = StandTypeface.PTSerif };
        var design = sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[layer]);
        sim.ConfirmChoreography(owner,first.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Nikita);
        sim.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(new DateOnly(2026,7,15));
        var ticket = Assert.Single(sim.PersonalTickets()).Stub;
        var unauthorised = sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!;
        Assert.Equal(EndBlock.NoMandate,unauthorised.Block);
        Assert.Throws<InvalidOperationException>(() => sim.FileEnd(unauthorised));
        sim.SetPersonalMode(false);
        var petition = sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        sim.SetPersonalMode(true);
        var claim = ShirtClaim.PlayerIssued;
        var purchase = sim.ConfirmShirt(sim.InspectShirt(ticket.Id,claim),ShirtAction.Purchase);
        sim.ConfirmShirt(sim.InspectShirt(ticket.Id,claim),ShirtAction.Trace);
        var store = new JsonCampaignStore();
        WithSave(path =>
        {
            store.Save(world,path);
            var prior = File.ReadAllText(path);
            Assert.Equal(83,JsonNode.Parse(prior)!["FormatVersion"]!.GetValue<int>());
            Assert.DoesNotContain("ShirtTransfers",prior);
            var resumed = store.Load(path);
            var active = CampaignSimulator.ForLivePilot(resumed);
            active.AdvanceTo(new DateOnly(2026,7,18));
            var sale = active.SellShirt(active.ShirtOffer(ticket.Id,claim)!);
            Assert.Equal(purchase.Record,sale.Purchase);
            active.SetPersonalMode(false);
            active.ConfirmMatchdayPlan(owner,petition.Farewell,MatchdayPlanCatalog.HomeBanner);
            active.SetPersonalMode(true);
            store.Save(resumed,path);
            var tree = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(84,tree["FormatVersion"]!.GetValue<int>());
            foreach (var key in new[] {"FormatVersion","CoastAgreements","CivicLife","OldEnd","ShirtTransfers"})
            {
                var broken = tree.DeepClone();
                if (key == "FormatVersion") broken[key] = 83;
                else if (key == "ShirtTransfers") broken["PersonalCareer"]![key] = null;
                else broken[key] = null;
                File.WriteAllText(path,broken.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            store.Save(resumed,path,compress:true);
            var after = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(after);
            active.AdvanceTo(petition.ClosedOn());
            run.AdvanceTo(petition.ClosedOn());
            Assert.Equal(HeritageDecision.Acquired,after.OldEnd!.Settlement!.Review.Decision);
            Assert.Equal(resumed.OldEnd!.Settlement!.Review.Decision,after.OldEnd.Settlement.Review.Decision);
            Assert.Equal(resumed.Organizations[owner].Cash,after.Organizations[owner].Cash);
            Assert.Equal(resumed.PersonalBalance(Nikita),after.PersonalBalance(Nikita));
            Assert.Equal(resumed.CoastAgreements,after.CoastAgreements);
            Assert.Equal(VisitorRule.Permit,after.CoastOn(after.CurrentDate)!.Entry);
            Assert.Equal(GroundTransfer.Bank,after.GroundIdOf(first));
            Assert.Equal(sale,Assert.Single(after.Career!.ShirtTransfers!));
            Assert.Equal(ResaleBlock.Sold,run.ShirtOffer(ticket.Id,claim)!.Reason);
            store.Save(after,path);
            var final = store.Load(path);
            Assert.Equal(layer,Assert.Single(Assert.Single(final.StandDesigns).Latest.Layers));
            Assert.Equal(after.OldEnd.Settlement,final.OldEnd!.Settlement);
            Assert.Equal(after.Transactions,final.Transactions);
        });
    }

    [Fact]
    public void Overlap84_inactive_features_are_absent_in_the_classic_pilot()
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var world = CampaignFactory.CreateNewCampaign(99);
            store.Save(world,path);
            var json = File.ReadAllText(path);
            foreach (var key in new[] {"StandBreaks","StandDebates","Pantry","PrintLessons","PrintStay","TwinEditions","CoastAgreements","OldEnd","CivicLife","Typeface","ShirtTransfers"})
                Assert.DoesNotContain(key,json);
            Assert.True(JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>() < 80);
            Assert.Null(store.Load(path).OldEnd);
        });
    }
}
