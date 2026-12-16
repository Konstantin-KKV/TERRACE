using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // One ordinary purchase per July–June season and a genuine later intake.
    // Leave only the last council question open for a real player.
    private static WorldState MixedCampaign(bool recruit = true, bool nearlyHome = false, bool earlyHome = false)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var club = world.Organizations[owner].ClubId;
        var sim = new CampaignSimulator(world,recurringPilotSeasons:true,boundRecurringAgenda:true,
            generateSupporterIntake:true,contextualEvents:true);
        void Settle(bool last)
        {
            foreach (var e in sim.PendingPlayerEvents())
            {
                if (e.DefinitionId == GroupService.Key)
                {
                    if (!last) sim.ResolveEvent(e.Id,GroupService.Decline);
                    continue;
                }
                var answer = sim.OfferedChoices(e.Id).FirstOrDefault(c => sim.ChoiceUnavailableReason(e.Id,c.Id) == null);
                if (answer != null) sim.ResolveEvent(e.Id,answer.Id);
            }
        }
        for (int year = 2026; year <= 2075; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            Settle(false);
            if (year == 2075 && recruit)
            {
                var newcomer = world.Characters.Values.Where(c => c.ClubAffinity == club && c.Age(world.CurrentDate) is >= 18 and < 30 &&
                    !c.Skills.Contains(CharacterSkill.CulturalWork) && !world.Organizations.Values.Any(o => o.Members.ContainsKey(c.Id)))
                    .OrderByDescending(c => c.BirthDate).First();
                sim.RecruitMember(owner,newcomer.Id);
            }
            bool home = earlyHome ? year < 2051 : nearlyHome ? year != 2027 : year % 2 == 0;
            var game = sim.UpcomingMatchdays(owner).First(f => (f.HomeClubId == club) == home);
            sim.ConfirmMatchdayPlan(owner,game.Id,home ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
            sim.AdvanceTo(game.Date);
            Settle(year == 2075);
        }
        return world;
    }

    [Theory]
    [InlineData(GroupService.Print)]
    [InlineData(GroupService.Teach)]
    [InlineData(GroupService.Decline)]
    public void Match_chronicle_allows_exactly_one_supported_council_choice(string choice)
    {
        var world = MixedCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var vote = Assert.Single(sim.PendingPlayerEvents());
        var owner = vote.OrganizationId;
        var proof = GroupService.ForOffer(world,vote)!.Chronicle!;
        Assert.Equal(50,proof.Records.Length);
        Assert.Equal(25,proof.HomeYears);
        Assert.Equal(25,proof.AwayYears);
        Assert.NotEqual(proof.Newcomer,proof.Witness);
        Assert.Equal(proof.Newcomer,Assert.Single(vote.EligibleCharacters));
        var memo = Assert.Single(world.History,h => h.Type == MatchChronicle.Link);
        Assert.Null(sim.HistoryTextFor(memo.Id,world.Organizations.Keys.First(id => id != owner)));
        var cash = world.Organizations[owner].Cash;
        sim.ResolveEvent(vote.Id,choice);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(vote.Id,choice));
        Assert.Equal(cash - (choice == GroupService.Print ? GroupService.Cost : 0),world.Organizations[owner].Cash);
        Assert.Equal(choice == GroupService.Teach,world.Characters[proof.Newcomer].Skills.Contains(CharacterSkill.CulturalWork));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            Assert.Equal(choice,active.TriggeredEvents.Single(e => e.Id == vote.Id).SelectedChoiceId);
            Assert.Equal(proof.Records,GroupService.ForOffer(active,vote)!.Records);
        });
    }

    [Fact]
    public void Match_chronicle_needs_an_opening_witness_on_the_closing_visit()
    {
        var world = MixedCampaign();
        var owner = world.SelectedOrganizationId!.Value;
        var book = MatchChronicle.At(world,owner,world.CurrentDate)!;
        var index = world.MatchdayPlans.FindIndex(p => p.Outcome?.HistoryId == book.Records[^1]);
        var closing = world.MatchdayPlans[index];
        // The attendance count alone still qualifies, but no original supporter is present.
        world.MatchdayPlans[index] = closing with { Outcome = closing.Outcome! with { Attendees = [book.Newcomer] } };
        Assert.Null(MatchChronicle.At(world,owner,world.CurrentDate));
    }

    // With home bookings in the later years, the older pair also has an
    // independent apprenticeship. Keep a football-only control by taking
    // every home date before the founders become old enough to teach.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Match_chronicle_needs_a_next_generation_on_the_closing_visit(bool earlyHome)
    {
        var world = MixedCampaign(recruit:false,earlyHome:earlyHome);
        Assert.Equal(!earlyHome,world.TriggeredEvents.Any(e=>StandHandover.Applies(e.DefinitionId)));
        Assert.Null(MatchChronicle.At(world,world.SelectedOrganizationId!.Value,world.CurrentDate));
        Assert.DoesNotContain(world.History,h => h.Type == MatchChronicle.Link);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var version=JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>();
            if (earlyHome) Assert.True(version<67);
            else Assert.Equal(73,version);
            Assert.Empty(CampaignSimulator.ForLivePilot(store.Load(path)).PendingPlayerEvents());
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Match_chronicle_rejects_replaced_sources_and_prevents_a_second_fiftieth_year(bool earlyHome)
    {
        var world = MixedCampaign(nearlyHome:true,earlyHome:earlyHome);
        Assert.Equal(!earlyHome,world.TriggeredEvents.Any(e=>StandHandover.Applies(e.DefinitionId)));
        var owner = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world,recurringPilotSeasons:true,boundRecurringAgenda:true,contextualEvents:true);
        var vote = Assert.Single(sim.PendingPlayerEvents());
        var proof = GroupService.ForOffer(world,vote)!.Chronicle!;
        Assert.Equal(earlyHome ? 25 : 49,proof.HomeYears);
        Assert.Single(world.History,h => h.Type == MatchChronicle.Link);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Single(CampaignSimulator.ForLivePilot(store.Load(path)).PendingPlayerEvents());
            var json = File.ReadAllText(path);
            Assert.Equal(earlyHome ? 67 : 73,JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                var history = node["History"]!.AsArray();
                var link = history.Single(h => h!["Type"]!.GetValue<string>() == MatchChronicle.Link)!;
                var source = history.Single(h => h!["Id"]!.GetValue<Guid>() == vote.TriggeringHistoryId.Value)!;
                change(node,link,source);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_,_) => node["FormatVersion"] = 63);
            Reject((node,_,_) => node["FormatVersion"] = earlyHome ? 73 : 67);
            Reject((_,link,_) => link["RestrictedTo"] = null);
            Reject((_,link,_) => link["RelatedEntityIds"]![4] = proof.Newcomer.Value);
            Reject((_,link,_) => link["RelatedEntityIds"]![2] = proof.Records[^1].Value);
            Reject((_,_,source) => source["RelatedEntityIds"]![17] = proof.Records[0].Value);
            Reject((node,_,_) => node["Transactions"]!.AsArray().First(t =>
                t!["Category"]!.GetValue<string>() == "Away travel")!["Amount"] = -1);
        });
        sim.ResolveEvent(vote.Id,GroupService.Decline);
        sim.AdvanceTo(new DateOnly(2076,7,1));
        var game = sim.UpcomingMatchdays(owner).First(f => f.HomeClubId == world.Organizations[owner].ClubId);
        sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(game.Date);
        Assert.Single(world.TriggeredEvents,e => e.DefinitionId == GroupService.Key && GroupService.Describe(world,e).Years == 50);
    }
}
