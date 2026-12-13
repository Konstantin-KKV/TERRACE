using System.Text.Json.Nodes;
using Terrace.Application;

namespace Terrace.Persistence.Tests;

public sealed class CampaignFormatGuardTests
{
    [Fact]
    public void Load_rejects_campaign_with_unsupported_future_format_version()
    {
        var directory = Directory.CreateTempSubdirectory("terrace-format-guard-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            var world = NorthernCircuitCampaign.Create();
            store.Save(world, path);

            var unsupportedVersion = JsonCampaignStore.CurrentFormatVersion + 1;
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            snapshot["FormatVersion"] = unsupportedVersion;
            File.WriteAllText(path, snapshot.ToJsonString());

            var error = Assert.Throws<InvalidDataException>(() => store.Load(path));
            Assert.Equal($"Unsupported campaign format version: {unsupportedVersion}", error.Message);
        }
        finally
        {
            if (Directory.Exists(directory.FullName))
            {
                directory.Delete(recursive: true);
            }
        }
    }
}
