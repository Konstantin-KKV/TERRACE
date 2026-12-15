using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PersonalVeteranStoryTests
{
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private const CareerCommitmentKind Lesson = CareerCommitmentKind.ShareHistory;

    private static (WorldState World, CampaignSimulator Game, Fixture Away, Fixture Home, Fixture Shared) Archive(
        bool homeVisit = false, bool secondPupil = false)
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(Railway);
        var game = new CampaignSimulator(world);
        var club = world.Organizations[Railway].ClubId;
        var games = world.Fixtures.Where(f => f.HomeClubId == club || f.AwayClubId == club).OrderBy(f => f.Date).ToArray();
        var (home, away, shared) = (games[0], games[1], games[2]);
        game.ChangeMembershipStatus(Railway, Elena, MembershipStatus.InactiveMember);
        if (homeVisit) game.ConfirmMatchdayPlan(Railway, home.Id, MatchdayPlanCatalog.HomeBanner);
        game.ConfirmMatchdayPlan(Railway, away.Id, MatchdayPlanCatalog.AwayRail);
        game.AdvanceTo(away.Date);
        game.ChangeMembershipStatus(Railway, Elena, MembershipStatus.ActiveMember);
        if (secondPupil)
        {
            game.RecruitMember(Railway, Nikita);
            game.SetRelationship(new SetRelationshipCommand(Nikita, Pavel, 20, 10, true));
        }
        game.ConfirmMatchdayPlan(Railway, shared.Id, MatchdayPlanCatalog.HomeBanner);
        game.AdvanceTo(away.Date.AddYears(5).AddDays(-1));
        game.SetRelationship(new SetRelationshipCommand(Pavel, Elena, 20, 10, true));
        game.BeginPersonalCareer(Pavel);
        return (world, game, away, home, shared);
    }

    private static CareerChoice[] Stories(CampaignSimulator game) =>
        game.PersonalProgressionChoices(Railway).Where(c => c.Kind == Lesson).ToArray();

    [Fact]
    public void On_the_fifth_anniversary_a_retired_traveller_can_pass_on_a_real_journey_once()
    {
        var (world, game, away, _, shared) = Archive();
        game.DoCareerChoice(CareerCommitmentKind.Retire, Railway);
        Assert.Empty(Stories(game));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(Lesson, Railway, Elena));
        game.AdvanceTo(away.Date.AddYears(5));
        var offer = Assert.Single(Stories(game));
        Assert.Null(offer.UnavailableReason);
        Assert.Equal(Elena, offer.Counterpart);
        Assert.Equal(new VeteranStory(Elena, away.Id, away.Date, world.VenueOf(away).Ground, CharacterSkill.Logistics), offer.Story);
        var hours = game.PersonalFreeHours(world.CurrentDate);
        var money = (world.PersonalBalance(Pavel), world.Organizations[Railway].Cash, world.Transactions.Count);
        var stamps = world.PassportStamps.Count;
        game.DoCareerChoice(Lesson, Railway, Elena);
        Assert.Equal(hours - 2, game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(money, (world.PersonalBalance(Pavel), world.Organizations[Railway].Cash, world.Transactions.Count));
        Assert.Equal(stamps, world.PassportStamps.Count);
        Assert.Contains(CharacterSkill.Logistics, world.Characters[Elena].Skills);
        var commitment = Assert.Single(world.Career!.Commitments, c => c.Kind == Lesson);
        Assert.Equal(away.Id.Value, commitment.Subject);
        Assert.Equal(Elena, commitment.Counterpart);
        Assert.NotNull(game.PersonalCommitmentText(commitment.RecordId, Pavel));
        Assert.Null(game.PersonalCommitmentText(commitment.RecordId, Elena));
        Assert.Empty(world.History.Single(h => h.Id == commitment.RecordId).RestrictedTo!);
        var story = Assert.Single(world.History, h => h.Type == PersonalCareer.StoryHistory);
        Assert.Equal(Railway, Assert.Single(story.RestrictedTo!));
        var original = world.MatchdayPlans.Single(p => p.FixtureId == away.Id);
        var recent = world.MatchdayPlans.Single(p => p.FixtureId == shared.Id);
        Assert.Equal(new[] { Pavel.Value, Elena.Value, Railway.Value, away.Id.Value, original.Id.Value,
            original.Outcome!.HistoryId.Value, recent.Id.Value, recent.Outcome!.HistoryId.Value }, story.RelatedEntityIds);
        Assert.Equal(new[] { Pavel, Elena }, world.Memories.Where(m => m.HistoricalEventId == story.Id).Select(m => m.CharacterId));
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Empty(Stories(game));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(Lesson, Railway, Elena));
    }

    [Fact]
    public void A_veteran_can_choose_two_distinct_learners_and_grounds_without_retiring()
    {
        var (world, game, away, home, _) = Archive(homeVisit: true, secondPupil: true);
        game.AdvanceTo(away.Date.AddYears(5));
        Assert.Empty(Stories(game));
        game.ChangeMembershipStatus(Railway, Pavel, MembershipStatus.Veteran);
        var offers = Stories(game);
        Assert.Equal(new[] { Nikita, Elena }, offers.Select(o => o.Story!.Learner));
        Assert.Equal(new VeteranStory(Nikita, home.Id, home.Date, world.VenueOf(home).Ground, CharacterSkill.CulturalWork), offers[0].Story);
        Assert.Equal(away.Id, offers[1].Story!.FixtureId);
        game.DoCareerChoice(Lesson, Railway, Nikita);
        Assert.Contains(CharacterSkill.CulturalWork, world.Characters[Nikita].Skills);
        Assert.Equal(Elena, Assert.Single(Stories(game)).Counterpart);
        game.DoCareerChoice(Lesson, Railway, Elena);
        Assert.Empty(Stories(game));
        Assert.False(world.Career!.IsRetired);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Neither_the_source_match_nor_the_pupil_can_supply_a_second_lesson(bool twoOriginals)
    {
        var (world, game, away, _, _) = Archive(homeVisit: twoOriginals, secondPupil: !twoOriginals);
        game.DoCareerChoice(CareerCommitmentKind.Retire, Railway);
        game.AdvanceTo(away.Date.AddYears(5));
        var pupil = twoOriginals ? Elena : Nikita;
        world.Characters[pupil] = world.Characters[pupil] with { Skills = [CharacterSkill.Finance] };
        var options = Stories(game);
        Assert.Equal(twoOriginals ? 1 : 2, options.Length);
        if (!twoOriginals) Assert.All(options, choice => Assert.Equal(away.Id, choice.Story!.FixtureId));
        game.DoCareerChoice(Lesson, Railway, pupil);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Empty(Stories(game));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(Lesson, Railway, Elena));
        Assert.Single(world.Career!.Commitments, c => c.Kind == Lesson);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("older")]
    [InlineData("underage")]
    [InlineData("left")]
    [InlineData("resigned")]
    [InlineData("already-skilled")]
    [InlineData("unpaid")]
    [InlineData("witness")]
    [InlineData("never-shared")]
    [InlineData("hours")]
    public void Execution_checks_the_current_evidence_before_spending_time(string change)
    {
        var (world, game, away, _, shared) = Archive();
        game.DoCareerChoice(CareerCommitmentKind.Retire, Railway);
        game.AdvanceTo(away.Date.AddYears(5));
        Assert.Single(Stories(game));
        var first = world.MatchdayPlans.FindIndex(p => p.FixtureId == away.Id);
        var last = world.MatchdayPlans.FindIndex(p => p.FixtureId == shared.Id);
        var pupil = world.Characters[Elena];
        switch (change)
        {
            case "unknown":
                for (int i = 0; i < world.Relationships.Count; i++)
                    world.Relationships[i] = world.Relationships[i] with { IsKnown = false };
                break;
            case "older": world.Characters[Elena] = pupil with { BirthDate = world.Characters[Pavel].BirthDate }; break;
            case "underage": world.Characters[Elena] = pupil with { BirthDate = world.CurrentDate.AddYears(-17) }; break;
            case "left": game.ChangeMembershipStatus(Railway, Elena, MembershipStatus.FormerMember); break;
            case "resigned": game.DoCareerChoice(CareerCommitmentKind.Resign, Railway); break;
            case "already-skilled": pupil.Skills.Add(CharacterSkill.Logistics); break;
            case "unpaid": world.MatchdayPlans[first] = world.MatchdayPlans[first] with { TransactionId = Guid.Empty }; break;
            case "witness":
                world.MatchdayPlans[first] = world.MatchdayPlans[first] with
                    { Outcome = world.MatchdayPlans[first].Outcome! with { Attendees = [Pavel, Elena] } };
                break;
            case "never-shared":
                world.MatchdayPlans[last] = world.MatchdayPlans[last] with
                    { Outcome = world.MatchdayPlans[last].Outcome! with { Attendees = [Pavel] } };
                break;
            case "hours":
                game.DoPersonalActivity(PersonalActionKind.Family);
                game.DoPersonalActivity(PersonalActionKind.Volunteer);
                Assert.NotNull(Assert.Single(Stories(game)).UnavailableReason);
                break;
        }
        var before = (world.History.Count, world.Memories.Count, game.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(Lesson, Railway, Elena));
        Assert.Equal(before, (world.History.Count, world.Memories.Count, game.PersonalFreeHours(world.CurrentDate)));
        Assert.DoesNotContain(world.Career!.Commitments, c => c.Kind == Lesson);
    }
}
