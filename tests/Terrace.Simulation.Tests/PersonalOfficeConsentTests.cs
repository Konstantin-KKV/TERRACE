using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PersonalOfficeConsentTests
{
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));

    private static (WorldState World, CampaignSimulator Game) RailwayCareer()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        world.SelectOrganization(Railway);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Elena);
        return (world, game);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Incumbents_65th_birthday_cannot_draft_a_passive_member(bool anotherSuccessor)
    {
        var (world, game) = RailwayCareer();
        // Bring the same birthday as the 2060 passive checkpoint forward.
        var birthday = world.CurrentDate.AddDays(1);
        world.Characters[Pavel] = world.Characters[Pavel] with { BirthDate = birthday.AddYears(-65) };
        if (anotherSuccessor) game.RecruitMember(Railway, Nikita);
        Assert.True(game.IsEligibleLeader(Railway, Elena));
        game.AdvanceTo(birthday.AddDays(3));
        var crisis = Assert.Single(world.TriggeredEvents, e => e.OrganizationId == Railway && e.DefinitionId.Value == "leadership-crisis");
        Assert.Equal(anotherSuccessor ? "elect-successor" : "renew-confidence", crisis.SelectedChoiceId);
        Assert.Equal(anotherSuccessor ? Nikita : Pavel, world.Organizations[Railway].LeaderId);
        Assert.Equal(MembershipStatus.ActiveMember, world.Organizations[Railway].Members[Elena]);
        Assert.Empty(world.Career!.Commitments);
        Assert.DoesNotContain(world.History, h => h.Type == "LeadershipSuccession" && h.RelatedEntityIds.Contains(Elena.Value));
    }

    [Fact]
    public void A_vacancy_waits_until_the_only_eligible_supporter_actually_stands()
    {
        var (world, game) = RailwayCareer();
        game.ChangeMembershipStatus(Railway, Elena, MembershipStatus.Organizer);
        game.ChangeMembershipStatus(Railway, Pavel, MembershipStatus.FormerMember);
        game.AdvanceTo(world.CurrentDate.AddDays(3));
        Assert.Null(world.Organizations[Railway].LeaderId);
        Assert.DoesNotContain(world.TriggeredEvents, e => e.OrganizationId == Railway && e.DefinitionId.Value == "leadership-crisis");
        game.DoCareerChoice(CareerCommitmentKind.StandForOffice, Railway);
        var decision = game.OpenLeadershipDecision(Railway)!;
        var resumed = CampaignSimulator.ForLivePilot(world);
        resumed.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(Elena, world.Organizations[Railway].LeaderId);
        Assert.Equal(Elena, world.LeadershipDecisions.Single(d => d.Id == decision.Id).Outcome!.LeaderId);
    }

    [Fact]
    public void Organization_mode_can_still_choose_the_supporter_and_personal_mode_retains_the_office()
    {
        var (world, game) = RailwayCareer();
        game.SetPersonalMode(false);
        game.SetLeadershipConfidence(Railway, 10);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var crisis = Assert.Single(world.TriggeredEvents, e => e.OrganizationId == Railway && e.DefinitionId.Value == "leadership-crisis");
        Assert.Null(crisis.ResolvedOn);
        Assert.Null(game.ChoiceUnavailableReason(crisis.Id, "elect-successor"));
        game.ResolveEvent(crisis.Id, "elect-successor");
        game.SetPersonalMode(true);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(Elena, world.Organizations[Railway].LeaderId);
    }

    [Fact]
    public void A_lost_candidacy_is_not_a_standing_offer_to_take_over_in_a_later_crisis()
    {
        var (world, game) = RailwayCareer();
        game.ChangeMembershipStatus(Railway, Elena, MembershipStatus.Organizer);
        world.Relationships.Add(new Relationship(Pavel, Elena, -100, -100, true));
        world.Relationships.Add(new Relationship(Elena, Pavel, 100, 100, true));
        game.DoCareerChoice(CareerCommitmentKind.StandForOffice, Railway);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(Pavel, Assert.Single(world.LeadershipDecisions).Outcome!.LeaderId);
        game.SetLeadershipConfidence(Railway, 10);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(Pavel, world.Organizations[Railway].LeaderId);
        Assert.Contains(world.TriggeredEvents, e => e.OrganizationId == Railway && e.SelectedChoiceId == "renew-confidence");
    }

    [Fact]
    public void A_faction_can_choose_another_challenger_without_drafting_its_personal_spokesperson()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var north = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var mikhail = world.Organizations[north].LeaderId!.Value;
        var aida = world.Organizations[north].Members.Keys.Single(id => id != mikhail);
        var sofia = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006"));
        foreach (var (member, sponsor) in new[] { (Nikita, aida), (sofia, mikhail) })
        {
            game.NominateCandidate(north, member);
            Assert.True(game.SeekRecommendation(north, member, sponsor));
            game.AdmitCandidate(north, member);
        }
        game.RaisePolicyQuestion(north, GovernancePolicy.ClubFundedMaterials);
        game.Execute(new ConsultMembersCommand(north));
        game.BeginPersonalCareer(aida);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var challenge = Assert.Single(world.LeadershipDecisions, d => d.OrganizationId == north);
        Assert.Equal(LeadershipDecisionCause.Challenge, challenge.Cause);
        Assert.NotNull(challenge.ChallengerId);
        Assert.NotEqual(aida, challenge.ChallengerId);
        Assert.NotEqual(aida, challenge.Outcome!.LeaderId);
    }

    [Fact]
    public void An_unrelated_pending_review_keeps_the_personal_vote_without_nominating_its_owner()
    {
        var (world, game) = RailwayCareer();
        game.SetPersonalMode(false);
        game.ChangeMembershipStatus(Railway, Elena, MembershipStatus.Organizer);
        game.RecruitMember(Railway, Nikita);
        game.CallLeadershipReview(Railway);
        game.SetPersonalMode(true);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var vote = Assert.Single(world.LeadershipDecisions, d => d.OrganizationId == Railway).Outcome!;
        Assert.Contains(vote.Ballots, b => b.VoterId == Elena);
        Assert.DoesNotContain(vote.Ballots, b => b.ChoiceId == Elena);
        Assert.NotEqual(Elena, vote.LeaderId);
    }
}
