using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class BannerEditionTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, BannerSpecification Spec) Start()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var maker = world.Organizations[owner].Members.Keys.First();
        return (world, new CampaignSimulator(world), owner, new BannerSpecification("East rail", "NORTH",
            BannerMaterial.PaintedCloth, DesignColour.Red, DesignColour.White, 3, 1, maker));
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
                edit(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return new JsonCampaignStore().Load(path);
        }
        finally { File.Delete(path); }
    }

    private static void CheckPurchase(WorldState world, BannerArtifact banner)
    {
        var payment = Assert.Single(world.Transactions, t => t.Id == banner.TransactionId);
        Assert.Equal(BannerCatalog.LedgerCategory, payment.Category);
        Assert.Equal(-banner.Cost, payment.Amount);
        Assert.Equal(banner.CreatedOn, payment.Date);
        Assert.Equal(banner.OwnerId.Value.ToString(), payment.Source);
        var receipt = Assert.Single(world.History, h => h.Id == banner.CreationHistoryId);
        Assert.Equal("BannerCreated", receipt.Type);
        Assert.Contains(banner.Id.Value, receipt.RelatedEntityIds);
        Assert.Contains(banner.TransactionId, receipt.RelatedEntityIds);
        Assert.Contains(banner.CreatorId.Value, receipt.RelatedEntityIds);
    }

    [Fact]
    public void A_retired_home_banner_can_supply_an_away_reprint_without_transferring_any_wear()
    {
        var (world, sim, owner, spec) = Start();
        var home = sim.UpcomingMatchdays(owner).First();
        var away = sim.UpcomingMatchdays(owner).Skip(1).First();
        sim.ConfirmMatchdayPlan(owner, home.Id, MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmMatchdayPlan(owner, away.Id, MatchdayPlanCatalog.AwayRail);
        var original = sim.CreateBanner(owner, spec);
        var first = original.Cut!;
        Assert.NotEqual(Guid.Empty, first.Design);
        Assert.NotEqual(Guid.Empty, first.Seal);
        Assert.NotEqual(original.Id.Value, first.Design);
        Assert.Equal(1, first.Revision);
        Assert.Null(first.Parent);
        sim.BookBanner(owner, original.Id, home.Id);
        sim.AdvanceTo(home.Date);
        var old = sim.RetireBanner(owner, original.Id);
        Assert.Equal(92, old.Condition);
        var loaded = Reload(world);
        var play = new CampaignSimulator(loaded);
        var cash = loaded.Organizations[owner].Cash;
        var reprint = spec with { Name = "West rail", BasedOn = original.Id };
        var copy = play.CreateBanner(owner, reprint);
        Assert.Equal(first with { Parent = original.Id }, copy.Cut);
        Assert.NotEqual(original.Id, copy.Id);
        Assert.NotEqual(original.TransactionId, copy.TransactionId);
        Assert.NotEqual(original.CreationHistoryId, copy.CreationHistoryId);
        Assert.Equal(cash - 18m, loaded.Organizations[owner].Cash);
        Assert.Equal(100, copy.Condition);
        Assert.Empty(copy.Appearances);
        Assert.Throws<InvalidOperationException>(() => play.CreateBanner(owner, reprint));
        Assert.Throws<InvalidOperationException>(() => play.BookBanner(owner, original.Id, away.Id));
        play.BookBanner(owner, copy.Id, away.Id);
        var next = Reload(loaded);
        new CampaignSimulator(next).AdvanceTo(away.Date);
        var final = Reload(next);
        Assert.Equal(2, final.Banners.Count);
        Assert.All(final.Banners, b => CheckPurchase(final, b));
        Assert.Equal(-36m, final.Transactions.Where(t => t.Category == BannerCatalog.LedgerCategory).Sum(t => t.Amount));
        var archived = final.Banners.Single(b => b.Id == old.Id);
        var travelled = final.Banners.Single(b => b.Id == copy.Id);
        Assert.Equal(first, archived.Cut);
        Assert.Equal(copy.Cut, travelled.Cut);
        Assert.Equal(BannerStatus.Retired, archived.Status);
        Assert.Equal(92, archived.Condition);
        Assert.Equal(86, travelled.Condition);
        Assert.Equal(home.Id, Assert.Single(archived.Appearances).FixtureId);
        Assert.Equal(away.Id, Assert.Single(travelled.Appearances).FixtureId);
    }

    [Theory]
    [InlineData("slogan")]
    [InlineData("cloth")]
    [InlineData("ground")]
    [InlineData("lettering")]
    [InlineData("width")]
    [InlineData("height")]
    public void Changes_fork_a_new_revision_but_reprinting_an_old_one_does_not_move_the_latest(string field)
    {
        var (world, sim, owner, spec) = Start();
        var first = sim.CreateBanner(owner, spec);
        var same = sim.CreateBanner(owner, spec with { Name = "Unrelated" });
        Assert.NotEqual(first.Cut!.Design, same.Cut!.Design);
        Assert.Null(same.Cut.Parent);
        var changed = field switch
        {
            "slogan" => spec with { Slogan = "RED STARS" },
            "cloth" => spec with { Material = BannerMaterial.Vinyl },
            "ground" => spec with { Colour = DesignColour.Blue },
            "lettering" => spec with { TextColour = DesignColour.Blue },
            "width" => spec with { WidthMetres = 4 },
            _ => spec with { HeightMetres = 2 }
        };
        var second = sim.CreateBanner(owner, changed with { Name = "New cut", BasedOn = first.Id });
        Assert.Equal(first.Id, second.Cut!.Parent);
        Assert.Equal(first.Cut.Design, second.Cut.Design);
        Assert.Equal(2, second.Cut.Revision);
        Assert.NotEqual(first.Cut.Seal, second.Cut.Seal);
        var loaded = Reload(world);
        var play = new CampaignSimulator(loaded);
        var repeat = play.CreateBanner(owner, spec with { Name = "Original again", BasedOn = first.Id });
        Assert.Equal(first.Cut with { Parent = first.Id }, repeat.Cut);
        var stale = spec with { Name = "Late edit", BasedOn = first.Id, Slogan = "THIRD" };
        var balance = loaded.Organizations[owner].Cash;
        var sequence = loaded.IdentifierSequence;
        Assert.NotNull(play.QuoteBanner(owner, stale).UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => play.CreateBanner(owner, stale));
        Assert.Equal(sequence, loaded.IdentifierSequence);
        Assert.Equal(balance, loaded.Organizations[owner].Cash);
        var third = play.CreateBanner(owner, changed with { Name = "Third", BasedOn = second.Id, Slogan = "THIRD" });
        Assert.Equal(second.Id, third.Cut!.Parent);
        Assert.Equal(first.Cut.Design, third.Cut.Design);
        Assert.Equal(3, third.Cut.Revision);
        var saved = Reload(loaded);
        Assert.Equal(5, saved.Banners.Count);
        Assert.All(saved.Banners, b => CheckPurchase(saved, b));
        Assert.Equal(first.Cut, saved.Banners.Single(b => b.Id == first.Id).Cut);
        Assert.Equal(second.Cut, saved.Banners.Single(b => b.Id == second.Id).Cut);
    }

    [Fact]
    public void Another_organization_or_a_missing_pattern_is_not_a_source()
    {
        var (world, sim, owner, spec) = Start();
        var first = sim.CreateBanner(owner, spec);
        var other = world.Organizations.Values.First(o => o.Id != owner && o.Cash >= 18m &&
            o.Members.Values.Any(WorldState.IsCurrentMember));
        world.SelectOrganization(other.Id);
        var local = spec with { Name = "South", CreatorId = other.Members.First(p => WorldState.IsCurrentMember(p.Value)).Key };
        Assert.Null(sim.QuoteBanner(other.Id, local).UnavailableReason);
        var sequence = world.IdentifierSequence;
        foreach (var source in new[] { first.Id, new BannerId(Guid.NewGuid()) })
        {
            var invalid = local with { BasedOn = source };
            Assert.NotNull(sim.QuoteBanner(other.Id, invalid).UnavailableReason);
            Assert.Throws<InvalidOperationException>(() => sim.CreateBanner(other.Id, invalid));
        }
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Single(world.Banners);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("parent")]
    [InlineData("seal")]
    [InlineData("revision")]
    [InlineData("design")]
    [InlineData("lettering")]
    [InlineData("payment")]
    public void A_copy_cannot_change_its_source_drawing_or_purchase_on_load(string field)
    {
        var (world, sim, owner, spec) = Start();
        var first = sim.CreateBanner(owner, spec);
        var copy = sim.CreateBanner(owner, spec with { Name = "Second", BasedOn = first.Id });
        Assert.Throws<InvalidDataException>(() => Reload(world, json =>
        {
            var physical = json["Banners"]!.AsArray().Single(b => b!["Name"]!.GetValue<string>() == copy.Name)!;
            var cut = physical["Cut"]!;
            switch (field)
            {
                case "missing": physical["Cut"] = null; break;
                case "parent": cut["Parent"] = null; break;
                case "seal": cut["Seal"] = Guid.NewGuid(); break;
                case "revision": cut["Revision"] = 2; break;
                case "design": cut["Design"] = Guid.NewGuid(); break;
                case "lettering": physical["Slogan"] = "ALTERED"; break;
                case "payment":
                    json["Transactions"]!.AsArray().Single(t => t!["Id"]!.GetValue<Guid>() == copy.TransactionId)!
                        ["Amount"] = -1m;
                    break;
            }
        }));
    }
}
