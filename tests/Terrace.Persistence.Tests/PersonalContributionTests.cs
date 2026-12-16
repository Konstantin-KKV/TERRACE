using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PersonalContributionTests
{
    private static readonly CharacterId Editor = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly OrganizationId Group = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    private static WorldState Reload(WorldState world)
    {
        var path = Path.Join(Path.GetTempPath(), $"terrace-contribution-{Guid.NewGuid():N}.json");
        var store = new JsonCampaignStore();
        try { store.Save(world,path,compress:true); return store.Load(path); }
        finally { File.Delete(path); }
    }

    private static WorldState EditorialStart(int issues, bool meet)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(Group);
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2027,6,1));
        game.BeginPersonalCareer(Editor);
        for (int i=0; i<issues; i++)
        {
            game.EditPersonalIssue(Group, "A day at the station " + i, "The last train.", 20);
            game.AdvanceTo(world.CurrentDate.AddDays(7));
        }
        game.AdvanceTo(new DateOnly(2027,7,10));
        Assert.Empty(game.PersonalContributions(Group));
        var home = game.UpcomingPersonalFixtures().First(f => f.HomeClubId == world.Organizations[Group].ClubId);
        game.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        game.AdvanceTo(home.Date);
        if (meet)
        {
            var guest = Assert.Single(game.PersonalProgressionChoices(Group),c => c.Outreach != null);
            game.DoCareerChoice(guest.Kind,Group,guest.Counterpart);
        }
        game.AdvanceTo(home.Date.AddDays(1));
        return Reload(world);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Earlier_meeting_distinguishes_a_request_from_volunteering_for_a_real_editor(bool meet)
    {
        var world = EditorialStart(3,meet);
        var game = CampaignSimulator.ForLivePilot(world);
        var records = world.History.Count;
        var transactions = world.Transactions.Count;
        var before = game.PersonalFreeHours(world.CurrentDate);
        var option = Assert.Single(game.PersonalContributions(Group));
        Assert.Null(option.Block);
        Assert.Equal(ContributionKind.Edition,option.Source.Kind);
        Assert.Equal(meet,option.Requested);
        Assert.Equal(option,Assert.Single(game.PersonalContributions(Group)));
        Assert.Throws<InvalidOperationException>(() => game.CompleteContribution(Group,option with { Requested = !meet }));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Contribute,Group,option.Guest));
        Assert.Equal(records,world.History.Count);
        Assert.Equal(before,game.PersonalFreeHours(world.CurrentDate));

        game.CompleteContribution(Group,option);
        Assert.Equal(before-2,game.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => game.CompleteContribution(Group,option));
        world = Reload(world);
        game = CampaignSimulator.ForLivePilot(world);
        var lesson = world.Career!.Commitments.Last();
        Assert.Equal(option.Source.Evidence.Value,lesson.Subject);
        Assert.Equal(4,world.Career.Recognition(world).Teaching);
        Assert.Equal(transactions,world.Transactions.Count);
        Assert.Equal(records+2,world.History.Count);
        Assert.DoesNotContain(option.Guest,world.Organizations[Group].Members.Keys);
        Assert.Contains(CharacterSkill.CulturalWork,world.Characters[option.Guest].Skills);
        Assert.Null(game.PersonalCommitmentText(lesson.RecordId,option.Guest));
        Assert.NotNull(game.PersonalCommitmentText(lesson.RecordId,Editor));
        Assert.Empty(game.PersonalContributions(Group));
        Assert.Throws<InvalidOperationException>(() => game.CompleteContribution(Group,option));
        var receipt = world.History[^2];
        Assert.Equal(meet ? PersonalCareer.ContributionRequest : PersonalCareer.ContributionProposal,receipt.Type);
        Assert.Equal(2,world.Memories.Count(m => m.HistoricalEventId == receipt.Id));
        game.AdvanceTo(world.CurrentDate.AddYears(1));
        Assert.Equal(option.Guest,Reload(world).Career!.Commitments.Last().Counterpart);
    }

    [Fact]
    public void Insufficient_experience_and_lost_trust_do_not_mint_lesson_credit()
    {
        var early = EditorialStart(2,true);
        Assert.Empty(CampaignSimulator.ForLivePilot(early).PersonalContributions(Group));
        var world = EditorialStart(3,true);
        var game = CampaignSimulator.ForLivePilot(world);
        var old = Assert.Single(game.PersonalContributions(Group));
        var at = world.Relationships.FindIndex(r => r.From == old.Guest && r.To == Editor);
        world.Relationships[at] = world.Relationships[at] with { Trust = -1 };
        var blocked = Assert.Single(game.PersonalContributions(Group));
        Assert.Equal(ContributionBlock.Trust,blocked.Block);
        var total = world.History.Count;
        Assert.Throws<InvalidOperationException>(() => game.CompleteContribution(Group,old));
        Assert.Throws<InvalidOperationException>(() => game.CompleteContribution(Group,blocked));
        Assert.Equal(total,world.History.Count);
        Assert.Equal(0,world.Career!.Recognition(world).Teaching);
    }

    [Fact]
    public void Private_receipt_checks_both_memories_contact_and_evidence_on_reload()
    {
        var world = EditorialStart(3,true);
        var game = CampaignSimulator.ForLivePilot(world);
        game.CompleteContribution(Group,Assert.Single(game.PersonalContributions(Group)));
        var receipt = world.History[^2];
        world.History[^2] = receipt with { RestrictedTo = null };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.History[^2] = receipt with { Type = PersonalCareer.ContributionProposal };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.History[^2] = receipt with { RelatedEntityIds = receipt.RelatedEntityIds.Reverse().ToArray() };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.History[^2] = receipt;
        var lesson = world.Career!.Commitments[^1];
        world.Career.Commitments[^1] = lesson with { Hours = 1 };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.Career.Commitments[^1] = lesson;
        world.Memories[^1] = world.Memories[^1] with { IsKnown = false };
        Assert.Throws<InvalidDataException>(() => Reload(world));
    }

    [Fact]
    public void A_travel_project_preserves_the_two_meeting_sponsorship_route_without_shortcutting_it()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(Group);
        var game = CampaignSimulator.ForLivePilot(world);
        var host = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000003"));
        game.BeginPersonalCareer(host);
        var club = world.Organizations[Group].ClubId;
        foreach (var f in game.UpcomingPersonalFixtures().Where(f => f.AwayClubId == club).Take(3).ToArray())
        {
            // Book before the autonomous chair takes a decision on the eve of travel.
            game.ArrangePersonalGroupTravel(Group,f.Id,MatchdayPlanCatalog.AwayRail);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        game.AdvanceTo(new DateOnly(2027,7,10));
        var home = game.UpcomingPersonalFixtures().Where(f => f.HomeClubId == club).Take(2).ToArray();
        game.BookPersonalTrip(home[0].Id,PersonalTravel.HomeTicket);
        game.AdvanceTo(home[0].Date.AddDays(1));
        var project = Assert.Single(game.PersonalContributions(Group));
        var guest = project.Guest;
        Assert.False(project.Requested);
        game.CompleteContribution(Group,project);
        Assert.False(game.HasTaughtNewcomer(Group,guest));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.VouchForTrainee,Group,guest));
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,Group,guest);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Mentor,Group,guest));
        game.BookPersonalTrip(home[1].Id,PersonalTravel.HomeTicket);
        game.AdvanceTo(home[1].Date);
        game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,Group,guest);
        game.AdvanceTo(home[1].Date.AddDays(1));
        game.DoCareerChoice(CareerCommitmentKind.Mentor,Group,guest);
        world = Reload(world);
        game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.True(game.HasTaughtNewcomer(Group,guest));
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.Mentor,Group,guest));
        game.DoCareerChoice(CareerCommitmentKind.VouchForTrainee,Group,guest);
        Assert.Equal(MembershipStatus.Candidate,Reload(world).Organizations[Group].Members[guest]);
    }
}
