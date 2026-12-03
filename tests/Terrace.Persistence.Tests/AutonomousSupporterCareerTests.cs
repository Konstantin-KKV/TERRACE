using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class AutonomousSupporterCareerTests
{
    [Fact]
    public void A_generated_NPC_earns_every_role_from_recorded_matches_after_a_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Values.Single(item => item.Id != player);
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.AdvanceTo(new DateOnly(2027, 7, 10));
        var season = world.Seasons.Single(item => item.Id == PilotLeagueCalendar.SeasonIdFor(2027));
        var newcomer = SupporterIntake.CharacterIdFor(2027, season.Participants.ToList().IndexOf(railway.ClubId) + 1);
        Assert.DoesNotContain(newcomer, railway.Members.Keys);

        var directory = Directory.CreateTempSubdirectory("terrace-autonomous-career-");
        try
        {
            simulator.AdvanceTo(new DateOnly(2028, 7, 1));
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var reloaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(reloaded);
            var end = new DateOnly(2031, 1, 1);
            simulator.AdvanceTo(end);
            resumed.AdvanceTo(end);

            Assert.Equal(world.IdentifierSequence, reloaded.IdentifierSequence);
            Assert.Equal(world.History.Select(item => item.Id), reloaded.History.Select(item => item.Id));
            var bid = Assert.Single(reloaded.MembershipCandidacies, item => item.CharacterId == newcomer);
            Assert.True(bid.NominatedByNpc);
            Assert.Equal(AdmissionRoute.Recommendation, bid.AdmittedBy);
            Assert.Equal(railway.Id, bid.OrganizationId);
            Assert.Equal(MembershipStatus.Organizer, reloaded.Organizations[railway.Id].Members[newcomer]);
            Assert.Contains(CharacterSkill.Logistics, reloaded.Characters[newcomer].Skills);
            Assert.DoesNotContain(newcomer, reloaded.Organizations[player].Members.Keys);

            var mentor = bid.Recommendation!.RecommenderId;
            var duties = reloaded.History.Where(item => item.Type == CampaignSimulator.NpcSupporterDutyType
                && item.RelatedEntityIds.Contains(newcomer.Value)).ToList();
            Assert.Equal(4, duties.Count);
            Assert.Equal(4, duties.Select(item => item.Date).Distinct().Count());
            Assert.All(duties, duty =>
            {
                Assert.True(duty.Date > bid.ResolvedOn);
                var paid = Assert.Single(reloaded.MatchdayPlans, item => item.OrganizationId == railway.Id
                    && duty.RelatedEntityIds.Contains(item.FixtureId.Value));
                Assert.Contains(newcomer, paid.Outcome!.Attendees);
                Assert.Contains(mentor, paid.Outcome.Attendees);
                Assert.Null(resumed.HistoryTextFor(duty.Id, player));
            });
            Assert.Equal(2, reloaded.History.Count(item => item.Type == CampaignSimulator.NpcSupporterRoleType
                && item.RelatedEntityIds.Contains(newcomer.Value)));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
