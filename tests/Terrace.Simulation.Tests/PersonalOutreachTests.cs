using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PersonalOutreachTests
{
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));

    private static (WorldState World, CampaignSimulator Game, CharacterId Guest, Fixture[] Matches) Pilot(CharacterId host)
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(Railway);
        var game = CampaignSimulator.ForLivePilot(world);
        var initial = world.Characters.Keys.ToHashSet();
        game.AdvanceTo(new DateOnly(2027, 7, 10));
        game.BeginPersonalCareer(host);
        var club = world.Organizations[Railway].ClubId;
        var guest = Assert.Single(world.Characters.Values, c => !initial.Contains(c.Id) && c.ClubAffinity == club);
        var home = world.Fixtures.Where(f => f.HomeClubId == club && f.Date > world.CurrentDate).OrderBy(f => f.Date).Take(2).ToArray();
        Assert.Equal(2, home.Length);
        return (world, game, guest.Id, home);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_separate_home_visits_and_a_later_lesson_pass_on_a_skill_without_enrolling_anyone(bool veteran)
    {
        var (world, game, guest, home) = Pilot(Pavel);
        if (veteran) game.DoCareerChoice(CareerCommitmentKind.Retire, Railway);
        foreach (var f in home) game.BookPersonalTrip(f.Id, PersonalTravel.HomeTicket);
        Assert.DoesNotContain(game.PersonalProgressionChoices(Railway), c => c.Outreach != null);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, Railway, guest));
        game.AdvanceTo(home[0].Date);
        var first = Assert.Single(game.PersonalProgressionChoices(Railway), c => c.Outreach != null);
        Assert.Equal(guest, first.Counterpart);
        Assert.Null(first.UnavailableReason);
        Assert.DoesNotContain(world.Relationships, r => r.From == Pavel && r.To == guest);
        var free = game.PersonalFreeHours(world.CurrentDate);
        game.DoCareerChoice(first.Kind, Railway, guest);
        Assert.Equal(free - 2, game.PersonalFreeHours(world.CurrentDate));
        game.AdvanceTo(home[0].Date.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, Railway, guest));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Mentor, Railway, guest));
        game.AdvanceTo(home[1].Date);
        game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, Railway, guest);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Mentor, Railway, guest));
        Assert.False(game.HasTaughtNewcomer(Railway, guest));
        Assert.Contains(world.Relationships, r => r.From == Pavel && r.To == guest && r.IsKnown
            && r.Trust >= GovernancePolicy.RecommendationTrust);
        game.AdvanceTo(home[1].Date.AddDays(1));
        var lesson = Assert.Single(game.PersonalProgressionChoices(Railway), c => c.Outreach != null);
        Assert.Null(lesson.UnavailableReason);
        Assert.Equal(CareerCommitmentKind.Mentor, lesson.Kind);
        game.DoCareerChoice(lesson.Kind, Railway, guest);
        Assert.True(game.HasTaughtNewcomer(Railway, guest));
        Assert.Contains(CharacterSkill.Logistics, world.Characters[guest].Skills);
        Assert.Contains(CharacterSkill.Mentorship, world.Characters[Pavel].Skills);
        Assert.Contains(game.RecruitmentProspects(Railway), c => c.Id == guest);
        Assert.DoesNotContain(world.PassportStamps, s => s.CharacterId == guest);
        Assert.Null(game.OpenCandidacy(Railway, guest));
        game.AdvanceTo(home[1].Date.AddDays(2));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Mentor, Railway, guest));
    }

    [Fact]
    public void Taking_part_in_a_completed_community_event_can_open_a_meeting_without_an_attendance_stamp()
    {
        var (world, game, guest, _) = Pilot(Pavel);
        game.SetPersonalMode(false);
        var eventDay = world.CurrentDate.AddDays(4);
        game.ScheduleCommunityEvent(Railway, CommunityEventKind.Culture, CommunityEventScale.Local, eventDay, null);
        game.SetPersonalMode(true);
        Assert.DoesNotContain(game.PersonalProgressionChoices(Railway), c => c.Outreach != null);
        game.AdvanceTo(eventDay);
        var invitation = Assert.Single(game.PersonalProgressionChoices(Railway), c => c.Outreach != null);
        Assert.Equal(guest, invitation.Counterpart);
        Assert.Equal(eventDay, invitation.Outreach!.Occasion);
        Assert.DoesNotContain(world.PassportStamps, s => s.CharacterId == guest || s.CharacterId == Pavel);
        game.DoCareerChoice(invitation.Kind, Railway, guest);
    }

    [Fact]
    public void An_untrained_active_member_can_make_contacts_but_cannot_teach_or_bypass_the_window()
    {
        var (world, game, guest, home) = Pilot(Elena);
        foreach (var f in home)
        {
            game.BookPersonalTrip(f.Id, PersonalTravel.HomeTicket);
            game.AdvanceTo(f.Date);
            game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, Railway, guest);
        }
        game.AdvanceTo(home[1].Date.AddDays(1));
        Assert.NotNull(Assert.Single(game.PersonalProgressionChoices(Railway), c => c.Outreach != null).UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Mentor, Railway, guest));
        Assert.Empty(world.Characters[guest].Skills);
        game.AdvanceTo(home[1].Date.AddDays(22));
        Assert.DoesNotContain(game.PersonalProgressionChoices(Railway), c => c.Outreach != null);
    }
}
