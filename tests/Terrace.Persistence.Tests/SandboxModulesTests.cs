using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Sandbox_upgrade_two_independent_copies_and_reassemble_without_changing_their_history_or_draw()
    {
        var existing = SandboxFactory.Example() with { StartEnd = 3 };
        var original = existing.Export();
        var copy = SupporterSandbox.Read(original).Upgrade();
        Assert.Equal(2,copy.Version);
        Assert.Equal(copy.Export(),copy.Upgrade().Export());
        Assert.DoesNotContain("Register",Encoding.UTF8.GetString(original));
        var home = copy.SingleLeague(9001,3);
        var second = existing.SingleLeague(9002,1);
        var archive = home.Export();
        var other = second.Export();
        var changed = home with { Countries = [home.Countries[0] with { League = "New Foundry League" }] };
        var together = SupporterSandbox.Read(changed.Export()).WithLeague(SupporterSandbox.Read(other));
        Assert.Equal(existing.Countries[0].League,together.Countries[0].Register!.FoundingTitle);
        Assert.Equal("New Foundry League",together.Countries[0].League);
        Assert.Equal(3,together.StartEnd);
        Assert.Equal(home.StartCountry,together.StartCountry);
        Assert.Equal(other,together.SingleLeague(9002,1).Export());
        var world = SandboxFactory.Create(together,99);
        var prior = SandboxFactory.Create(existing,99);
        Assert.Equal(prior.SelectedOrganizationId,world.SelectedOrganizationId);
        Assert.Equal(prior.Fixtures.Select(f=>f.Id),world.Fixtures.Select(f=>f.Id));
        Assert.Equal(prior.Organizations.Keys,world.Organizations.Keys);
        var play = CampaignSimulator.ForLivePilot(world);
        play.AdvanceTo(new DateOnly(2028,12,30));
        var restored = CoastsLoad(world);
        Assert.Equal(world.History.Select(e => e.Id),restored.History.Select(e => e.Id));
        Assert.Equal(together.Export(),restored.Sandbox!.Export());
        Assert.Equal(original,existing.Export());
        Assert.Equal(archive,home.Export());
        if (Environment.GetEnvironmentVariable("TERRACE_QA_PACK_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            foreach (var (name,data) in new[] { ("original",original),("first",archive),("second",other),("both",together.Export()) })
            {
                using var output = new FileStream(Path.Combine(folder,name+".json"),FileMode.CreateNew);
                output.Write(data);
            }
        }
    }

    [Fact]
    public void Sandbox_invalid_reference_duplicate_addition_and_bad_schema_leave_the_source_intact()
    {
        var example = SandboxFactory.Example();
        var one = example.SingleLeague(9001,1);
        var second = example.SingleLeague(9002,3);
        var archive = one.Export();
        foreach (Action<JsonNode> edit in new Action<JsonNode>[] {
            item => item["Namespace"]="terrace.local/1/9001",
            item => item["Requires"]="unavailable",
            item => item["Competition"]=Guid.Empty,
            item => item["Version"]=3,
            item => item["FoundingTitle"]="",
            item => item["Script"]="ignored.gd"
        })
        {
            var json = JsonNode.Parse(second.Export())!;
            edit(json["Countries"]![0]!["Register"]!);
            Assert.Throws<InvalidDataException>(() => SupporterSandbox.Read(Encoding.UTF8.GetBytes(json.ToJsonString())));
            Assert.Equal(archive,one.Export());
        }
        Assert.Throws<InvalidDataException>(() => (one with { Version=1 }).Validate());
        Assert.Throws<InvalidDataException>(() => (example with { Version=2 }).Validate());
        Assert.Throws<InvalidDataException>(() => one.SingleLeague(9003,1));
        Assert.Throws<InvalidDataException>(() => one.SingleLeague(9001,0));
        Assert.Equal("League collision",Assert.Throws<InvalidDataException>(() => one.WithLeague(one)).Message);
        Assert.Equal("One league",Assert.Throws<InvalidDataException>(() => one.WithLeague(example)).Message);
        var clash = second with { Countries = [second.Countries[0] with { League=one.Countries[0].League }] };
        Assert.Equal("League",Assert.Throws<InvalidDataException>(() => one.WithLeague(clash)).Message);
        Assert.Equal(archive,one.Export());
    }
}
