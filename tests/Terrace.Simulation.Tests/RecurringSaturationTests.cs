using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class RecurringSaturationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Settled_routine_questions_return_only_if_a_choice_can_change_something(bool changedBond, bool changedTerms)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.Organizations.Keys.Single(id => id != world.SelectedOrganizationId);
        var dues = new EventDefinitionId("dues-review");
        sim.AdvanceTo(new DateOnly(2026, 8, 1));
        var prior = Assert.Single(world.TriggeredEvents.Where(e => e.OrganizationId == group && e.DefinitionId == dues));
        Assert.NotNull(prior.ResolvedOn);
        var a = prior.EligibleCharacters[0];
        var b = prior.EligibleCharacters[1];
        void Set(CharacterId from, CharacterId to, int trust)
        {
            var tie = new Relationship(from, to, trust, 100, true);
            int i = world.Relationships.FindIndex(r => r.From == from && r.To == to);
            if (i < 0) world.Relationships.Add(tie);
            else world.Relationships[i] = tie;
        }
        Set(a,b,100);
        Set(b,a,100);
        sim.AdvanceTo(new DateOnly(2026, 10, 31));
        if (changedBond) Set(b,a,70);
        if (changedTerms) world.EventDefinitions[dues] = world.EventDefinitions[dues] with
        {
            Choices = [new EventChoice("challenge", "Challenge a payment",
                [new EventEffect(EventEffectKind.RelationshipChange,-1)])]
        };
        var income = world.Transactions.Count(t => t.Category == "Membership dues");
        sim.AdvanceTo(new DateOnly(2026, 11, 1));
        Assert.Equal(income + 2, world.Transactions.Count(t => t.Category == "Membership dues"));
        Assert.Equal(changedBond || changedTerms ? 2 : 1,
            world.TriggeredEvents.Count(e => e.OrganizationId == group && e.DefinitionId == dues));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_new_voice_has_to_share_the_stand_and_is_invited_only_once(bool funded)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        group.Members[world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id] = MembershipStatus.ActiveMember;
        world.SelectOrganization(world.Organizations.Keys.Single(id => id != group.Id));
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2026, 8, 2));
        var reflection = new EventDefinitionId("fixture-reflection");
        var first = world.TriggeredEvents.First(e => e.OrganizationId == group.Id && e.DefinitionId == reflection);
        var original = first.EligibleCharacters.Take(2).ToArray();
        Assert.Equal(2, original.Length);
        var newcomer = world.Characters.Values.Single(c => c.Name == "Nikita Lebedev").Id;
        var active = world.Organizations[group.Id];
        active.Members[newcomer] = MembershipStatus.ActiveMember;
        world.Organizations[group.Id] = active with { Cash = funded ? 900m : 0m };
        world.Relationships.RemoveAll(r => original.Contains(r.From) && original.Contains(r.To));
        world.Relationships.Add(new Relationship(original[0], original[1], 100, 100, true));
        world.Relationships.Add(new Relationship(original[1], original[0], 100, 100, true));
        game.AdvanceTo(new DateOnly(2026, 9, 30));
        var offers = world.TriggeredEvents.Where(e => e.OrganizationId == group.Id && e.DefinitionId == reflection
            && e.EligibleCharacters.Contains(newcomer)).ToArray();
        if (!funded)
        {
            Assert.Empty(offers);
            return;
        }
        var offer = Assert.Single(offers);
        Assert.Equal(2, offer.EligibleCharacters.Count);
        var source = world.History.Single(e => e.Id == offer.TriggeringHistoryId);
        var plan = game.MatchdayPlanFor(group.Id, new FixtureId(source.RelatedEntityIds.First()));
        Assert.True(plan!.Cost > 0);
        Assert.All(offer.EligibleCharacters, id => Assert.Contains(id, plan.Outcome!.Attendees));
    }
}
