using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Persistence;
using Xunit;

namespace Terrace.Persistence.Tests;

public sealed class SaveSummaryTests
{
    [Fact]
    public void The_slot_summary_is_optional_and_must_match_the_actual_save()
    {
        var folder = Directory.CreateTempSubdirectory("terrace-slot-");
        try
        {
            var path = Path.Combine(folder.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            var world = CampaignFactory.CreateNewCampaign();
            store.Save(world, path, writeSummary: true);

            var view = Assert.IsType<CampaignSaveSummary>(store.ReadSummary(path));
            Assert.Equal(world.CurrentDate, view.Date);
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, view.FormatVersion);
            Assert.Equal("North Stand Collective", view.Organization);
            Assert.Null(view.Supporter);
            Assert.Equal(new CampaignFixtureSummary(new DateOnly(2026, 7, 10), "Red Stars", "White Borough"), view.NextMatch);

            // The old optional file did not have a fixture. It must still be readable as-is.
            var old = JsonNode.Parse(File.ReadAllText(path + ".summary"))!;
            Assert.True(old["Campaign"]!.AsObject().Remove("NextMatch"));
            File.WriteAllText(path + ".summary", old.ToJsonString());
            Assert.Equal(view with { NextMatch = null }, store.ReadSummary(path));

            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddMinutes(-4));
            Assert.Null(store.ReadSummary(path));
            Assert.Equal(world.CurrentDate, store.Load(path).CurrentDate);

            File.WriteAllText(path + ".summary", "{invalid json}");
            Assert.Null(store.ReadSummary(path));
            Assert.Equal(world.CurrentDate, store.Load(path).CurrentDate);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
