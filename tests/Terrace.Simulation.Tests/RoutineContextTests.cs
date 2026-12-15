using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class RoutineContextTests
{
    [Fact]
    public void Quarterly_followup_closes_unchanged_accounts_and_a_new_member_reopens_the_question()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations.Keys.Single(id => id != world.SelectedOrganizationId);
        var game = new CampaignSimulator(world, contextualEvents:true);
        var key = new EventDefinitionId("dues-review");
        TriggeredEvent[] Reviews() => world.TriggeredEvents.Where(e => e.OrganizationId == group && e.DefinitionId == key).ToArray();
        game.AdvanceTo(new DateOnly(2026, 10, 31));
        var pair = Assert.Single(Reviews()).EligibleCharacters;
        world.Relationships.RemoveAll(r => r.From == pair[0] && r.To == pair[1]);
        world.Relationships.Add(new Relationship(pair[0],pair[1],-20,5,true));
        game.AdvanceTo(new DateOnly(2027, 5, 1));
        Assert.Equal(new[]{"keep-transparent","record-only"},Reviews().Select(e => e.SelectedChoiceId));
        Assert.Equal(10,world.Transactions.Count(t => t.Category == "Membership dues" && t.Destination == group.Value.ToString()));
        var org = world.Organizations[group];
        var id = new CharacterId(Guid.Parse("aa111111-0000-0000-0000-000000000001"));
        world.Characters.Add(id, new Character(id,"New witness",new DateOnly(2001,4,7),org.ClubId));
        org.Members.Add(id, MembershipStatus.RegularMember);
        game.AdvanceTo(new DateOnly(2027,6,1));
        Assert.Equal(3,Reviews().Length);
        Assert.Contains(id,Reviews()[2].EligibleCharacters);
    }
}
