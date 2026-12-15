using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class ArchiveCustodyTests
{
    // Jump between two actual, paid community gatherings. No intermediate
    // events, meetings, collectible records or skill changes are injected.
    private static WorldState Pair(int years = 25, bool novice = true)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        void Meet()
        {
            var next = world.CurrentDate.AddDays(2);
            sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,next,null);
            sim.AdvanceTo(next);
        }
        Meet();
        world.AdvanceDate(world.CurrentDate.AddYears(years));
        if (novice)
        {
            var learner = new CharacterId(Guid.Parse("31100000-0000-0000-0000-000000000033"));
            world.Characters[learner] = new(learner,"Archive trainee",world.CurrentDate.AddYears(-20),world.Organizations[group].ClubId);
            world.Organizations[group].Members[learner] = MembershipStatus.RegularMember;
        }
        Meet();
        return world;
    }

    private static TriggeredEvent Offer(WorldState w) => Assert.Single(w.TriggeredEvents,e => e.DefinitionId == ArchiveCustody.Key);

    private static WorldState Reload(WorldState world, Action<JsonObject>? change = null)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-custody-");
        try
        {
            var slot = Path.Combine(directory.FullName,"case.json");
            var store = new JsonCampaignStore();
            store.Save(world,slot);
            if (change != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(slot))!.AsObject();
                change(json);
                File.WriteAllText(slot,json.ToJsonString());
            }
            return store.Load(slot);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(ArchiveCustody.Copy,CharacterSkill.CulturalWork,35)]
    [InlineData(ArchiveCustody.Oral,CharacterSkill.Mentorship,0)]
    public void Real_witness_transfers_one_skill_after_three_weeks(string answer, CharacterSkill skill, int cost)
    {
        var w = Reload(Pair());
        var e = Offer(w);
        var learner = e.EligibleCharacters[1];
        var sim = CampaignSimulator.ForLivePilot(w);
        var deadline = e.TriggeredOn.AddDays(6);
        Assert.Contains(sim.DecisionJournal(),x => x.Event == e.Id && x.On == deadline);
        var before = w.Organizations[e.OrganizationId].Cash;
        sim.ResolveEvent(e.Id,answer);
        Assert.Equal(before - cost,w.Organizations[e.OrganizationId].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,answer));
        w = Reload(w);
        sim = CampaignSimulator.ForLivePilot(w);
        var day = e.TriggeredOn.AddDays(21);
        sim.AdvanceTo(day.AddDays(-1));
        Assert.DoesNotContain(skill,w.Characters[learner].Skills);
        Assert.Contains(sim.DecisionJournal(),entry => entry.Event == e.Id && entry.On == day);
        sim.AdvanceTo(day);
        Assert.Contains(sim.DecisionJournal(),entry => entry.Event == e.Id && entry.Priority == DecisionPriority.Result);
        w = Reload(w);
        Assert.Contains(skill,w.Characters[learner].Skills);
        Assert.Single(w.History,h => h.Type == ArchiveCustody.Taught);
        Assert.All(w.History.Where(h => h.RelatedEntityIds.Contains(e.Id.Value)),h => Assert.Equal([e.OrganizationId],h.RestrictedTo));
        Assert.Throws<InvalidDataException>(() => Reload(w,json => json["History"]!.AsArray()
            .Single(h => h!["Type"]!.ToString() == ArchiveCustody.Taught)!["RestrictedTo"] = null));
    }

    [Fact]
    public void Keeping_the_original_filed_is_a_decision_without_charges_or_future_lessons()
    {
        var world = Pair();
        var offer = Offer(world);
        var learner = offer.EligibleCharacters[1];
        var originals = world.Collectibles.Where(c => c.OwnerId == offer.OrganizationId).Select(c => c.Id).ToArray();
        var simulation = CampaignSimulator.ForLivePilot(world);
        simulation.AdvanceTo(offer.TriggeredOn.AddDays(6));
        simulation.ResolveEvent(offer.Id, ArchiveCustody.Leave);
        var resumed = Reload(world);
        var live = CampaignSimulator.ForLivePilot(resumed);
        Assert.Throws<InvalidOperationException>(() => live.ResolveEvent(offer.Id, ArchiveCustody.Copy));
        live.AdvanceTo(resumed.CurrentDate.AddDays(ArchiveCustody.Delay + 1));
        var end = Reload(resumed);
        Assert.Equal(ArchiveCustody.Leave, Offer(end).SelectedChoiceId);
        Assert.DoesNotContain(end.Transactions, t => t.Category == ArchiveCustody.Expense);
        Assert.DoesNotContain(end.History, h => h.Type is ArchiveCustody.Taught or ArchiveCustody.Lost);
        Assert.DoesNotContain(CharacterSkill.CulturalWork, end.Characters[learner].Skills);
        Assert.DoesNotContain(CharacterSkill.Mentorship, end.Characters[learner].Skills);
        Assert.All(originals, id => Assert.Contains(end.Collectibles, c => c.Id == id && c.OwnerId == offer.OrganizationId));
    }

    [Fact]
    public void Age_alone_is_insufficient_and_an_expired_pair_does_not_commit()
    {
        Assert.DoesNotContain(Pair(24).TriggeredEvents,e => e.DefinitionId == ArchiveCustody.Key);
        Assert.DoesNotContain(Pair(novice:false).TriggeredEvents,e => e.DefinitionId == ArchiveCustody.Key);
        var w = Pair();
        var e = Offer(w);
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(e.TriggeredOn.AddDays(7));
        Assert.Null(Offer(Reload(w)).SelectedChoiceId);
        Assert.NotNull(Offer(w).ResolvedOn);
        Assert.DoesNotContain(w.Transactions,t => t.Category == ArchiveCustody.Expense);
    }

    [Fact]
    public void Another_council_cannot_commit_and_a_departure_loses_the_copy_cost()
    {
        var w = Pair();
        var e = Offer(w);
        var sim = CampaignSimulator.ForLivePilot(w);
        w.SelectOrganization(w.Organizations.Keys.First(id => id != e.OrganizationId));
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,ArchiveCustody.Copy));
        Assert.DoesNotContain(sim.DecisionJournal(),item => item.Event == e.Id);
        w.SelectOrganization(e.OrganizationId);
        sim.ResolveEvent(e.Id,ArchiveCustody.Copy);
        sim.ChangeMembershipStatus(e.OrganizationId,e.EligibleCharacters[1],MembershipStatus.FormerMember);
        sim.AdvanceTo(e.TriggeredOn.AddDays(21));
        var after = Reload(w);
        Assert.Single(after.Transactions,t => t.Category == ArchiveCustody.Expense);
        Assert.Single(after.History,h => h.Type == ArchiveCustody.Lost);
        Assert.DoesNotContain(CharacterSkill.CulturalWork,after.Characters[e.EligibleCharacters[1]].Skills);
        Assert.Throws<InvalidDataException>(() => Reload(after,json => json["Transactions"]!.AsArray()
            .Single(t => t!["Category"]!.ToString() == ArchiveCustody.Expense)!["Amount"] = -1));
    }
}
