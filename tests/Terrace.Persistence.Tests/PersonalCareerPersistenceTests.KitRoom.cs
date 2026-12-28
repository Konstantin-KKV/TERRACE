using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, TicketStub Ticket) KitTicket(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.BookPersonalTrip(sim.UpcomingPersonalFixtures().First().Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(new DateOnly(2026,7,15));
        return (world, sim, sim.PersonalTickets().Single().Stub);
    }

    [Fact]
    public void Kit_return_requires_the_issued_serial_and_never_grants_ownership()
    {
        var seen = new HashSet<KitDisposition>();
        foreach (var claim in new[] { ShirtClaim.PlayerIssued, ShirtClaim.MatchWorn })
        for (int seed = 1; seed <= 160; seed++)
        {
            var (world,sim,ticket) = KitTicket(seed);
            ShirtInspection Open() => sim.InspectShirt(ticket.Id,claim);
            var first = Open();
            Assert.Throws<InvalidOperationException>(() => sim.CheckKitRoom(first));
            var slip = sim.ConfirmShirt(first,ShirtAction.Trace);
            var enquiry = Open();
            if (slip.Document!.Source != ShirtSource.EquipmentIssue)
            {
                Assert.False(enquiry.CanCheckKit);
                Assert.Throws<InvalidOperationException>(() => sim.CheckKitRoom(enquiry));
                continue;
            }
            var expected = KitReport.Read(world,ticket,slip,world.CurrentDate)!;
            if (!seen.Add(expected.Status)) continue;
            Assert.True(enquiry.CanCheckKit);
            var game = world.Fixtures.Single(f => f.Id == ticket.Fixture);
            var score = game.Result;
            var charges = world.Transactions.Count;
            SavePriorities(world,"kit-"+expected.Status);
            var report = sim.CheckKitRoom(enquiry);
            Assert.Equal(expected,report with { Record=default });
            Assert.Equal(game.HomeClubId,report.Player.Club);
            Assert.Equal(first.Piece.Number,report.Player.Number);
            Assert.Equal(score,world.Fixtures.Single(f => f.Id==ticket.Fixture).Result);
            Assert.Equal(charges,world.Transactions.Count);
            var current = Open();
            Assert.Equal(enquiry.Hours-1,current.Hours);
            Assert.Equal(enquiry.Balance,current.Balance);
            Assert.Null(current.Owner);
            Assert.Equal(report,current.Kit);
            Assert.DoesNotContain(sim.PersonalHistory(Mikhail), h => h.Id == report.Record);
            Assert.Single(sim.PersonalHistory(Nikita).Where(h => h.Id == report.Record));
            Assert.Throws<InvalidOperationException>(() => sim.CheckKitRoom(current));
            Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(enquiry,ShirtAction.Purchase));
            Console.WriteLine($"KIT {report.Status} seed={seed} no={report.Player.Number} played={report.Played} guide={current.Guide}");
            if (report.Status == KitDisposition.Spare)
            {
                Assert.Equal(ShirtFinding.Contradicted,current.Finding);
                Assert.Equal(ShirtBlock.Withdrawn,current.Block(ShirtAction.Purchase));
                Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(current,ShirtAction.Purchase));
                var (prior,owner,stub) = KitTicket(seed);
                owner.ConfirmShirt(owner.InspectShirt(stub.Id,claim),ShirtAction.Purchase);
                owner.ConfirmShirt(owner.InspectShirt(stub.Id,claim),ShirtAction.Trace);
                owner.CheckKitRoom(owner.InspectShirt(stub.Id,claim));
                Assert.Equal(Nikita,owner.InspectShirt(stub.Id,claim).Owner);
                Assert.Equal(ResaleBlock.Contradicted,owner.ShirtOffer(stub.Id,claim)!.Reason);
                WithSave(path =>
                {
                    var store = new JsonCampaignStore();
                    store.Save(prior,path);
                    Assert.Equal(Nikita,CampaignSimulator.ForLivePilot(store.Load(path)).InspectShirt(stub.Id,claim).Owner);
                });
            }
            else
            {
                Assert.Equal(report.Status == KitDisposition.Unconfirmed ? ShirtFinding.Inconclusive : ShirtFinding.Supported,current.Finding);
                if (report.Status == KitDisposition.Used)
                {
                    Assert.True(report.Played);
                    Assert.True(current.Guide.Low > enquiry.Guide.Low);
                }
                sim.ConfirmShirt(current,ShirtAction.Purchase);
                Assert.Equal(Nikita,Open().Owner);
                sim.AdvanceTo(new DateOnly(2026,7,18));
                var quoted = sim.ShirtOffer(ticket.Id,claim)!;
                Assert.Null(quoted.Reason);
                var sale = sim.SellShirt(quoted);
                Assert.Equal(quoted.Price,sale.Paid);
                Assert.Null(Open().Owner);
                Assert.Equal(report,Open().Kit);
            }
            WithSave(path =>
            {
                var store = new JsonCampaignStore();
                store.Save(world,path);
                string text = File.ReadAllText(path);
                Assert.Equal(Open(),CampaignSimulator.ForLivePilot(store.Load(path)).InspectShirt(ticket.Id,claim));
                void Reject(Action<JsonNode,JsonNode> change)
                {
                    var root = JsonNode.Parse(text)!;
                    Assert.Equal(257,root["FormatVersion"]!.GetValue<int>());
                    change(root,root["PersonalCareer"]!["KitReports"]![0]!);
                    File.WriteAllText(path,root.ToJsonString());
                    Assert.Throws<InvalidDataException>(() => store.Load(path));
                }
                Reject((r,_) => r["FormatVersion"] = 256);
                Reject((r,_) => r["PersonalCareer"]!["KitReports"] = null);
                Reject((_,s) => s["Serial"] = Guid.Empty);
                Reject((_,s) => s["Player"]!["Number"] = 40);
                Reject((_,s) => s["Played"] = !report.Played);
                Reject((_,s) => s["Status"] = 100);
                Reject((_,s) => s["Trace"]!["Value"] = Guid.Empty);
            });
            if (claim == ShirtClaim.PlayerIssued || seen.Count == 4) break;
        }
        Assert.Equal(4,seen.Count);
    }
}
