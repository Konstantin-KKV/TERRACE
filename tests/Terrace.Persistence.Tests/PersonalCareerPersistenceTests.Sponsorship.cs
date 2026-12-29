using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Trainee_sponsorship_survives_reload_and_depends_on_live_governance(bool sponsorLeaves, bool unbookedGame)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var host = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000003"));
        world.SelectOrganization(group);
        var game = CampaignSimulator.ForLivePilot(world);
        var initial = world.Characters.Keys.ToHashSet();
        game.AdvanceTo(new DateOnly(2027, 7, 10));
        game.BeginPersonalCareer(host);
        var club = world.Organizations[group].ClubId;
        var guest = Assert.Single(world.Characters.Values, c => !initial.Contains(c.Id) && c.ClubAffinity == club).Id;
        var home = world.Fixtures.Where(f => f.HomeClubId == club && f.Date > world.CurrentDate).OrderBy(f => f.Date).Take(2).ToList();
        const CareerCommitmentKind sponsor = CareerCommitmentKind.VouchForTrainee;
        foreach (var f in home)
        {
            game.BookPersonalTrip(f.Id, PersonalTravel.HomeTicket);
            game.AdvanceTo(f.Date);
            game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, guest);
            Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(sponsor, group, guest));
        }
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        game.DoCareerChoice(CareerCommitmentKind.Mentor, group, guest);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(sponsor, group, guest));
        Assert.Null(game.OpenCandidacy(group, guest));
        var lesson = world.Career!.Commitments.Last();
        Assert.DoesNotContain(game.DecisionJournal(), d => d.Topic == DecisionTopic.TraineeReference);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        if (unbookedGame)
        {
            var next = game.UpcomingMatchdays(group).First();
            game.AdvanceTo(next.Date.AddDays(-3));
        }
        var free = game.PersonalFreeHours(world.CurrentDate);
        var cash = world.Organizations[group].Cash;
        var offer = Assert.Single(game.PersonalProgressionChoices(group), c => c.Kind == sponsor);
        Assert.Null(offer.UnavailableReason);
        var offerDay = world.CurrentDate;
        var opportunity = Assert.Single(game.PreviewPersonalWeek().Dates[0].Decisions, d => d.Topic == DecisionTopic.TraineeReference);
        Assert.Equal(DecisionPriority.Opportunity, opportunity.Priority);
        Assert.Equal(new LearnerInvitation(guest, lesson.RecordId, 1), opportunity.Learner);
        Assert.Equal(group, opportunity.Group);
        Assert.Equal(offerDay, opportunity.On);
        Assert.Equal(lesson.On.AddDays(PersonalCareer.SponsorWindowDays), opportunity.Due);
        Assert.Contains(opportunity, game.DecisionJournal());
        Assert.NotEqual(opportunity, game.DecisionStop());
        if (!sponsorLeaves)
        {
            SavePriorities(world, "reference");
            var passed = CoastsLoad(world);
            var expired = CampaignSimulator.ForLivePilot(passed);
            expired.AdvanceTo(opportunity.Due!.Value);
            var closing = Assert.Single(expired.DecisionJournal(), d => d.Topic == DecisionTopic.TraineeReference);
            Assert.Equal(closing.On, closing.Due);
            SavePriorities(passed, "reference-last");
            expired.AdvanceTo(closing.On.AddDays(1));
            Assert.DoesNotContain(expired.DecisionJournal(), d => d.Topic == DecisionTopic.TraineeReference);
            Assert.Throws<InvalidOperationException>(() => expired.DoCareerChoice(sponsor, group, guest));
            Assert.Null(expired.OpenCandidacy(group, guest));
        }
        game.DoCareerChoice(sponsor, group, guest);
        Assert.DoesNotContain(game.DecisionJournal(), d => d.Topic == DecisionTopic.TraineeReference);
        Assert.Equal(free - 1, game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash, world.Organizations[group].Cash);
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[group].Members[guest]);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(sponsor, group, guest));
        var bid = game.OpenCandidacy(group, guest)!;
        Assert.Equal(host, bid.Recommendation!.RecommenderId);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            Assert.True(resumed.HasTaughtNewcomer(group, guest));
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(34, json["FormatVersion"]!.GetValue<int>());
            json["FormatVersion"] = 33;
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            if (sponsorLeaves) resumed.DoCareerChoice(CareerCommitmentKind.Resign, group);
            if (unbookedGame) resumed.SetPersonalMode(false);
            resumed.AdvanceTo(bid.NominatedOn.AddDays(1));
            Assert.NotNull(resumed.OpenCandidacy(group, guest));
            resumed.AdvanceTo(bid.NominatedOn.AddDays(7));
            if (unbookedGame)
            {
                var fixture = Assert.Single(loaded.Fixtures, f => f.Date == bid.NominatedOn.AddDays(3)
                    && (f.HomeClubId == club || f.AwayClubId == club));
                Assert.NotNull(fixture.Result);
                Assert.Null(resumed.MatchdayPlanFor(group, fixture.Id));
            }
            store.Save(loaded, path);
            var closed = store.Load(path);
            var result = Assert.Single(closed.MembershipCandidacies, item => item.Id == bid.Id);
            Assert.Equal(sponsorLeaves ? CandidacyStatus.Declined : CandidacyStatus.Admitted, result.Status);
            if (!sponsorLeaves) Assert.Equal(MembershipStatus.RegularMember, closed.Organizations[group].Members[guest]);
            Assert.Contains(CharacterSkill.Logistics, closed.Characters[guest].Skills);
            if (!sponsorLeaves) CheckMatchResponsibilities(store, closed, group, guest, path);
        });
    }

    private static void CheckMatchResponsibilities(JsonCampaignStore store, WorldState world, OrganizationId group,
        CharacterId guest, string path)
    {
        const CareerCommitmentKind review = CareerCommitmentKind.MatchDebrief;
        var game = CampaignSimulator.ForLivePilot(world);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(review, group, guest));
        for (int i = 1; i <= 4; i++)
        {
            // Reserve real home attendance in organization mode. The trainee
            // cannot award themselves a role or spend the household account.
            game.SetPersonalMode(false);
            var fixture = game.UpcomingMatchdays(group).FirstOrDefault(f => f.HomeClubId == world.Organizations[group].ClubId);
            if (fixture is null)
            {
                game.AdvanceTo(new DateOnly(world.CurrentDate.Year + 1, 7, 1));
                fixture = game.UpcomingMatchdays(group).First(f => f.HomeClubId == world.Organizations[group].ClubId);
            }
            game.ConfirmMatchdayPlan(group, fixture.Id, MatchdayPlanCatalog.HomeBanner);
            game.AdvanceTo(fixture.Date);
            game.SetPersonalMode(true);
            Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(review, group, guest));
            game.AdvanceTo(fixture.Date.AddDays(1));
            var offer = Assert.Single(game.PersonalProgressionChoices(group), c => c.Debrief?.Learner == guest);
            Assert.Equal(fixture.Id, offer.Debrief!.Plan.FixtureId);
            var hours = game.PersonalFreeHours(world.CurrentDate);
            game.DoCareerChoice(review, group, guest);
            Assert.Equal(hours - 2, game.PersonalFreeHours(world.CurrentDate));
            store.Save(world, path);
            world = store.Load(path);
            game = CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(review, group, guest));
            Assert.Equal(i, world.History.Count(e => e.Type == "MatchdayDebrief"));
            Assert.Equal(i < 2 ? MembershipStatus.RegularMember : i < 4 ? MembershipStatus.ActiveMember : MembershipStatus.Organizer,
                world.Organizations[group].Members[guest]);
        }
        // While directly managing the group, no one may retire the incumbent
        // for the player. In a veteran's personal diary, the office stays alive.
        var incumbent = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004"));
        game.DoCareerChoice(CareerCommitmentKind.Retire, group);
        game.SetPersonalMode(false);
        game.SetLeader(group, incumbent);
        world.Characters[incumbent] = world.Characters[incumbent] with { BirthDate = world.CurrentDate.AddYears(-66) };
        store.Save(world, path);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(incumbent, world.Organizations[group].LeaderId);
        Assert.Null(world.Characters[incumbent].SteppedBackOn);
        // Compare from the same day. The organization branch can already
        // have opened a confidence question, which must take precedence.
        world = store.Load(path);
        game = CampaignSimulator.ForLivePilot(world);
        game.SetPersonalMode(true);
        game.AdvanceTo(world.CurrentDate.AddDays(2));
        Assert.Equal(guest, world.Organizations[group].LeaderId);
        Assert.NotNull(world.Characters[incumbent].SteppedBackOn);
        store.Save(world, path);
        world = store.Load(path);
        Assert.Equal(guest, world.Organizations[group].LeaderId);
        var entries = world.Career!.Commitments.Where(c => c.Kind == review).ToList();
        var last = entries.Last();
        world.Career.Commitments[world.Career.Commitments.IndexOf(last)] = last with { Subject = entries[0].Subject };
        store.Save(world, path);
        Assert.Throws<InvalidDataException>(() => store.Load(path));
    }
}
