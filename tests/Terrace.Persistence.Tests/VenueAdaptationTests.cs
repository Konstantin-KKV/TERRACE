using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class VenueAdaptationTests
{
    private static readonly DesignElement Bank = new(DesignElementKind.Cards, 0, 0, 1, 4, DesignColour.Red, DesignMaterial.Card)
        { LayerId = Guid.Parse("93010000-0000-0000-0000-000000000231"), LayerName = "Берег", SecondaryColour = DesignColour.White };
    private static readonly DesignElement Edge = Bank with
        { LayerId = Guid.Parse("93010000-0000-0000-0000-000000000232"), LayerName = "Edge", Row = 1 };

    private sealed class Desk
    {
        public readonly WorldState World = CampaignFactory.CreateNewCampaign(99);
        public readonly CampaignSimulator Sim;
        public readonly OrganizationId Owner;
        public readonly Fixture Home, Away;
        public readonly StandDesign Parent;
        public VenueId Ground => World.GroundIdOf(Away)!.Value;

        public Desk()
        {
            Sim = CampaignSimulator.ForLivePilot(World);
            Owner = World.SelectedOrganizationId!.Value;
            var club = World.Organizations[Owner].ClubId;
            var games = Sim.UpcomingMatchdays(Owner).Where(f => f.Kind == FootballFixtureKind.Club).ToArray();
            Home = games.First(f => f.HomeClubId == club);
            Away = games.First(f => f.AwayClubId == club);
            Parent = Sim.SaveStandDesign(Owner, null, "North bank", StandSurface.LowerId, [Bank, Edge]);
        }

        public StandDesign Adapt(IReadOnlyList<DesignElement> layers) =>
            Sim.AdaptDrawing(Owner, "Гостевой сектор", Parent.Id, 1, Away.Id, Ground, World.CurrentDate, layers);
    }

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

    [Fact]
    public void Away_edition_retains_physical_scale_and_does_not_reorder_or_rewrite_the_paid_home_display()
    {
        var d = new Desk();
        var paid = d.Sim.ConfirmChoreography(d.Owner, d.Home.Id, StandDesignCatalog.LayoutIdFor(d.Parent.Id, 1));
        var cash = d.World.Organizations[d.Owner].Cash;
        var ledger = d.World.Transactions.ToArray();
        DesignElement[] moved = [Bank with { Column = 2, Material = DesignMaterial.Paper }, Edge with { Column = 2 }];
        var child = d.Adapt(moved);
        Assert.NotEqual(d.Parent.Id, child.Id);
        Assert.Equal(1, child.Latest.Number);
        Assert.Equal(moved, child.Latest.Layers);
        var original = d.Parent.Latest;
        Assert.Equal(original.SectorId, child.Latest.SectorId);
        for (int i = 0; i < moved.Length; ++i)
            Assert.Equal(original.PrintFormat!.SizeOf(original.Layers[i], original.Columns, original.Rows),
                child.Latest.PrintFormat!.SizeOf(moved[i], child.Latest.Columns, child.Latest.Rows));
        Assert.Equal(cash, d.World.Organizations[d.Owner].Cash);
        Assert.Equal(ledger, d.World.Transactions);
        Assert.Equal(paid.Id, Assert.Single(d.World.Choreographies).Id);
        Assert.Empty(d.World.GoodsRuns);
        var entry = Assert.Single(d.World.WorkshopProjects);
        Assert.Equal((child.Id.Value, ProjectAction.SaveAs, original.HistoryId), (entry.Project, entry.Action, entry.Source!.Value));
        var target = Assert.IsType<VenueAdaptation>(entry.Adaptation);
        Assert.Equal((d.Away.Id, d.Ground, child.Latest.HistoryId), (target.Fixture, target.Venue, target.Edition));
        Assert.NotEqual(Guid.Empty, target.Seal);
        var record = Assert.Single(d.World.History.Where(h => h.Id == entry.Ticket));
        Assert.Equal(d.Owner, Assert.Single(record.RestrictedTo!));
        Assert.Equal(entry.Links(), record.RelatedEntityIds);

        // Later edits may change either board. The receipt always identifies the two original editions.
        d.Sim.SaveStandDesign(d.Owner, child.Id, child.Name, child.Latest.SectorId, [moved[0] with { Colour = DesignColour.Blue }, moved[1]]);
        d.Sim.SaveStandDesign(d.Owner, d.Parent.Id, d.Parent.Name, original.SectorId, [Bank with { Colour = DesignColour.Black }, Edge]);
        var resumed = Reload(d.World);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(d.Away.Date);
        var final = Reload(resumed);
        Assert.Equal(entry, Assert.Single(final.WorkshopProjects));
        Assert.Equal(original.Layers, final.StandDesigns.Single(s => s.Id == d.Parent.Id).Revisions[0].Layers);
        Assert.Equal(moved, final.StandDesigns.Single(s => s.Id == child.Id).Revisions[0].Layers);
        var played = Assert.Single(final.Choreographies.Where(c => c.Id == paid.Id));
        Assert.Equal((paid.TransactionId, paid.Design), (played.TransactionId, played.Design));
        Assert.Equal(paid.Pattern, played.Pattern);
        Assert.NotNull(played.Outcome);
        Assert.DoesNotContain(final.Choreographies, c => c.Design?.DesignId == child.Id);
        Assert.Single(final.Transactions.Where(t => t.Id == paid.TransactionId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unchanged_or_omitted_layers_keep_their_ids_and_do_not_create_a_travel_booking(bool omit)
    {
        var d = new Desk();
        var history = d.World.Transactions.ToArray();
        var child = d.Adapt([Bank, Edge with { Hidden = omit }]);
        var loaded = Reload(d.World);
        var layers = loaded.StandDesigns.Single(s => s.Id == child.Id).Latest.Layers;
        Assert.Equal(Bank, layers[0]);
        Assert.Equal(Edge with { Hidden = omit }, layers[1]);
        Assert.Equal(history, loaded.Transactions);
        Assert.Empty(loaded.Choreographies);
        Assert.Null(CampaignSimulator.ForLivePilot(loaded).MatchdayPlanFor(d.Owner, d.Away.Id));
    }

    [Fact]
    public void Rejected_compositions_and_stale_reviews_consume_no_ids_and_leave_no_receipt()
    {
        var d = new Desk();
        void Reject(Func<StandDesign> action)
        {
            var before = (d.World.IdentifierSequence, d.World.History.Count, d.World.WorkshopProjects.Count, d.World.StandDesigns.Count);
            Assert.Throws<InvalidOperationException>(() => action());
            Assert.Equal(before, (d.World.IdentifierSequence, d.World.History.Count, d.World.WorkshopProjects.Count, d.World.StandDesigns.Count));
        }
        Reject(() => d.Adapt([Bank with { Width = 3 }, Edge]));
        Reject(() => d.Adapt([Bank with { Column = 1 }, Edge]));
        Reject(() => d.Adapt([Bank with { Colour = DesignColour.Blue }, Edge]));
        Reject(() => d.Adapt([Bank with { LayerId = Guid.NewGuid() }, Edge]));
        Reject(() => d.Adapt([Bank]));
        Reject(() => d.Adapt([Bank, Edge with { Hidden = true, Column = 1 }]));
        Reject(() => d.Adapt([Bank with { Hidden = true }, Edge with { Hidden = true }]));
        var today = d.World.CurrentDate;
        var home = d.World.GroundIdOf(d.Home)!.Value;
        var other = d.World.Organizations.Keys.First(id => id != d.Owner);
        Reject(() => d.Sim.AdaptDrawing(d.Owner, "Home", d.Parent.Id, 1, d.Home.Id, home, today, [Bank, Edge]));
        Reject(() => d.Sim.AdaptDrawing(d.Owner, "Wrong", d.Parent.Id, 1, d.Away.Id, home, today, [Bank, Edge]));
        Reject(() => d.Sim.AdaptDrawing(other, "Other", d.Parent.Id, 1, d.Away.Id, d.Ground, today, [Bank, Edge]));
        var legacy = d.Sim.SaveStandDesign(d.Owner, null, "Legacy", StandSurface.LowerId, [Bank with { LayerName = null, LayerId = null }]);
        Reject(() => d.Sim.AdaptDrawing(d.Owner, "Legacy away", legacy.Id, 1, d.Away.Id, d.Ground, today, legacy.Latest.Layers));
        d.Sim.AdvanceTo(today.AddDays(1));
        Reject(() => d.Sim.AdaptDrawing(d.Owner, "Yesterday", d.Parent.Id, 1, d.Away.Id, d.Ground, today, [Bank, Edge]));
        d.Sim.FileProject(d.Owner, d.Parent.Id.Value, d.Parent.Latest.HistoryId, true);
        Reject(() => d.Adapt([Bank, Edge]));
        d.Sim.FileProject(d.Owner, d.Parent.Id.Value, d.Parent.Latest.HistoryId, false);
        var next = d.Sim.SaveStandDesign(d.Owner, d.Parent.Id, d.Parent.Name, StandSurface.LowerId, [Bank with { Colour = DesignColour.Blue }, Edge]);
        Reject(() => d.Adapt([Bank, Edge]));
        d.Sim.AdvanceTo(d.Away.Date);
        Reject(() => d.Sim.AdaptDrawing(d.Owner, "Played", next.Id, 2, d.Away.Id, d.Ground, d.World.CurrentDate, next.Latest.Layers));
    }

    [Theory]
    [InlineData("format")]
    [InlineData("removed")]
    [InlineData("seal")]
    [InlineData("fixture")]
    [InlineData("venue")]
    [InlineData("edition")]
    [InlineData("source")]
    [InlineData("child")]
    [InlineData("parent")]
    public void Loading_rejects_retargeting_or_substituting_a_valid_layer_without_its_edition(string fault)
    {
        var d = new Desk();
        d.Adapt([Bank, Edge]);
        Assert.Throws<InvalidDataException>(() => Reload(d.World, json =>
        {
            Assert.Equal(173, json["FormatVersion"]!.GetValue<int>());
            var entry = json["WorkshopProjects"]![0]!.AsObject();
            var target = entry["Adaptation"]!.AsObject();
            switch (fault)
            {
                case "format": json["FormatVersion"] = 172; break;
                case "removed": entry.Remove("Adaptation"); break;
                case "seal": target["Seal"] = Guid.NewGuid(); break;
                case "fixture": target["Fixture"]!["Value"] = d.Home.Id.Value; break;
                case "venue": target["Venue"]!["Value"] = d.World.GroundIdOf(d.Home)!.Value.Value; break;
                case "edition": target["Edition"] = entry["Source"]!.DeepClone(); break;
                case "source": entry["Source"] = target["Edition"]!.DeepClone(); break;
                default:
                    var layers = json["StandDesigns"]![fault == "parent" ? 0 : 1]!["Revisions"]![0]!["Layers"]!;
                    layers[0]!["Material"] = (int)DesignMaterial.Foil;
                    break;
            }
        }));
    }

    [Fact]
    public void Ordinary_copies_remain_readable_without_a_venue_or_a_format_upgrade()
    {
        var d = new Desk();
        d.Sim.CopyDrawing(d.Owner, "Copy", d.Parent.Id, 1);
        var loaded = Reload(d.World, json =>
        {
            Assert.True(json["FormatVersion"]!.GetValue<int>() < 173);
            Assert.False(json["WorkshopProjects"]![0]!.AsObject().ContainsKey("Adaptation"));
        });
        Assert.Null(Assert.Single(loaded.WorkshopProjects).Adaptation);
    }
}
