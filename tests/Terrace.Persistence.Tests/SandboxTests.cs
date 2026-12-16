using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SandboxTests
{
    [Theory]
    [InlineData(99,9001)]
    [InlineData(2026,9002)]
    public void Two_new_leagues_play_independently_across_three_seasons_and_preserve_the_original_slot(int seed,int start)
    {
        var project = SandboxFactory.Example() with {StartCountry=start, StartEnd=2};
        var bytes = project.Export();
        var copy = SupporterSandbox.Read(bytes);
        Assert.Equal(bytes,copy.Export());
        var world = SandboxFactory.Create(copy,seed);
        var country = copy.Countries.Single(c=>c.Number==start);
        var side = country.Ends[1];
        var id = new OrganizationId(country.Key("group",2));
        Assert.Equal(id,world.SelectedOrganizationId);
        Assert.Equal(side.Treasury,world.Organizations[id].Cash);
        Assert.Equal(side.Governance,world.Organizations[id].Governance);
        Assert.Equal(2,world.Organizations[id].Members.Count);
        var store = new JsonCampaignStore();
        string path=Path.GetTempFileName(), normal=Path.GetTempFileName();
        try
        {
            store.Save(CampaignFactory.CreateNewCampaign(seed),normal);
            var prior = File.ReadAllBytes(normal);
            for (int year=2026; year<=2028; year++)
            {
                var sim = CampaignSimulator.ForLivePilot(world);
                sim.AdvanceTo(new DateOnly(year,12,30));
                store.Save(world,path,writeSummary:true,compress:year%2==0);
                Assert.True(store.ReadSummary(path)!.Modified);
                world = store.Load(path);
                Assert.Equal(bytes,world.Sandbox!.Export());
                foreach (var c in project.Countries)
                {
                    var games = world.Seasons.Where(s=>s.CompetitionId.Value==c.Key("competition")).ToList();
                    Assert.Equal(year-2025,games.Count(s=>s.IsComplete));
                    Assert.False(games.Last().IsComplete);
                    Assert.Equal(12,games.Last().FixtureIds.Count);
                    foreach (var club in games.First().Participants)
                    {
                        var arrivals=world.Characters.Values.Where(person=>person.ClubAffinity==club &&
                            person.Provenance==DataProvenance.Simulated).ToList();
                        Assert.Equal(year-2026,arrivals.Count);
                        Assert.All(arrivals,person=>Assert.Contains(world.History,h=>h.Type==SupporterIntake.HistoryType &&
                            h.RelatedEntityIds.Contains(person.Id.Value)));
                    }
                    Assert.Equal(c.Rates(),world.Countries[new CountryId(c.Key("country"))].SimulatedEconomy);
                }
            }
            Assert.Equal(prior,File.ReadAllBytes(normal));
            Assert.Null(store.Load(normal).Sandbox);
        }
        finally { File.Delete(path);File.Delete(path+".summary");File.Delete(normal); }
    }

    [Fact]
    public void Broken_imports_never_replace_a_valid_project()
    {
        var project=SandboxFactory.Example();
        var first=project.Countries[0];
        var broken=first with {Ends=[first.Ends[1],..first.Ends.Skip(1)]};
        foreach (var (bad,reason) in new (SupporterSandbox,string)[]{
            (project with {Countries=[first,first]},"Country ID"),
            (project with {Countries=[broken]},"Team ID"),
            (project with {Countries=[first with {Rounds=7}]},"Schedule"),
            (project with {Countries=[first with {CostPercent=999}]},"Cost"),
            (project with {Countries=[first with {Ends=[first.Ends[0] with {Treasury=5001},..first.Ends.Skip(1)]}]},"Treasury"),
            (project with {Countries=[first with {Ends=[first.Ends[0] with {City="Moscow"},..first.Ends.Skip(1)]}]},"City"),
            (project with {StartEnd=6},"Start"),
            (project with {Parent="newer"},"Schema")})
            Assert.Equal(reason,Assert.Throws<InvalidDataException>(()=>SandboxFactory.Create(bad,99)).Message);
        var raw=Encoding.UTF8.GetString(project.Export());
        foreach (string field in new[]{"Version","Unknown"})
            Assert.Throws<InvalidDataException>(()=>SupporterSandbox.Read(Encoding.UTF8.GetBytes(raw.Insert(1,"\""+field+"\":1,"))));
        Assert.Throws<InvalidDataException>(()=>SupporterSandbox.Read(new byte[SupporterSandbox.Limit+1]));
        Assert.NotNull(SandboxFactory.Create(project,99).Sandbox);
    }

    [Fact]
    public void Lost_or_reassigned_custom_leagues_are_rejected_on_load()
    {
        var project=SandboxFactory.Example();
        var store=new JsonCampaignStore();
        var file=Path.GetTempFileName();
        try
        {
            store.Save(SandboxFactory.Create(project,99),file);
            var original=File.ReadAllText(file);
            foreach (Action<JsonNode> edit in new Action<JsonNode>[]{
                n=>n["Sandbox"]=null,
                n=>n["Sandbox"]!["Countries"]!.AsArray().RemoveAt(1),
                n=>n["Sandbox"]!["Countries"]![0]!["Ends"]![0]!.AsObject().Remove("Treasury"),
                n=>n["FormatVersion"]=66,
                n=>n["Sandbox"]!["Countries"]![0]!["Ends"]![0]!.AsObject().Remove("Governance"),
                n=>n["Sandbox"]!["Countries"]![0]!["Number"]=9009,
                n=>n["Sandbox"]!["Countries"]![0]!["Rounds"]=0})
            {
                var obj=JsonNode.Parse(original)!;
                edit(obj);
                File.WriteAllText(file,obj.ToJsonString());
                var failure=Record.Exception(()=>store.Load(file));
                Assert.True(failure is InvalidDataException or System.Text.Json.JsonException);
            }
        }
        finally { File.Delete(file); }
    }
}
