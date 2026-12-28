using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Achievement_fields_preserve_separate_sources_and_historical_tiers_without_awarding_standing()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var owner = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world);
        sim.RecruitMember(owner,Nikita);
        sim.RecruitMember(owner,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        var fund = sim.HoldFundraiser(owner, CommunityEventCatalog.FundingPurpose);
        var date = new DateOnly(2026,7,3);
        sim.ScheduleCommunityEvent(owner, CommunityEventKind.Culture, CommunityEventScale.Local, date, null);
        sim.ScheduleCommunityEvent(owner, CommunityEventKind.Charity, CommunityEventScale.Local, date.AddDays(1), fund.Id);
        sim.ScheduleCommunityEvent(owner, CommunityEventKind.Tournament, CommunityEventScale.Local, date.AddDays(2), null);
        var home = sim.UpcomingMatchdays(owner).First();
        sim.ConfirmMatchdayPlan(owner, home.Id, MatchdayPlanCatalog.HomeBanner);
        var banner = sim.CreateBanner(owner, new BannerSpecification("East rail", "NORTH", BannerMaterial.PaintedCloth,
            DesignColour.Red, DesignColour.White, 3, 1, Mikhail));
        sim.BookBanner(owner,banner.Id,home.Id);
        const PlayerRankingKind terrace = PlayerRankingKind.TerraceAchievements;
        const PlayerRankingKind league = PlayerRankingKind.FootballSeasons;
        Assert.Empty(sim.PlayerRankingsOf(owner,terrace));
        sim.AdvanceTo(home.Date);
        var before = (sim.CommunityStanding(owner),world.History.Count,world.Transactions.Count,world.Organizations[owner].Cash);
        var rows = sim.PlayerRankingsOf(owner,terrace);
        Assert.Equal(4,rows.Select(e=>e.Field).Distinct().Count());
        var art = rows.Single(e=>e.Field==AchievementField.StandArt);
        Assert.Equal(world.Banners.Single(b=>b.Id==banner.Id).Appearances.Single().HistoryId,art.Report);
        foreach(var row in rows.Where(row=>row!=art))
        {
            Assert.NotNull(row.Activity);
            Assert.Equal(row.Activity.Outcome!.HistoryId,row.Report);
            Assert.Single(world.History,h=>h.Id==row.Report && h.Date==row.Activity.EventDate);
        }
        var oral = rows.Single(e=>e.Field==AchievementField.OralHistory);
        var aid = rows.Single(e=>e.Field==AchievementField.MutualAid);
        Assert.Equal(20,aid.Activity!.Outcome!.Impact);
        var club = sim.PlayerRankingsOf(owner,league).First();
        Assert.Equal(AchievementField.Football,club.Field);
        Assert.Contains(club.Club!.Value,world.Seasons.Single(s=>s.Id==club.Season).Participants);
        Assert.Throws<InvalidOperationException>(()=>sim.SetPlayerTier(owner,league,art.Id,PlayerTier.S));
        sim.SetPlayerTier(owner,terrace,oral.Id,PlayerTier.D);
        sim.SetPlayerTier(owner,terrace,art.Id,PlayerTier.A);
        MotionSlot(world,"tiers");
        sim.SetPlayerTier(owner,terrace,aid.Id,PlayerTier.S);
        sim.SetPlayerTier(owner,league,club.Id,PlayerTier.C);
        Assert.Equal(before,(sim.CommunityStanding(owner),world.History.Count,world.Transactions.Count,world.Organizations[owner].Cash));
        var after = CivicSave(world);
        var play = new CampaignSimulator(after);
        play.AdvanceTo(home.Date.AddYears(5));
        play = new CampaignSimulator(CivicSave(after));
        foreach(var row in rows)
        {
            var next = play.PlayerRankingsOf(owner,terrace).Single(entry=>entry.Id==row.Id);
            Assert.Equal((row.Report,row.Field,row.SimulationTier),(next.Report,next.Field,next.SimulationTier));
            Assert.Equal(world.PlayerTierEntries.SingleOrDefault(e=>e.TargetId==row.Id)?.Tier,next.PlayerTier);
        }
        Assert.Equal(PlayerTier.C,play.PlayerRankingsOf(owner,league).Single(e=>e.Id==club.Id).PlayerTier);
        WithSave(path=>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var baseline = File.ReadAllText(path);
            foreach(var entry in world.PlayerTierEntries)
            foreach(var when in new[]{date.AddDays(-1),home.Date.AddDays(1)})
            {
                var j = JsonNode.Parse(baseline)!;
                j["PlayerTierEntries"]!.AsArray().Single(t=>t!["TargetId"]!.GetValue<string>()==entry.TargetId)!
                    ["LastChangedOn"]=when.ToString("yyyy-MM-dd");
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
