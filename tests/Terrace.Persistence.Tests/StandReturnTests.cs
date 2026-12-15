using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class StandReturnTests
{
    private static CampaignSimulator Live(WorldState world) => new(world, recurringPilotSeasons:true,
        boundRecurringAgenda:true, contextualEvents:true);

    private static WorldState Return(bool apart = false, bool pay = true)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        group.Members[world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id] = MembershipStatus.ActiveMember;
        var sim = Live(world);
        var first = sim.UpcomingMatchdays(group.Id).First();
        sim.ConfirmMatchdayPlan(group.Id, first.Id, MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        var reflection = sim.PendingPlayerEvents().Single(e => e.DefinitionId.Value == "fixture-reflection");
        sim.ResolveEvent(reflection.Id,apart ? "keep-distance" : "share-support");
        sim.AdvanceTo(new DateOnly(2027,7,1));
        foreach (var away in sim.UpcomingMatchdays(group.Id).Where(f => f.AwayClubId == group.ClubId))
        {
            if (pay) sim.ConfirmMatchdayPlan(group.Id,away.Id,MatchdayPlanCatalog.AwayRail);
            sim.AdvanceTo(away.Date);
            if (sim.PendingPlayerEvents().Any(e => StandReturn.Applies(e.DefinitionId))) break;
        }
        return world;
    }

    private static WorldState Reload(WorldState world, Action<JsonObject>? change = null)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-returns-");
        try
        {
            var slot = Path.Combine(directory.FullName,"campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world,slot);
            if (change != null)
            {
                var data = JsonNode.Parse(File.ReadAllText(slot))!.AsObject();
                change(data);
                File.WriteAllText(slot,data.ToJsonString());
            }
            return store.Load(slot);
        }
        finally { directory.Delete(recursive:true); }
    }

    [Fact]
    public void No_paid_visit_means_no_second_conversation()
    {
        var world = Return(pay:false);
        Assert.DoesNotContain(world.TriggeredEvents,e => StandReturn.Applies(e.DefinitionId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Training_needs_a_third_paid_visit_with_both_participants(bool book)
    {
        var world = Reload(Return());
        var sim = Live(world);
        var offer = Assert.Single(sim.PendingPlayerEvents(),e => StandReturn.Applies(e.DefinitionId));
        Assert.Equal(StandReturn.Trip,offer.DefinitionId);
        Assert.Throws<ArgumentException>(() => sim.ResolveEvent(offer.Id,StandReturn.Reconcile));
        sim.ResolveEvent(offer.Id,StandReturn.Route);
        var day = world.CurrentDate.AddDays(StandReturn.PracticeDays);
        var next = sim.UpcomingMatchdays(offer.OrganizationId).First(f => f.AwayClubId == world.Organizations[offer.OrganizationId].ClubId);
        if (book) sim.ConfirmMatchdayPlan(offer.OrganizationId,next.Id,MatchdayPlanCatalog.AwayRail);
        sim.AdvanceTo(day.AddDays(-1));
        Assert.Contains(sim.DecisionJournal(), d => d.Event == offer.Id && d.On == day);
        var resumed = Reload(world);
        var person = resumed.Characters[offer.EligibleCharacters[1]];
        Assert.DoesNotContain(CharacterSkill.Logistics,person.Skills);
        Live(resumed).AdvanceTo(day.AddDays(1));
        var outcome = Assert.Single(resumed.History,h => h.Type is StandReturn.Trained or StandReturn.Missed);
        Assert.Equal(day,outcome.Date);
        Assert.Equal(book ? StandReturn.Trained : StandReturn.Missed,outcome.Type);
        Assert.Equal(book,Reload(resumed).Characters[person.Id].Skills.Contains(CharacterSkill.Logistics));
        Assert.Throws<InvalidDataException>(() => Reload(resumed, data =>
            data["History"]!.AsArray().Single(h => h!["Id"]!.GetValue<Guid>() == outcome.Id.Value)!["Date"] = day.AddDays(-1).ToString("yyyy-MM-dd")));
    }

    [Fact]
    public void Keeping_distance_opens_a_private_repair_instead_of_a_role()
    {
        var world = Reload(Return(apart:true));
        var sim = Live(world);
        var offer = Assert.Single(sim.PendingPlayerEvents(),e => StandReturn.Applies(e.DefinitionId));
        var owner = offer.OrganizationId;
        Assert.Equal(StandReturn.Repair,offer.DefinitionId);
        var pair = offer.EligibleCharacters;
        int Trust() => world.Relationships.SingleOrDefault(r => r.From == pair[0] && r.To == pair[1])?.Trust ?? 0;
        var initial = Trust();
        world.SelectOrganization(world.Organizations.Keys.Single(id => id != owner));
        Assert.Empty(sim.OfferedChoices(offer.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(offer.Id,StandReturn.Reconcile));
        world.SelectOrganization(owner);
        Assert.DoesNotContain(sim.OfferedChoices(offer.Id), c => c.Id == StandReturn.Route);
        sim.ResolveEvent(offer.Id,StandReturn.Reconcile);
        sim.AdvanceTo(offer.TriggeredOn.AddDays(13));
        Assert.Equal(initial,Trust());
        sim.AdvanceTo(offer.TriggeredOn.AddDays(14));
        Assert.Equal(initial+5,Trust());
        Assert.Single(Reload(world).History,h => h.Type == StandReturn.Closer);
    }

    [Fact]
    public void Expiry_and_declining_create_no_artificial_assignment()
    {
        var world = Return();
        var sim = Live(world);
        var offer = Assert.Single(sim.PendingPlayerEvents(),e => StandReturn.Applies(e.DefinitionId));
        var other = Reload(world);
        Live(other).ResolveEvent(offer.Id,StandReturn.Leave);
        var deadline = offer.TriggeredOn.AddDays(StandReturn.Window);
        sim.AdvanceTo(deadline);
        Assert.Null(Reload(world).TriggeredEvents.Single(e => e.Id == offer.Id).SelectedChoiceId);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(offer.Id,StandReturn.Partners));
        foreach (var campaign in new[]{world,other})
        {
            Live(campaign).AdvanceTo(deadline.AddDays(42));
            Assert.DoesNotContain(Reload(campaign).History,h => h.Type is StandReturn.Trained or StandReturn.Closer or StandReturn.Missed);
        }
        Assert.Throws<InvalidDataException>(() => Reload(world,data =>
            data["History"]!.AsArray().Single(h => h!["Type"]!.ToString() == StandReturn.Source)!["RelatedEntityIds"]![2] = Guid.NewGuid()));
    }
}
