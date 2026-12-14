using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PersonalCandidacyTests
{
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));

    private static WorldState Council(int pavelTrust)
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(Railway);
        world.Organizations[Railway].Members[Elena] = MembershipStatus.Organizer;
        world.Relationships.Add(new Relationship(Pavel, Elena, pavelTrust, pavelTrust, true));
        world.Relationships.Add(new Relationship(Elena, Pavel, 100, 100, true));
        CampaignSimulator.ForLivePilot(world).BeginPersonalCareer(Elena);
        return world;
    }

    private static CareerChoice Bid(CampaignSimulator game) =>
        Assert.Single(game.PersonalProgressionChoices(Railway), c => c.Kind == CareerCommitmentKind.StandForOffice);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_deadlock_cannot_repeat_after_the_cooldown_even_if_the_forecast_favoured_the_challenger(bool known)
    {
        var world = Council(100);
        var game = CampaignSimulator.ForLivePilot(world);
        // As in the long campaign, each organizer backs the other. The challenger's
        // workshop service gives her vote for the incumbent the stronger tie-break.
        // Hide her preference to test the case where the public forecast predicted a win.
        var index = world.Relationships.FindIndex(r => r.From == Elena && r.To == Pavel);
        world.Relationships[index] = world.Relationships[index] with { IsKnown = known };
        for (int i = 0; i < 2; i++)
        {
            game.DoCareerChoice(CareerCommitmentKind.HelpGroup, Railway);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        Assert.Null(Bid(game).UnavailableReason);
        game.DoCareerChoice(CareerCommitmentKind.StandForOffice, Railway);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var vote = Assert.Single(world.LeadershipDecisions).Outcome!;
        Assert.Equal(Pavel, vote.LeaderId);
        Assert.Single(vote.Ballots, b => b.ChoiceId == Elena);
        Assert.Single(vote.Ballots, b => b.ChoiceId == Pavel);
        var forecast = Assert.Single(world.History, h => h.Type == (known ? "CareerChallengeForecast" : "CareerChallengeFavoured"));
        Assert.Equal(Railway, Assert.Single(forecast.RestrictedTo!));
        Assert.Contains("reopened", Bid(game).UnavailableReason);
        game.AdvanceTo(world.CurrentDate.AddDays(GovernancePolicy.ReviewCooldownDays));
        for (int i = 0; i < 4; i++)
        {
            game = CampaignSimulator.ForLivePilot(world);
            Assert.Contains("last challenge lost", Bid(game).UnavailableReason);
            int before = world.History.Count;
            Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.StandForOffice, Railway));
            Assert.Equal(before, world.History.Count);
            Assert.Single(world.LeadershipDecisions);
            game.AdvanceTo(world.CurrentDate.AddDays(42));
        }
        var newcomer = world.Characters.Values.First(c => c.ClubAffinity == world.Organizations[Railway].ClubId
            && world.Organizations.Values.All(o => !o.Members.ContainsKey(c.Id)));
        world.Organizations[Railway].Members[newcomer.Id] = MembershipStatus.Organizer;
        Assert.Null(Bid(game).UnavailableReason);
    }

    [Fact]
    public void A_public_gain_can_reopen_a_bid_but_a_hidden_change_alone_cannot()
    {
        var world = Council(-100);
        var game = CampaignSimulator.ForLivePilot(world);
        game.DoCareerChoice(CareerCommitmentKind.StandForOffice, Railway);
        game.AdvanceTo(world.CurrentDate.AddDays(1 + GovernancePolicy.ReviewCooldownDays));
        Assert.Equal(Pavel, world.Organizations[Railway].LeaderId);
        var index = world.Relationships.FindIndex(r => r.From == Pavel && r.To == Elena);
        world.Relationships[index] = new Relationship(Pavel, Elena, 100, 100, false);
        Assert.Contains("last challenge lost", Bid(game).UnavailableReason);
        world.Relationships[index] = world.Relationships[index] with { IsKnown = true };
        Assert.Null(Bid(game).UnavailableReason);
        game.DoCareerChoice(CareerCommitmentKind.StandForOffice, Railway);
        Assert.Equal(2, world.LeadershipDecisions.Count);
    }
}
