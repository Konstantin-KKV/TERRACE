using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class GuestShowTests
{
    private static readonly DesignElement Stripe = new(DesignElementKind.Cards, 0, 0, 2, 5, DesignColour.Red, DesignMaterial.Card)
        { LayerId = Guid.Parse("93010000-0000-0000-0000-000000000229"), LayerName = "Порт", SecondaryColour = DesignColour.White };

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: alter == null);
            if (alter != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                alter(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    // Same real crossing and seven-day wait as PrintResidencyTests.Cross.
    private static WorldState Cross(bool travel = true, CoastStart contact = CoastStart.Partnership)
    {
        var world = CivicPilot.Create(15, coast: contact);
        var host = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var visit = sim.ArrangeInternationalProgram(host, InternationalProgramKind.VisitAbroad);
        if (travel) sim.ConfirmMatchdayPlan(host, visit.FixtureId, MatchdayPlanCatalog.InternationalRail);
        sim.AdvanceTo(world.Fixtures.Single(f => f.Id == visit.FixtureId).Date.AddDays(7));
        return Reload(world);
    }

    private static (WorldState World, CampaignSimulator Sim, OrganizationId Host, StandDesign Design) Studio()
    {
        var world = Cross();
        var sim = CampaignSimulator.ForLivePilot(world);
        var host = world.SelectedOrganizationId!.Value;
        var original = sim.SaveStandDesign(host, null, "Harbour", StandSurface.LowerId, [Stripe], world.Organizations[host].LeaderId);
        Assert.Empty(sim.GuestPrintOffers(host));
        sim.HostPrintGuest(sim.PrintStayOffer(host)!);
        return (world, sim, host, original);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_paid_evening_only_credits_the_approved_edition_when_the_visiting_artist_actually_helps(bool attends)
    {
        var (world, sim, host, design) = Studio();
        var stay = world.PrintStay!;
        var original = design.Latest;
        var night = sim.NextSharedEvening(host)!;
        var offer = Assert.Single(sim.GuestPrintOffers(host));
        Assert.Equal((design.Id, design.DesignerId!.Value, original.HistoryId, stay.Opening),
            (offer.Design, offer.Designer, offer.Edition, offer.Opening));
        Assert.Equal((host, world.CurrentDate, night.Date, 35m), (offer.Host, offer.BookedOn, offer.Date, offer.Cost));
        var cash = world.Organizations[host].Cash;
        var count = world.Transactions.Count;
        var booked = sim.BookGuestPrint(offer, true);
        Assert.Null(booked.Outcome);
        Assert.Empty(sim.GuestPrintOffers(host));
        Assert.Throws<InvalidOperationException>(() => sim.BookGuestPrint(offer, true));
        Assert.Equal(count + 1, world.Transactions.Count);
        Assert.Equal(cash - 35m, world.Organizations[host].Cash);
        var session = Assert.Single(world.CommunityEvents.Where(e => e.Id == booked.Session));
        Assert.Equal((host, CommunityEventKind.Culture, CommunityEventScale.Local, offer.Date, offer.Cost),
            (session.OrganizationId, session.Kind, session.Scale, session.EventDate, session.Cost));
        Assert.Equal(session.TransactionId, world.Transactions[^1].Id);
        var permit = world.History.Single(e => e.Id == booked.Permission);
        Assert.Equal("NorthportGuestPrintPermit", permit.Type);
        Assert.Equal(host, Assert.Single(permit.RestrictedTo!));
        Guid[] origin = [host.Value, design.Id.Value, original.HistoryId.Value, offer.Designer.Value,
            PrintResidency.Guest.Value, stay.Opening.Value, stay.Crossing.Value, stay.Accord.Value, session.Id.Value];
        Assert.Equal(origin.Concat([session.SchedulingHistoryId.Value, session.TransactionId, offer.Seal]), permit.RelatedEntityIds);

        sim.SaveStandDesign(host, design.Id, design.Name, original.SectorId, [Stripe with { Colour = DesignColour.Blue }]);
        if (!attends)
        {
            // A real booking at the guest's own club takes precedence. The host can still hold its evening.
            world.SelectOrganization(PrintResidency.Assembly);
            sim.ScheduleCommunityEvent(PrintResidency.Assembly, CommunityEventKind.Culture, CommunityEventScale.Local, offer.Date, null);
            world.SelectOrganization(host);
        }
        world = Reload(world, j => Assert.Equal(176, j["FormatVersion"]!.GetValue<int>()));
        Assert.Equal(booked, Assert.Single(world.GuestShows));
        sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(offer.Date);
        var final = Reload(world);
        var resolved = Assert.Single(final.GuestShows);
        Assert.Equal(offer, resolved.Offer);
        Assert.Equal(attends, resolved.Outcome!.Shown);
        var held = final.CommunityEvents.Single(e => e.Id == session.Id).Outcome!;
        Assert.Equal(CommunityEventResult.Completed, held.Result);
        Assert.Equal(attends, held.Participants.Contains(PrintResidency.Guest));
        Assert.Equal(attends ? 1 : 0, stay.Work(final).Length);
        var receipt = final.History.Single(e => e.Id == resolved.Outcome.Record);
        Assert.Equal(attends ? "NorthportGuestPrintShown" : "NorthportGuestPrintMissed", receipt.Type);
        Assert.Equal(offer.Date, receipt.Date);
        if (attends) Assert.Null(receipt.RestrictedTo);
        else Assert.Equal(host, Assert.Single(receipt.RestrictedTo!));
        var refs = origin.Append(held.HistoryId.Value);
        if (attends) refs = refs.Append(held.CollectibleId!.Value.Value);
        Assert.Equal(refs, receipt.RelatedEntityIds);
        var art = final.StandDesigns.Single(d => d.Id == design.Id);
        Assert.Equal(2, art.Latest.Number);
        Assert.Equal(Stripe, Assert.Single(art.Revisions[0].Layers));
        Assert.DoesNotContain(art.Latest.HistoryId.Value, receipt.RelatedEntityIds);
        Assert.Empty(CampaignSimulator.ForLivePilot(final).GuestPrintOffers(host));
        Assert.Single(final.Transactions.Where(t => t.Id == session.TransactionId && t.Amount == -35m));
        Assert.Single(final.Transactions.Where(t => t.Category == PrintResidency.Account));
        Assert.DoesNotContain(final.Choreographies, c => c.Design?.DesignId == design.Id);
    }

    [Fact]
    public void No_visit_or_right_of_residence_means_no_joint_print()
    {
        foreach (var world in new[] { Cross(false), Cross(true, CoastStart.Application) })
        {
            var sim = CampaignSimulator.ForLivePilot(world);
            var host = world.SelectedOrganizationId!.Value;
            sim.SaveStandDesign(host, null, "Harbour", StandSurface.LowerId, [Stripe], world.Organizations[host].LeaderId);
            Assert.Null(sim.PrintStayOffer(host));
            Assert.Empty(sim.GuestPrintOffers(host));
            Assert.Empty(Reload(world).GuestShows);
        }
    }

    [Fact]
    public void Filing_an_original_copying_it_or_changing_permission_cannot_authorize_another_work()
    {
        var (world, sim, host, design) = Studio();
        var offer = Assert.Single(sim.GuestPrintOffers(host));
        sim.CopyDrawing(host, "Copy", design.Id, 1);
        sim.SaveStandDesign(host, null, "Unsigned", StandSurface.LowerId, [Stripe]);
        Assert.Equal(offer, Assert.Single(sim.GuestPrintOffers(host)));
        var before = (world.IdentifierSequence, world.History.Count, world.Transactions.Count, world.Organizations[host].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.BookGuestPrint(offer, false));
        foreach (var fake in new[] { offer with { Host = PrintResidency.Assembly }, offer with { Cost = 1 },
            offer with { Designer = PrintResidency.Guest }, offer with { Date = offer.Date.AddDays(1) },
            offer with { Edition = default }, offer with { Opening = default }, offer with { Seal = Guid.Empty } })
            Assert.Throws<InvalidOperationException>(() => sim.BookGuestPrint(fake, true));
        Assert.Equal(before, (world.IdentifierSequence, world.History.Count, world.Transactions.Count, world.Organizations[host].Cash));
        sim.FileProject(host, design.Id.Value, design.Latest.HistoryId, true);
        Assert.Empty(sim.GuestPrintOffers(host));
        Assert.Throws<InvalidOperationException>(() => sim.BookGuestPrint(offer, true));
        Assert.Empty(Reload(world).GuestShows);
    }

    [Fact]
    public void A_shared_story_evening_without_permission_keeps_the_older_save_and_no_exhibition_credit()
    {
        var (world, sim, host, _) = Studio();
        var night = sim.NextSharedEvening(host)!;
        sim.ScheduleCommunityEvent(host, CommunityEventKind.Culture, CommunityEventScale.Local, night.Date, null);
        sim.AdvanceTo(night.Date);
        var loaded = Reload(world, j =>
        {
            Assert.True(j["FormatVersion"]!.GetValue<int>() < 176);
            Assert.False(j.ContainsKey("GuestShows"));
        });
        Assert.Single(loaded.PrintStay!.Work(loaded));
        Assert.Empty(loaded.GuestShows);
        Assert.DoesNotContain(loaded.History, h => h.Type.StartsWith("NorthportGuestPrint", StringComparison.Ordinal));
    }

    [Fact]
    public void A_saved_permission_cannot_be_substituted_stripped_or_backdated_after_the_show()
    {
        var (world, sim, host, design) = Studio();
        var job = sim.BookGuestPrint(Assert.Single(sim.GuestPrintOffers(host)), true);
        sim.SaveStandDesign(host, design.Id, design.Name, design.Latest.SectorId, [Stripe with { Colour = DesignColour.Blue }]);
        sim.AdvanceTo(job.Offer.Date);
        var loaded = Reload(world);
        var next = loaded.StandDesigns.Single(d => d.Id == design.Id).Latest;
        static JsonNode Show(JsonObject j) => j["GuestShows"]![0]!;
        void Fail(Action<JsonObject> change) => Assert.Throws<InvalidDataException>(() => Reload(loaded, change));
        Fail(j => j["FormatVersion"] = 175);
        Fail(j => j.Remove("GuestShows"));
        Fail(j => Show(j)["Offer"]!["Edition"]!["Value"] = next.HistoryId.Value);
        Fail(j => Show(j)["Offer"]!["Opening"]!["Value"] = loaded.PrintStay!.Crossing.Value);
        Fail(j => Show(j)["Offer"]!["BookedOn"] = job.Offer.BookedOn.AddDays(-1).ToString("yyyy-MM-dd"));
        Fail(j => Show(j)["Offer"]!["Seal"] = Guid.NewGuid());
        Fail(j => Show(j)["Session"]!["Value"] = Guid.NewGuid());
        Fail(j => Show(j)["Outcome"]!["Shown"] = false);
        Fail(j => Show(j)["Outcome"]!["Record"] = Show(j)["Permission"]!.DeepClone());
        Fail(j => Show(j)["Outcome"] = null);
    }
}
