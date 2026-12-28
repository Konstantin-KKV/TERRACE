using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState CupRail(bool funded=false)
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var game=CampaignSimulator.ForLivePilot(world);
        if (funded) game.ShareYard(world.SelectedOrganizationId!.Value,world.Interruption!);
        world.SelectOrganization(HarbourLease.Assembly);
        game.AdvanceTo(world.Interruption!.Release());
        var id=InterruptedSeason.Second;
        Assert.Null(game.SaturdayOffer());
        Assert.Null(game.MatchdayPlanUnavailableReason(HarbourLease.Assembly,id,MatchdayPlanCatalog.AwayRail));
        game.ConfirmMatchdayPlan(HarbourLease.Assembly,id,MatchdayPlanCatalog.AwayRail);
        Assert.Null(game.SaturdayOffer());
        game.AdvanceTo(world.Interruption!.Programme()[0].Date);
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void CupRail_moves_only_the_unplayed_leg_and_transfers_the_refund_window(bool move,bool cancel)
    {
        var world=CupRail();
        var game=CampaignSimulator.ForLivePilot(world);
        var owner=HarbourLease.Assembly;
        var id=InterruptedSeason.Second;
        var notice=world.Interruption!;
        var leg=world.Fixtures.Single(f=>f.Id==InterruptedSeason.First);
        var payment=world.MatchdayPlans.Single(p=>p.FixtureId==id);
        var fee=payment.Cost;
        var budget=world.Organizations[owner].Cash;
        var old=world.History.ToArray();
        var proposed=Assert.IsType<CupSlot>(game.SaturdayOffer());
        Assert.Equal(DayOfWeek.Saturday,proposed.To.DayOfWeek);
        Assert.Equal(new DateOnly(2026,9,16),proposed.From);
        Assert.Equal(new DateOnly(2026,9,19),proposed.To);
        if (move)
        {
            if (!cancel) SavePriorities(world,"rail");
            Assert.Throws<InvalidOperationException>(()=>game.TakeSaturday(proposed with { To=proposed.To.AddDays(1) }));
            game.TakeSaturday(proposed);
            Assert.Null(game.SaturdayOffer());
            Assert.Throws<InvalidOperationException>(()=>game.TakeSaturday(proposed));
            Assert.Equal(leg,world.Fixtures.Single(f=>f.Id==leg.Id));
            Assert.True(old.SequenceEqual(world.History.Take(old.Length)));
            Assert.NotNull(game.PublishedNewsItem(owner,proposed.Announcement().Id));
            Assert.Null(game.PublishedNewsItem(owner,proposed.Endorsement().Id));
            Assert.Equal(proposed.From,world.Interruption!.Printed()[1].Date);
            Assert.Equal(proposed.To,world.Interruption.Programme()[1].Date);
            Assert.Equal(budget,world.Organizations[owner].Cash);
            Assert.Equal(payment,world.MatchdayPlans.Single(p=>p.FixtureId==id));
            world=CoastsLoad(world);
            game=CampaignSimulator.ForLivePilot(world);
        }
        game.AdvanceTo(proposed.From.AddDays(-1));
        Assert.Null(game.SaturdayOffer());
        Assert.Equal(move?fee/2:0,game.PreviewAwayTravelCancellation(owner,id).Refund);
        if(cancel)
        {
            var removed=game.CancelAwayTravel(owner,id);
            Assert.Equal(move?fee/2:0,removed.Cancellation!.Refund);
        }
        game.AdvanceTo(proposed.From);
        world=CoastsLoad(world);
        Assert.Equal(!move,world.Seasons.Single(s=>s.Id==InterruptedSeason.Edition).IsComplete);
        Assert.Equal(!move,world.Fixtures.Single(f=>f.Id==id).Result!=null);
        Assert.Equal(move?0:1,world.History.Count(e=>e.Type=="FixtureResult" && e.RelatedEntityIds.Contains(id.Value)));
        game=CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(proposed.To);
        world=CoastsLoad(world);
        var due=move?proposed.To:proposed.From;
        var final=world.Seasons.Single(s=>s.Id==InterruptedSeason.Edition);
        Assert.Equal(due,final.CompletedOn);
        Assert.Equal(leg,world.Fixtures.Single(f=>f.Id==leg.Id));
        Assert.Single(world.History,e=>e.Type=="FixtureResult" && e.Date==due && e.RelatedEntityIds.Contains(id.Value));
        Assert.Single(world.Transactions,t=>t.Id==payment.TransactionId && t.Amount== -fee);
        var trip=world.MatchdayPlans.Single(p=>p.Id==payment.Id);
        Assert.Equal(cancel?null:due,trip.Outcome?.ResolvedOn);
        if (cancel) Assert.DoesNotContain(world.PassportStamps,s=>s.FixtureId==id && s.OrganizationId==owner);
        else Assert.NotEmpty(trip.Outcome!.Attendees);
        Console.WriteLine($"CUP_TRANSFER moved={move} cancelled={cancel} date={due:yyyy-MM-dd} paid={fee} refund={trip.Cancellation?.Refund} attendees={trip.Outcome?.Attendees.Count}");
    }
    [Fact]
    public void CupRail_requires_a_valid_assembly_request_and_a_free_weekend()
    {
        Assert.Null(CampaignSimulator.ForLivePilot(CupRail(true)).SaturdayOffer());
        var world=CupRail();
        var game=CampaignSimulator.ForLivePilot(world);
        var offer=game.SaturdayOffer()!;
        var foreign=world.Organizations.Keys.First(id=>id!=HarbourLease.Assembly);
        world.SelectOrganization(foreign);
        Assert.Null(game.SaturdayOffer());
        world.SelectOrganization(HarbourLease.Assembly);
        var personal=CampaignSimulator.ForLivePilot(CupRail());
        personal.BeginPersonalCareer(PrintResidency.Guest);
        Assert.Null(personal.SaturdayOffer());
        var first=world.Fixtures.Single(f=>f.Id==InterruptedSeason.First);
        var other=first with {Id=new FixtureId(Guid.NewGuid()),Date=offer.To,Result=null};
        world.Fixtures.Add(other);
        Assert.Null(game.SaturdayOffer());
        Assert.Throws<InvalidOperationException>(()=>game.TakeSaturday(offer));
        world.Fixtures.Remove(other);
        Assert.Equal(offer,game.SaturdayOffer());
        game.AdvanceTo(offer.From.AddDays(-5));
        Assert.Throws<InvalidOperationException>(()=>game.TakeSaturday(offer));
        Assert.NotNull(game.SaturdayOffer());
        game.AdvanceTo(offer.From.AddDays(-4));
        Assert.Null(game.SaturdayOffer());
        Assert.Null(world.Interruption!.Saturday);
    }

    [Fact]
    public void CupRail_cannot_be_forged_or_unsealed_and_later_return_uses_its_true_date()
    {
        var world=CupRail();
        var game=CampaignSimulator.ForLivePilot(world);
        var slot=game.SaturdayOffer()!;
        game.TakeSaturday(slot);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(233,(int)json["FormatVersion"]!);
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=232,
                x=>x["Interruption"]!["Saturday"]=null,
                x=>x["Interruption"]!["Saturday"]!["Filed"]="2026-09-01",
                x=>x["Interruption"]!["Saturday"]!["From"]="2026-09-17",
                x=>x["Interruption"]!["Saturday"]!["To"]="2026-09-20",
                x=>x["Interruption"]!["Saturday"]!["Payment"]=Guid.NewGuid(),
                x=>x["Interruption"]!["Saturday"]!["FirstResult"]!["Value"]=slot.Confirmation.Value,
                x=>x["History"]!.AsArray().Single(e=>(string?)e!["Type"]==CupSlot.Ticket)!["RestrictedTo"]=null,
                x=>x["History"]!.AsArray().Single(e=>(string?)e!["Type"]==CupSlot.Switch)!["Description"]="Rewritten",
                x=>x["Fixtures"]!.AsArray().Single(e=>(string?)e!["Id"]==InterruptedSeason.Second.Value.ToString())!["Date"]="2026-09-16"
            })
            {
                var copy=json.DeepClone();
                corrupt(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
        game.AdvanceTo(HarbourReturn.Earliest(world.Interruption!));
        Assert.Equal(slot.To,HarbourReturn.EvidenceOfTurnout(world,world.CurrentDate)!.Outcome!.ResolvedOn);
        if (game.HarbourOffer() is {} returnDate) game.ReopenHarbour(returnDate);
        var restored=CoastsLoad(world);
        Assert.Equal(slot,restored.Interruption!.Saturday);
        Assert.Equal(world.Homecoming,restored.Homecoming);
        Assert.Equal(slot.To,restored.Seasons.Single(s=>s.Id==InterruptedSeason.Edition).CompletedOn);
    }
}
