using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class StandHandoverTests
{
    private static CampaignSimulator Sim(WorldState world) => new(world,recurringPilotSeasons:true,boundRecurringAgenda:true,
        generateSupporterIntake:true,contextualEvents:true);

    private static void ResolveOrdinary(CampaignSimulator sim)
    {
        foreach (var e in sim.PendingPlayerEvents().Where(e => !StandHandover.Applies(e.DefinitionId)))
        {
            var choice = sim.OfferedChoices(e.Id).FirstOrDefault(c => sim.ChoiceUnavailableReason(e.Id,c.Id) == null);
            if (choice != null) sim.ResolveEvent(e.Id,choice.Id);
        }
    }

    private static void Work(WorldState world, CampaignSimulator sim, int year, bool culture, int month = 7)
    {
        var owner = world.SelectedOrganizationId!.Value;
        sim.AdvanceTo(new DateOnly(year,month,1));
        ResolveOrdinary(sim);
        if (culture)
        {
            var date = new DateOnly(year,month,3);
            sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
            sim.AdvanceTo(date);
        }
        else
        {
            var home = sim.UpcomingMatchdays(owner).First(f => f.HomeClubId == world.Organizations[owner].ClubId);
            sim.ConfirmMatchdayPlan(owner,home.Id,MatchdayPlanCatalog.HomeBanner);
            sim.AdvanceTo(home.Date);
        }
        ResolveOrdinary(sim);
    }

    private static WorldState Opening(bool culture = false, bool live = false, int at = 2072)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = live ? CampaignSimulator.ForLivePilot(world) : Sim(world);
        foreach (var year in new[] { 2026,2048,2061 }) Work(world,sim,year,culture);
        sim.AdvanceTo(new DateOnly(at,6,30));
        Assert.DoesNotContain(world.TriggeredEvents,e => StandHandover.Applies(e.DefinitionId));
        Work(world,sim,at,culture,culture && at == 2067 ? 10 : 7);
        Assert.Equal(StandHandover.Lesson,Assert.Single(sim.PendingPlayerEvents()).DefinitionId);
        return world;
    }

    private static WorldState Replay(WorldState world, bool broken = false, string? export = null)
    {
        var temp = Directory.CreateTempSubdirectory("terrace-stand-handover-");
        try
        {
            var file = Path.Combine(temp.FullName,"case.json");
            var store = new JsonCampaignStore();
            store.Save(world,file,compress:true);
            if (broken)
            {
                Assert.Throws<InvalidDataException>(() => store.Load(file));
                return world;
            }
            var restored = store.Load(file);
            var copy = Path.Combine(temp.FullName,"restored.json");
            store.Save(restored,copy,compress:true);
            Assert.Equal(File.ReadAllBytes(file),File.ReadAllBytes(copy));
            if (export != null && Environment.GetEnvironmentVariable("TERRACE_QA_HANDOVER_OUT") is { Length: > 0 } dir)
            {
                Assert.True(Path.IsPathFullyQualified(dir) && Directory.Exists(dir));
                File.Copy(file,Path.Combine(dir,export + ".json"),overwrite:false);
            }
            return restored;
        }
        finally { temp.Delete(recursive:true); }
    }

    private static TriggeredEvent Lesson(WorldState world) => Assert.Single(world.TriggeredEvents,e => e.DefinitionId == StandHandover.Lesson);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Live_late_lesson_and_vote_record_actual_skill_and_an_ordinary_bid_without_admission_or_office(bool culture)
    {
        var role = culture ? "gathering" : "home";
        var world = Replay(Opening(culture,live:true,at:2067),export:role+"-lesson");
        var sim = CampaignSimulator.ForLivePilot(world);
        var first = Lesson(world);
        var owner = first.OrganizationId;
        var mentor = first.EligibleCharacters[0];
        var guest = first.EligibleCharacters[1];
        var subject = culture ? CharacterSkill.CommunityWork : CharacterSkill.CulturalWork;
        var leader = world.Organizations[owner].LeaderId;
        var cash = world.Organizations[owner].Cash;
        Assert.DoesNotContain(subject,world.Characters[guest].Skills);
        Assert.Null(sim.ChoiceUnavailableReason(first.Id,StandHandover.Teach));
        sim.ResolveEvent(first.Id,StandHandover.Teach);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(first.Id,StandHandover.Independent));
        Assert.Contains(subject,world.Characters[guest].Skills);
        Assert.DoesNotContain(guest,world.Organizations[owner].Members.Keys);
        Assert.Equal(cash,world.Organizations[owner].Cash);
        world = Replay(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Work(world,sim,2068,culture,culture ? 3 : 7);
        world = Replay(world,export:role+"-review");
        sim = CampaignSimulator.ForLivePilot(world);
        var second = Assert.Single(sim.PendingPlayerEvents());
        Assert.Equal(StandHandover.Review,second.DefinitionId);
        Assert.Equal(first.EligibleCharacters,second.EligibleCharacters);
        var receipt = StandHandover.Activity(world,second);
        Assert.Contains(mentor,receipt.Participants);
        Assert.DoesNotContain(guest,receipt.Participants);
        sim.ResolveEvent(second.Id,StandHandover.Bid);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(second.Id,StandHandover.Bid));
        world = Replay(world);
        Assert.Equal(leader,world.Organizations[owner].LeaderId);
        Assert.Equal(MembershipStatus.Candidate,world.Organizations[owner].Members[guest]);
        var bid = Assert.Single(world.MembershipCandidacies,c => c.CharacterId == guest && c.OrganizationId == owner);
        Assert.True(bid.IsOpen);
        Assert.Null(bid.Recommendation);
        Assert.Contains(world.Relationships,r => r.From == mentor && r.To == guest && r.IsKnown
            && r.Trust >= GovernancePolicy.RecommendationTrust);
        Assert.DoesNotContain(world.PassportStamps,s => s.CharacterId == guest);
        Assert.Single(world.History,h => h.Type == StandHandover.Proposed);
        world.MembershipCandidacies.Remove(bid);
        Replay(world,broken:true);
    }

    [Fact]
    public void The_apprentice_needs_an_attended_home_trial_or_a_genuine_recommendation()
    {
        var world = Opening();
        var sim = Sim(world);
        var first = Lesson(world);
        var owner = first.OrganizationId;
        var guest = first.EligibleCharacters[1];
        sim.ResolveEvent(first.Id,StandHandover.Teach);
        Work(world,sim,2073,false);
        var review = Assert.Single(sim.PendingPlayerEvents());
        sim.ResolveEvent(review.Id,StandHandover.Bid);
        var next = sim.UpcomingMatchdays(owner).First();
        sim.AdvanceTo(next.Date);
        Assert.Throws<InvalidOperationException>(() => sim.AdmitCandidate(owner,guest));
        Assert.Contains(sim.ViewCandidacy(owner,guest).Grounds,line => line.StartsWith("Learned from ",StringComparison.Ordinal));
        var home = sim.UpcomingMatchdays(owner).First(f => f.HomeClubId == world.Organizations[owner].ClubId);
        sim.ConfirmMatchdayPlan(owner,home.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(home.Date);
        sim.AdmitCandidate(owner,guest);
        var held = Replay(world);
        var bid = Assert.Single(held.MembershipCandidacies,c => c.CharacterId == guest);
        Assert.Equal(AdmissionRoute.TrialMatchday,bid.AdmittedBy);
        var record = Assert.Single(held.History,h => h.Id == bid.ResolutionHistoryId);
        Assert.Contains(home.Id.Value,record.RelatedEntityIds);
        var i = held.History.IndexOf(record);
        held.History[i] = record with { RelatedEntityIds = record.RelatedEntityIds.Take(3).Append(next.Id.Value).ToArray() };
        Replay(held,broken:true);
    }

    [Fact]
    public void A_guest_can_join_another_group_before_the_council_meets_again()
    {
        var world = Opening(live:true);
        var sim = CampaignSimulator.ForLivePilot(world);
        var invitation = Lesson(world);
        var guest = invitation.EligibleCharacters[1];
        sim.ResolveEvent(invitation.Id,StandHandover.Teach);
        Work(world,sim,2073,false);
        Assert.Contains(world.Organizations.Values,g => g.Id != invitation.OrganizationId
            && g.Members.TryGetValue(guest,out var status) && WorldState.IsCurrentMember(status));
        Assert.DoesNotContain(world.TriggeredEvents,e => e.DefinitionId == StandHandover.Review);
        sim.AdvanceTo(new DateOnly(2074,1,1));
        Assert.Single(Replay(world).History,h => h.Type == StandHandover.Lapsed);
    }

    [Theory]
    [InlineData(StandHandover.Independent)]
    [InlineData(StandHandover.Decline)]
    [InlineData(null)]
    public void Teaching_only_decline_and_expiry_cannot_create_a_later_membership_review(string? answer)
    {
        var world = Opening();
        var sim = Sim(world);
        var first = Lesson(world);
        sim.AdvanceTo(first.TriggeredOn.AddDays(StandHandover.Window - 1));
        Assert.Null(sim.ChoiceUnavailableReason(first.Id,StandHandover.Teach));
        if (answer != null) sim.ResolveEvent(first.Id,answer);
        sim.AdvanceTo(first.TriggeredOn.AddDays(StandHandover.Window));
        Assert.NotNull(sim.ChoiceUnavailableReason(first.Id,StandHandover.Teach));
        Work(world,sim,2073,false);
        world = Replay(world);
        Assert.Equal(answer,Lesson(world).SelectedChoiceId);
        Assert.DoesNotContain(world.TriggeredEvents,e => e.DefinitionId == StandHandover.Review);
        Assert.Equal(answer == StandHandover.Independent,world.Characters[first.EligibleCharacters[1]].Skills.Contains(CharacterSkill.CulturalWork));
    }

    [Fact]
    public void A_different_activity_cannot_replace_the_followup_or_reopen_the_window()
    {
        var world = Opening();
        var sim = Sim(world);
        sim.ResolveEvent(Lesson(world).Id,StandHandover.Teach);
        Work(world,sim,2073,true);
        Work(world,sim,2074,false);
        Assert.DoesNotContain(world.TriggeredEvents,e => e.DefinitionId == StandHandover.Review);
        var end = Assert.Single(world.History,h => h.Type == StandHandover.Lapsed);
        Assert.Equal(new DateOnly(2074,1,1),end.Date);
        Replay(world);
        world.History.Remove(end);
        Replay(world,broken:true);
    }

    [Fact]
    public void A_stale_or_foreign_invitation_cannot_teach_or_sponsor_the_guest()
    {
        var world = Opening();
        var sim = Sim(world);
        var first = Lesson(world);
        var guest = first.EligibleCharacters[1];
        world.SelectOrganization(world.Organizations.Keys.First(id => id != first.OrganizationId));
        Assert.Empty(sim.OfferedChoices(first.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(first.Id,StandHandover.Teach));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(Lesson(world).ResolvedOn);
        world.SelectOrganization(first.OrganizationId);
        sim.NominateCandidate(first.OrganizationId,guest);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(first.Id,StandHandover.Teach));
        sim.ResolveEvent(first.Id,StandHandover.Decline);
        Replay(world);
        Assert.DoesNotContain(world.History,h => h.Type == StandHandover.Taught);
    }

    [Fact]
    public void Pending_handover_rejects_downgrade_duplicate_offer_altered_terms_and_fake_early_expiry()
    {
        var world = Opening();
        var offer = Lesson(world);
        var directory = Directory.CreateTempSubdirectory("terrace-handover-guard-");
        try
        {
            var file = Path.Combine(directory.FullName,"case.json");
            var store = new JsonCampaignStore();
            store.Save(world,file);
            var original = File.ReadAllText(file);
            var raw = JsonNode.Parse(original)!.AsObject();
            Assert.True(raw["FormatVersion"]!.GetValue<int>() >= 73);
            void Reject(Action<JsonObject> tamper)
            {
                var state = JsonNode.Parse(original)!.AsObject();
                tamper(state);
                File.WriteAllText(file,state.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(file));
            }
            JsonNode Vote(JsonObject state) => state["TriggeredEvents"]!.AsArray()
                .Single(e => e!["DefinitionId"]!.GetValue<string>() == StandHandover.Lesson.Value)!;
            Reject(state => state["FormatVersion"] = 65);
            Reject(state => state["TriggeredEvents"]!.AsArray().Add(Vote(state).DeepClone()));
            Reject(state => state["EventDefinitions"]!.AsArray()
                .Single(d => d!["Id"]!.GetValue<string>() == StandHandover.Lesson.Value)!["Choices"]![0]!["Label"] = "Automatic office");
            Reject(state => Vote(state)["ResolvedOn"] = offer.TriggeredOn.ToString("yyyy-MM-dd"));
            Reject(state => Vote(state)["SelectedChoiceId"] = StandHandover.Teach);
        }
        finally { directory.Delete(recursive:true); }
    }

    [Fact]
    public void A_tampered_pair_private_provenance_or_overdue_review_must_fail_load()
    {
        var world = Opening();
        var first = Lesson(world);
        var index = world.TriggeredEvents.IndexOf(first);
        world.TriggeredEvents[index] = first with { EligibleCharacters = first.EligibleCharacters.Reverse().ToArray() };
        Replay(world,broken:true);
        world.TriggeredEvents[index] = first;
        var source = world.History.FindIndex(h => h.Id == first.TriggeringHistoryId);
        var proof = world.History[source];
        world.History[source] = proof with { RestrictedTo = null };
        Replay(world,broken:true);
        world.History[source] = proof;
        var sim = Sim(world);
        sim.ResolveEvent(first.Id,StandHandover.Teach);
        Work(world,sim,2073,false);
        var review = Assert.Single(world.TriggeredEvents,e => e.DefinitionId == StandHandover.Review);
        sim.AdvanceTo(review.TriggeredOn.AddDays(StandHandover.Window));
        var expired = Assert.Single(world.History,h => h.Type == "EventSuperseded" && h.RelatedEntityIds.Contains(review.Id.Value));
        Replay(world);
        world.History.Remove(expired);
        world.TriggeredEvents[world.TriggeredEvents.FindIndex(e => e.Id == review.Id)] = review;
        Replay(world,broken:true);
    }
}
