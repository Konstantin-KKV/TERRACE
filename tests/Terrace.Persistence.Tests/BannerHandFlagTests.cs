using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class BannerHandFlagTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, BannerArtifact Cloth,
        Fixture Home, Fixture Away) Start(BannerMaterial material = BannerMaterial.PaintedCloth, int width = 2, int height = 1)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world);
        var home = sim.UpcomingMatchdays(owner).First();
        var away = sim.UpcomingMatchdays(owner).Skip(1).First();
        sim.ConfirmMatchdayPlan(owner, home.Id, MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmMatchdayPlan(owner, away.Id, MatchdayPlanCatalog.AwayRail);
        var cloth = sim.CreateBanner(owner, new("Turnstile", "EAST", material, DesignColour.Red,
            DesignColour.White, width, height, world.Organizations[owner].Members.Keys.First()));
        return (world, sim, owner, cloth, home, away);
    }

    private static WorldState Reload(WorldState world, Action<JsonNode>? edit = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            new JsonCampaignStore().Save(world, path, compress: edit == null);
            if (edit != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!;
                edit(json["Banners"]![0]!);
                File.WriteAllText(path, json.ToJsonString());
            }
            return new JsonCampaignStore().Load(path);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void One_paid_print_travels_twice_and_each_date_keeps_its_own_mounting(bool first, bool second)
    {
        var (world, sim, owner, cloth, home, away) = Start();
        var before = world.Organizations[owner].Cash;
        sim.BookBanner(owner, cloth.Id, home.Id, handFlag: first);
        Assert.Contains(sim.GroupCollection(owner), e => e.Kind == CollectionType.Flag && e.Serial == cloth.Id.Value);
        var sequence = world.IdentifierSequence;
        Assert.NotNull(sim.BannerBookingUnavailableReason(owner, cloth.Id, home.Id, handFlag: !first));
        Assert.Throws<InvalidOperationException>(() => sim.BookBanner(owner, cloth.Id, home.Id, handFlag: !first));
        Assert.Equal(sequence, world.IdentifierSequence);
        sim.BookBanner(owner, cloth.Id, away.Id, handFlag: second);
        Assert.Equal(before, world.Organizations[owner].Cash);
        var pending = Reload(world);
        var orders = Assert.Single(pending.Banners).Bookings;
        Assert.Equal(first, Assert.Single(orders, b => b.FixtureId == home.Id).HandFlag);
        Assert.Equal(second, Assert.Single(orders, b => b.FixtureId == away.Id).HandFlag);
        new CampaignSimulator(pending).AdvanceTo(home.Date);
        var midway = Reload(pending);
        var live = Assert.Single(midway.Banners);
        Assert.Equal(92, live.Condition);
        Assert.Equal(first, Assert.Single(live.Appearances).HandFlag);
        Assert.Equal(second, Assert.Single(live.Bookings).HandFlag);
        new CampaignSimulator(midway).AdvanceTo(away.Date);
        var saved = Reload(midway);
        var returned = Assert.Single(saved.Banners);
        Assert.Equal(cloth.Id, returned.Id);
        Assert.Equal(cloth.CreationHistoryId, returned.CreationHistoryId);
        Assert.Equal(cloth.TransactionId, returned.TransactionId);
        Assert.Equal(-12m, Assert.Single(saved.Transactions, t => t.Category == BannerCatalog.LedgerCategory).Amount);
        Assert.Empty(returned.Bookings);
        Assert.Equal(78, returned.Condition);
        Assert.Equal(2, returned.Appearances.Count);
        var one = Assert.Single(returned.Appearances, a => a.FixtureId == home.Id);
        var two = Assert.Single(returned.Appearances, a => a.FixtureId == away.Id);
        Assert.Equal((first, 8, 92), (one.HandFlag, one.Wear, one.ConditionAfter));
        Assert.Equal((second, 14, 78), (two.HandFlag, two.Wear, two.ConditionAfter));
        Assert.Equal(live.Appearances[0].HistoryId, one.HistoryId);
        Assert.NotEqual(one.HistoryId, two.HistoryId);
        foreach (var lift in returned.Appearances)
        {
            var bearer = Assert.Single(lift.Assigned!);
            var gate = saved.MatchdayPlans.Single(p => p.OrganizationId == owner && p.FixtureId == lift.FixtureId);
            Assert.Equal(1, lift.Carriers);
            Assert.Equal(gate.Outcome!.Attendees[0], bearer);
            Assert.Equal(bearer, Assert.Single(saved.Memories, m => m.HistoricalEventId == lift.HistoryId).CharacterId);
        }
    }

    [Theory]
    [InlineData(BannerMaterial.PaintedCloth, 2, 1, 40, true)]
    [InlineData(BannerMaterial.SewnFabric, 2, 1, 100, true)]
    [InlineData(BannerMaterial.PaintedCloth, 2, 1, 39, false)]
    [InlineData(BannerMaterial.Vinyl, 2, 1, 100, false)]
    [InlineData(BannerMaterial.PaintedCloth, 3, 1, 100, false)]
    [InlineData(BannerMaterial.PaintedCloth, 2, 2, 100, false)]
    public void Only_a_sound_small_flexible_piece_can_be_hand_carried(BannerMaterial material, int width,
        int height, int condition, bool permitted)
    {
        var (world, sim, owner, cloth, home, _) = Start(material, width, height);
        // Isolated boundary probe. The physical wear and load path are covered above.
        world.Banners[0] = cloth with { Condition = condition };
        Assert.Null(sim.BannerBookingUnavailableReason(owner, cloth.Id, home.Id));
        var sequence = world.IdentifierSequence;
        Assert.Equal(permitted, sim.BannerBookingUnavailableReason(owner, cloth.Id, home.Id, handFlag: true) == null);
        if (!permitted)
            Assert.Throws<InvalidOperationException>(() => sim.BookBanner(owner, cloth.Id, home.Id, handFlag: true));
        Assert.Equal(sequence, world.IdentifierSequence);
        sim.RetireBanner(owner, cloth.Id);
        Assert.NotNull(sim.BannerBookingUnavailableReason(owner, cloth.Id, home.Id, handFlag: true));
    }

    [Fact]
    public void An_earlier_rail_order_can_take_both_hands_leaving_the_flag_clean_for_the_trip()
    {
        var (world, sim, owner, cloth, home, away) = Start();
        var wide = sim.CreateBanner(owner, new("Long rail", "NORTH", BannerMaterial.PaintedCloth,
            DesignColour.Red, DesignColour.White, 6, 1, cloth.CreatorId));
        sim.BookBanner(owner, wide.Id, home.Id);
        sim.BookBanner(owner, cloth.Id, home.Id, handFlag: true);
        sim.AdvanceTo(home.Date);
        var loaded = Reload(world);
        var play = new CampaignSimulator(loaded);
        var rolled = play.GetBanner(cloth.Id);
        Assert.Empty(rolled.Appearances);
        Assert.Equal(100, rolled.Condition);
        Assert.Single(rolled.Trail, e => e.Kind == BannerProvenanceKind.NotDisplayed);
        Assert.Equal(2, Assert.Single(play.GetBanner(wide.Id).Appearances).Carriers);
        play.BookBanner(owner, cloth.Id, away.Id, handFlag: true);
        play.AdvanceTo(away.Date);
        var used = Reload(loaded).Banners.Single(b => b.Id == cloth.Id);
        Assert.Equal(86, used.Condition);
        Assert.True(Assert.Single(used.Appearances).HandFlag);
    }

    [Theory]
    [InlineData(ChoreographyCatalog.CardStripes,ChoreographyResult.Partial)]
    [InlineData(ChoreographyCatalog.CoordinatedFlags,ChoreographyResult.Complete)]
    public void The_same_paid_bearer_keeps_their_place_and_lowers_the_pole_for_the_display(
        string layout, ChoreographyResult expected)
    {
        var (world, sim, owner, cloth, home, _) = Start();
        sim.BookBanner(owner,cloth.Id,home.Id,handFlag:true);
        sim.ConfirmChoreography(owner,home.Id,layout);
        var pending = Reload(world);
        var play = new CampaignSimulator(pending);
        var bearer = Assert.Single(Assert.Single(play.BannerAssignments(home.Id)).Assigned);
        var forecast = new FlagRotation(Assert.Single(pending.Choreographies),2,[bearer]);
        Assert.Equal(1,forecast.Shared);
        Assert.Equal(-1,forecast.FlagAt(0,true));
        var fees = pending.Transactions.Where(t=>t.Category==BannerCatalog.LedgerCategory).ToArray();
        play.AdvanceTo(home.Date);
        var settled = Reload(pending);
        var display = Assert.Single(settled.Choreographies);
        Assert.Equal(expected,display.Outcome!.Result);
        Assert.Equal(2,display.Outcome.Participants);
        Assert.Equal(bearer,display.Outcome.OrganizerParticipants[0]);
        var raised = Assert.Single(Assert.Single(settled.Banners).Appearances);
        Assert.True(raised.HandFlag);
        Assert.Equal(92,raised.ConditionAfter);
        Assert.Equal(bearer,Assert.Single(raised.Assigned!));
        Assert.Equal(fees,settled.Transactions.Where(t=>t.Category==BannerCatalog.LedgerCategory).ToArray());
        var rotation = new FlagRotation(display,0,raised.Assigned!);
        Assert.Equal(1,rotation.Shared);
        Assert.Equal(0,rotation.FlagAt(0,false));
        Assert.Equal(-1,rotation.FlagAt(0,true));
        Assert.Equal(-1,rotation.FlagAt(1,false));
        Assert.Equal(0,rotation.FlagAt(0,false));
    }

    [Fact]
    public void A_separate_bearer_keeps_their_flag_while_the_named_holder_works()
    {
        var (world, sim, owner, _, home, _) = Start();
        sim.ConfirmChoreography(owner,home.Id,ChoreographyCatalog.CoordinatedFlags);
        sim.AdvanceTo(home.Date);
        var display = Assert.Single(world.Choreographies);
        var holders = display.Outcome!.OrganizerParticipants;
        var spare = world.Characters.Keys.First(id=>!holders.Contains(id));
        var rotation = new FlagRotation(display,0,[spare,holders[1]]);
        Assert.Equal(1,rotation.Shared);
        Assert.Equal(-1,rotation.FlagAt(0,false));
        Assert.Equal(1,rotation.FlagAt(1,false));
        Assert.Equal(-1,rotation.FlagAt(1,true));
        Assert.Equal(0,rotation.FlagAt(2,true));
        Assert.Equal(0,rotation.FlagAt(2,false));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void A_saved_reservation_or_actual_appearance_cannot_be_remounted(bool hand, bool played)
    {
        var (world, sim, owner, cloth, home, away) = Start();
        sim.BookBanner(owner, cloth.Id, home.Id, handFlag: hand);
        sim.BookBanner(owner, cloth.Id, away.Id, handFlag: !hand);
        if (played) sim.AdvanceTo(home.Date);
        Assert.Throws<InvalidDataException>(() => Reload(world, banner =>
        {
            var line = banner[played ? "Appearances" : "Bookings"]![0]!;
            Assert.Equal(hand, line["HandFlag"]?.GetValue<bool>() ?? false);
            line["HandFlag"] = !hand;
        }));
    }
}
