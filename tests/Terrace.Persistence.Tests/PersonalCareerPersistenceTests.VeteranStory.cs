using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly OrganizationId StoryGroup = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId StoryVeteran = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly CharacterId StoryTraveller = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));

    // Both visits predate the personal career. The group has the original signed
    // orders, settled attendance and stamps. No lesson or role is injected.
    private static (WorldState World, CharacterId Learner) VeteranVisit(bool home)
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(StoryGroup);
        var sim = new CampaignSimulator(world);
        var club = world.Organizations[StoryGroup].ClubId;
        var learner = home ? Nikita : StoryTraveller;
        var old = sim.UpcomingMatchdays(StoryGroup).First(f => (f.HomeClubId == club) == home);
        if (!home) sim.ChangeMembershipStatus(StoryGroup, learner, MembershipStatus.InactiveMember);
        sim.ConfirmMatchdayPlan(StoryGroup, old.Id, home ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
        sim.AdvanceTo(old.Date);
        if (home) sim.RecruitMember(StoryGroup, learner);
        else sim.ChangeMembershipStatus(StoryGroup, learner, MembershipStatus.RegularMember);
        var joint = sim.UpcomingMatchdays(StoryGroup).First(f => f.HomeClubId == club);
        sim.ConfirmMatchdayPlan(StoryGroup, joint.Id, MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(old.Date.AddYears(5).AddDays(-1));
        sim.SetRelationship(new(StoryVeteran, learner, 40, 35, true));
        sim.BeginPersonalCareer(StoryVeteran);
        sim.DoCareerChoice(CareerCommitmentKind.Retire, StoryGroup);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.ShareHistory, StoryGroup, learner));
        sim.AdvanceTo(old.Date.AddYears(5));
        return (world, learner);
    }

    [Theory]
    [InlineData(true, CharacterSkill.CulturalWork)]
    [InlineData(false, CharacterSkill.Logistics)]
    public void Veteran_lesson_survives_reload_and_later_departures_without_rewriting_old_visits(bool home, CharacterSkill skill)
    {
        var (world, learner) = VeteranVisit(home);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.True(JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>() < 37);
            var active = store.Load(path);
            var sim = new CampaignSimulator(active);
            var hours = sim.PersonalFreeHours(active.CurrentDate);
            var cash = active.Organizations[StoryGroup].Cash;
            var wallet = active.PersonalBalance(StoryVeteran);
            Assert.DoesNotContain(skill, active.Characters[learner].Skills);
            sim.DoCareerChoice(CareerCommitmentKind.ShareHistory, StoryGroup, learner);
            Assert.Equal(hours - 2, sim.PersonalFreeHours(active.CurrentDate));
            Assert.Equal(wallet, active.PersonalBalance(StoryVeteran));
            Assert.Equal(cash, active.Organizations[StoryGroup].Cash);
            store.Save(active, path, compress: true);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            var lesson = Assert.Single(loaded.Career!.Commitments, c => c.Kind == CareerCommitmentKind.ShareHistory);
            Assert.Equal(world.MatchdayPlans[0].FixtureId.Value, lesson.Subject);
            Assert.Equal(learner, lesson.Counterpart);
            Assert.Contains(skill, loaded.Characters[learner].Skills);
            Assert.Equal(world.Transactions.ToArray(), loaded.Transactions.ToArray());
            Assert.Equal(world.PassportStamps.ToArray(), loaded.PassportStamps.ToArray());
            var record = Assert.Single(loaded.History, h => h.Type == PersonalCareer.StoryHistory);
            Assert.Equal(StoryGroup, Assert.Single(record.RestrictedTo!));
            Assert.Equal(2, loaded.Memories.Count(m => m.HistoricalEventId == record.Id));
            Assert.NotNull(resumed.PersonalCommitmentText(lesson.RecordId, StoryVeteran));
            Assert.Null(resumed.PersonalCommitmentText(lesson.RecordId, learner));
            resumed.AdvanceTo(loaded.CurrentDate.AddDays(1));
            Assert.Throws<InvalidOperationException>(() => resumed.DoCareerChoice(CareerCommitmentKind.ShareHistory, StoryGroup, learner));
            resumed.SetPersonalMode(false);
            resumed.ChangeMembershipStatus(StoryGroup, learner, MembershipStatus.FormerMember);
            resumed.ChangeMembershipStatus(StoryGroup, StoryVeteran, MembershipStatus.FormerMember);
            store.Save(loaded, path);
            var after = store.Load(path);
            Assert.Contains(skill, after.Characters[learner].Skills);
            Assert.NotNull(new CampaignSimulator(after).PersonalCommitmentText(lesson.RecordId, StoryVeteran));
        });
    }

    [Fact]
    public void Veteran_lesson_rejects_broken_receipts_time_eligibility_and_attendance_links()
    {
        var (world, learner) = VeteranVisit(false);
        var sim = new CampaignSimulator(world);
        sim.DoCareerChoice(CareerCommitmentKind.ShareHistory, StoryGroup, learner);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            string clean = File.ReadAllText(path);
            Assert.Equal(37, JsonNode.Parse(clean)!["FormatVersion"]!.GetValue<int>());
            Assert.NotNull(store.Load(path).Career);
            void Reject(Action<JsonNode> edit)
            {
                var data = JsonNode.Parse(clean)!;
                edit(data);
                File.WriteAllText(path, data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            JsonNode Story(JsonNode data) => data["History"]!.AsArray()
                .Single(x => x!["Type"]!.GetValue<string>() == PersonalCareer.StoryHistory)!;
            JsonNode Entry(JsonNode data) => data["PersonalCareer"]!["Commitments"]!.AsArray().Last()!;
            JsonNode Person(JsonNode data) => data["Characters"]!.AsArray()
                .Single(x => x!["Id"]!.GetValue<string>() == learner.Value.ToString())!;
            Reject(data => data["FormatVersion"] = 36);
            Reject(data => data["PersonalCareer"]!["Commitments"]!.AsArray().RemoveAt(1));
            Reject(data => Entry(data)["Hours"] = 1);
            Reject(data => Person(data)["Skills"] = new JsonArray());
            Reject(data => Person(data)["BirthDate"] = "2015-03-01");
            Reject(data => Person(data)["BirthDate"] = "1991-04-04");
            Reject(data => Story(data)["RestrictedTo"] = new JsonArray());
            Reject(data => Story(data)["RelatedEntityIds"]![6] = world.MatchdayPlans[0].Id.Value);
            Reject(data => Story(data)["RelatedEntityIds"]![5] = Guid.Empty);
            Reject(data => data["MatchdayPlans"]![0]!["Cost"] = 1);
            Reject(data => data["MatchdayPlans"]![1]!["Cost"] = 0);
            Reject(data => data["Transactions"]!.AsArray().Single(t =>
                t!["Id"]!.GetValue<string>() == world.MatchdayPlans[1].TransactionId.ToString())!["Amount"] = -1);
            Reject(data => data["MatchdayPlans"]![0]!["Outcome"]!["AttendeeIds"]!.AsArray().Add(learner.Value));
            Reject(data => data["Memories"]!.AsArray().First(m =>
                m!["HistoricalEventId"]!.GetValue<string>() == Story(data)["Id"]!.GetValue<string>())!["IsKnown"] = false);
        });
    }
}
