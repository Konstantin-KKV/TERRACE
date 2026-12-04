using System.IO.Compression;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CompactSaveTests
{
    [Fact]
    public void Compact_save_contains_the_same_snapshot_and_summary_and_can_replace_plain_json()
    {
        var world = NorthernCircuitCampaign.Create(2026);
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.AdvanceTo(world.CurrentDate.AddMonths(3));
        var directory = Directory.CreateTempSubdirectory("terrace-compact-save");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path, writeSummary: true);
            var plain = File.ReadAllBytes(path);
            var summary = store.ReadSummary(path);
            Assert.NotNull(summary);

            store.Save(world, path, writeSummary: true, compress: true);
            Assert.Equal(summary, store.ReadSummary(path));
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var json = new MemoryStream())
            {
                gzip.CopyTo(json);
                Assert.Equal(plain, json.ToArray());
            }

            File.Delete(path + ".summary");
            Assert.Null(store.ReadSummary(path));
            var loaded = store.Load(path);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(world.CurrentDate, loaded.CurrentDate);
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.True(new FileInfo(path).Length < plain.Length);
            store.Save(loaded, path, writeSummary: true);
            Assert.Equal(plain, File.ReadAllBytes(path));
            Assert.Equal(summary, store.ReadSummary(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void The_latest_format_keeps_earlier_gameplay_records_and_a_repeatable_four_year_continuation()
    {
        var world = NorthernCircuitCampaign.Create(2026);
        var group = world.SelectedOrganizationId!.Value;
        var simulator = CampaignSimulator.ForLivePilot(world);
        var lease = simulator.RentHeadquartersRoom(group);
        var issue = simulator.PublishFanzine(group, "The harbour letter", "The first home round.", 20);
        var creator = world.Organizations[group].LeaderId!.Value;
        var banner = simulator.CreateBanner(group, new BannerSpecification("Harbour cloth", "HARBOUR",
            BannerMaterial.PaintedCloth, DesignColour.Blue, DesignColour.White, 2, 1, creator));
        var home = simulator.UpcomingMatchdays(group).First(fixture => fixture.HomeClubId == world.Organizations[group].ClubId);
        simulator.ConfirmMatchdayPlan(group, home.Id, MatchdayPlanCatalog.HomeBanner);
        simulator.BookBanner(group, banner.Id, home.Id);
        simulator.AdvanceTo(home.Date);
        var repaired = simulator.RestoreBanner(group, banner.Id);

        var directory = Directory.CreateTempSubdirectory("terrace-cross-format");
        try
        {
            var initial = Path.Combine(directory.FullName, "initial.json");
            var straight = Path.Combine(directory.FullName, "straight.json");
            var resumed = Path.Combine(directory.FullName, "resumed.json");
            var store = new JsonCampaignStore();
            store.Save(world, initial, compress: true);
            var loaded = store.Load(initial);
            Assert.Equal(lease.Decision.Id, loaded.HeadquartersTenancyOn(group, loaded.CurrentDate)!.Id);
            Assert.Equal(issue, Assert.Single(loaded.FanzineIssues));
            Assert.Equal(Assert.Single(repaired.Restorations), Assert.Single(loaded.Banners.Single(item => item.Id == banner.Id).Restorations));

            var target = home.Date.AddYears(4);
            simulator.AdvanceTo(target);
            CampaignSimulator.ForLivePilot(loaded).AdvanceTo(target);
            store.Save(world, straight);
            store.Save(loaded, resumed);
            Assert.Equal(File.ReadAllBytes(straight), File.ReadAllBytes(resumed));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
