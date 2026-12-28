using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(75)]
    [InlineData(100)]
    [InlineData(115)]
    [InlineData(125)]
    [InlineData(150)]
    public void Sandbox_opening_prices_move_the_second_order_without_changing_the_other_country(int rate)
    {
        var original=SandboxFactory.Example();
        var local=original.Countries[0];
        var project=original with { Countries=[local with {
            CostPercent=rate, Ends=local.Ends.Select(t=>t.Number==1 ? t with {Treasury=180} : t).ToArray()
        }, original.Countries[1]] };
        var world=SandboxFactory.Create(SupporterSandbox.Read(project.Export()),99);
        var play=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var club=world.Organizations[id].ClubId;
        var home=world.Fixtures.Where(f=>f.HomeClubId==club).MinBy(f=>f.Date)!;
        var away=world.Fixtures.Where(f=>f.AwayClubId==club).MinBy(f=>f.Date)!;
        var banner=play.PreviewMatchdayOptions(id,home.Id).Single(p=>p.Option.Id==MatchdayPlanCatalog.HomeBanner);
        var train=play.PreviewMatchdayOptions(id,away.Id).Single(p=>p.Option.Id==MatchdayPlanCatalog.AwayRail);
        Assert.Equal(0.8m*rate,banner.Option.Cost);
        Assert.Equal(0.9m*rate,train.Option.Cost);
        Assert.Equal(180m,world.Organizations[id].Cash);
        play.ConfirmMatchdayPlan(id,home.Id,banner.Option.Id);
        world=CoastsLoad(world);
        play=CampaignSimulator.ForLivePilot(world);
        var second=play.PreviewMatchdayOptions(id,away.Id).Single(p=>p.Option.Id==train.Option.Id);
        Assert.Equal(180m-1.7m*rate,second.BalanceAfter);
        Assert.Equal(Math.Max(0,1.7m*rate-180m),second.FundingGap);
        Assert.All(play.PreviewMatchdayOptions(id,home.Id),p=>Assert.Equal(0m,p.FundingGap));
        if (rate<=100)
        {
            Assert.Null(second.UnavailableReason);
            play.ConfirmMatchdayPlan(id,away.Id,train.Option.Id);
            Assert.Equal(second.BalanceAfter,world.Organizations[id].Cash);
        }
        else
        {
            Assert.NotNull(second.UnavailableReason);
            Assert.Throws<InvalidOperationException>(()=>play.ConfirmMatchdayPlan(id,away.Id,train.Option.Id));
            Assert.Equal(180m-banner.Option.Cost,world.Organizations[id].Cash);
        }
        var other=new OrganizationId(original.Countries[1].Key("group",1));
        var match=world.Fixtures.First(f=>f.HomeClubId==world.Organizations[other].ClubId);
        Assert.Equal(100m,play.PreviewMatchdayOptions(other,match.Id).Single(p=>p.Option.Id==banner.Option.Id).Option.Cost);
        Assert.Equal(project.Export(),CoastsLoad(world).Sandbox!.Export());
    }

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
