using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(1,true,true)]
    [InlineData(2,true,true)]
    [InlineData(3,false,true)]
    [InlineData(1,true,false)]
    [InlineData(2,false,false)]
    public void Sandbox_rules_set_intake_new_commitments_and_gatherings_without_disabling_scheduled_play(
        int interval,bool intake,bool plan)
    {
        var policy = new SandboxRules(1,interval,intake,plan);
        var source = SandboxFactory.Example().Upgrade() with { Rules=policy };
        var world = SandboxFactory.Create(SupporterSandbox.Read(source.Export()),99);
        var play = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var game = play.UpcomingMatchdays(owner).First();
        play.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        play.AdvanceTo(game.Date.AddDays(-1));
        world = CoastsLoad(world);
        Assert.Equal(policy,world.Sandbox!.Rules);
        play = CampaignSimulator.ForLivePilot(world);
        play.AdvanceTo(new DateOnly(2027,12,30));
        world = CoastsLoad(world);
        Assert.NotNull(world.MatchdayPlans.Single(p=>p.FixtureId==game.Id && p.OrganizationId==owner).Outcome);
        Assert.Equal(plan,world.MatchdayPlans.Any(p => p.OrganizationId != owner && p.Outcome != null));
        Assert.Equal(intake,world.History.Any(e => e.Type == SupporterIntake.HistoryType));
        Assert.Contains(world.CommunityEvents,e => e.ScheduledOn.Year==2026 && e.Outcome!=null);
        Assert.Equal(interval==1,world.CommunityEvents.Any(e => e.ScheduledOn.Year==2027));
        play = CampaignSimulator.ForLivePilot(world);
        play.AdvanceTo(new DateOnly(2028,12,30));
        var last = CoastsLoad(world);
        Assert.Equal(policy,last.Sandbox!.Rules);
        Assert.Equal(interval != 3,last.CommunityEvents.Any(e => e.ScheduledOn.Year==2028));
        Assert.Equal(intake,last.History.Any(e => e.Type == SupporterIntake.HistoryType && e.Date.Year==2028));
        Assert.Equal(plan,last.MatchdayPlans.Any(p => p.OrganizationId!=owner && p.Outcome?.ResolvedOn.Year==2028));
        Assert.Equal(6,last.Seasons.Count(s => SandboxCountry.IsLocal(s) && s.IsComplete));
        Assert.True(last.Fixtures.Count(f => f.Result!=null) >= 108);
        Assert.All(last.CommunityEvents,e => Assert.NotNull(e.Outcome));
    }

    [Fact]
    public void Sandbox_rules_require_explicit_flags_and_preserve_default_campaign_results()
    {
        var old = SandboxFactory.Example();
        var copy = old.Upgrade() with { Rules=SandboxRules.Standard };
        var world = SandboxFactory.Create(old,2026);
        var test = SandboxFactory.Create(copy,2026);
        foreach (var opening in new[] {world,test})
            CampaignSimulator.ForLivePilot(opening).AdvanceTo(new DateOnly(2027,12,30));
        Assert.Equal(world.History.Select(e => (e.Id,e.Type,e.Date)),test.History.Select(e => (e.Id,e.Type,e.Date)));
        Assert.Equal(world.Transactions,test.Transactions);
        Assert.Throws<InvalidDataException>(() => (old with { Rules=SandboxRules.Standard }).Validate());
        foreach (Action<JsonNode> edit in new Action<JsonNode>[] {
            n=>n["Version"]=0,n=>n["GatheringInterval"]=0,n=>n["GatheringInterval"]=4,
            n=>n.AsObject().Remove("AnnualIntake"),n=>n.AsObject().Remove("AutomaticMatchdays")
        })
        {
            var json = JsonNode.Parse(copy.Export())!;
            edit(json["Rules"]!);
            Assert.Throws<InvalidDataException>(() => SupporterSandbox.Read(Encoding.UTF8.GetBytes(json.ToJsonString())));
        }
    }
}
