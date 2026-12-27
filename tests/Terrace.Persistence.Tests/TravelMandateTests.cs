using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class TravelMandateTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    private static WorldState Start(bool challenge = true, bool endorse = false)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var group = world.Organizations[North];
        if (challenge) world.Organizations[North] = group with { LeadershipConfidence = 30 };
        if (endorse)
        {
            var aida = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
            var incumbent = group.LeaderId!.Value;
            world.Relationships.RemoveAll(t => t.From == incumbent && t.To == aida);
            world.Relationships.Add(new Relationship(incumbent, aida, 95, 75, true));
        }
        world.SelectOrganization(Railway);
        CampaignSimulator.ForLivePilot(world).BeginPersonalCareer(world.Characters.Values.Single(c => c.Name == "Elena Sokolova").Id);
        return world;
    }

    private static WorldState Reload(WorldState world, Action<JsonObject>? change = null)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-mandate-");
        try
        {
            var slot = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, slot);
            if (change != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(slot))!.AsObject();
                change(json);
                File.WriteAllText(slot, json.ToJsonString());
            }
            return store.Load(slot);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(false, CommunityEventKind.Charity, CharacterSkill.CommunityWork, "Aida Karimova")]
    [InlineData(true, CommunityEventKind.Tournament, CharacterSkill.Strategy, "Mikhail Orlov")]
    public void Actual_shared_trip_and_completed_gathering_teach_the_new_host(bool endorsement,
        CommunityEventKind kind, CharacterSkill skill, string name)
    {
        var world = Start(endorse: endorsement);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2035, 9, 18));
        var booking = Assert.Single(world.History, h => CommunityHosting.TryPair(h, out _, out _));
        Assert.True(CommunityHosting.TryPair(booking, out var learner, out var mentor));
        var item = world.CommunityEvents.Single(e => e.SchedulingHistoryId == booking.Id);
        Assert.Equal(kind, item.Kind);
        Assert.Null(item.Outcome);
        Assert.Equal(name, world.Characters[mentor].Name);
        Assert.DoesNotContain(skill, world.Characters[learner].Skills);
        var visit = world.MatchdayPlans.Single(t => t.Outcome?.HistoryId.Value == booking.RelatedEntityIds.ElementAt(6));
        Assert.Equal(MatchdayVenue.Away, visit.Venue);
        Assert.Contains(learner, visit.Outcome!.Attendees);
        Assert.Contains(mentor, visit.Outcome.Attendees);
        var missed = Reload(world);
        missed.Organizations[North].Members[learner] = MembershipStatus.InactiveMember;
        CampaignSimulator.ForLivePilot(missed).AdvanceTo(item.EventDate);
        Assert.DoesNotContain(skill, missed.Characters[learner].Skills);
        Assert.DoesNotContain(missed.History, h => h.Type == CommunityHosting.Learned);
        Assert.Single(missed.Transactions, t => t.Id == item.TransactionId && t.Amount == -item.Cost);

        Assert.Throws<InvalidDataException>(() => Reload(world, data =>
            data["History"]!.AsArray().Single(h => h!["Id"]!.GetValue<Guid>() == booking.Id.Value)!
                ["RelatedEntityIds"]![6] = Guid.NewGuid()));
        var resumed = Reload(world);
        var sim = CampaignSimulator.ForLivePilot(resumed);
        sim.AdvanceTo(item.EventDate.AddDays(1));
        var learned = Assert.Single(resumed.History, h => h.Type == CommunityHosting.Learned);
        Assert.True(sim.IsHistoryVisibleTo(learned, North));
        Assert.False(sim.IsHistoryVisibleTo(learned, Railway));
        Assert.Contains(skill, Reload(resumed).Characters[learner].Skills);
        Assert.Single(resumed.Transactions, t => t.Id == item.TransactionId && t.Amount == -item.Cost);
        Assert.Throws<InvalidDataException>(() => Reload(resumed, data =>
            data["History"]!.AsArray().Single(h => h!["Type"]!.ToString() == CommunityHosting.Learned)!
                ["RelatedEntityIds"]![4] = mentor.Value));
    }

    [Theory]
    [InlineData(false, "Mikhail Orlov", LeadershipOutcomeKind.Retained)]
    [InlineData(true, "Aida Karimova", LeadershipOutcomeKind.Succession)]
    public void The_electorate_selects_the_host_and_the_pledge_survives_reload(bool endorsement, string leader, LeadershipOutcomeKind kind)
    {
        var world = Start(endorse: endorsement);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2028, 7, 1));
        var receipt = Assert.Single(world.History, h => h.Type == TravelMandate.Renewal);
        Assert.True(sim.IsHistoryVisibleTo(receipt, North));
        Assert.False(sim.IsHistoryVisibleTo(receipt, Railway));
        var vote = Assert.Single(world.LeadershipDecisions).Outcome!;
        Assert.Equal(kind, vote.Kind);
        Assert.Equal(leader, world.Characters[vote.LeaderId].Name);
        Assert.Equal(3, vote.Ballots.Count);
        Assert.Equal(endorsement ? 3 : 1, vote.Ballots.Count(b => b.ChoiceId == vote.LeaderId));
        Assert.Equal(TraditionProject.Reserve, Assert.Single(world.TriggeredEvents, e => e.DefinitionId == TraditionProject.Key).SelectedChoiceId);
        var resume = Reload(world);
        var end = new DateOnly(2029, 10, 1);
        CampaignSimulator.ForLivePilot(resume).AdvanceTo(end);
        sim.AdvanceTo(end);
        var kept = Assert.Single(resume.History, h => h.Type == TravelMandate.Kept);
        Assert.Equal(receipt.Id.Value, kept.RelatedEntityIds.ElementAt(1));
        var trip = Assert.Single(resume.MatchdayPlans, p => p.Outcome?.HistoryId.Value == kept.RelatedEntityIds.Last());
        Assert.True(TravelMandate.Covers(trip, North, receipt.Date));
        Assert.Equal(3, trip.Outcome!.Attendance);
        Assert.Single(resume.Transactions, t => t.Id == trip.TransactionId && t.Amount == -trip.Cost);
        Assert.DoesNotContain(resume.MembershipCandidacies, b => b.OrganizationId == North
            && b.NominatedOn > receipt.Date && b.NominatedOn <= trip.Outcome!.ResolvedOn && b.NominatedByNpc);
        Assert.Equal(endorsement, resume.CommunityEvents.Any(e => e.OrganizationId == North && e.Kind == CommunityEventKind.Charity
            && e.Outcome?.Result == CommunityEventResult.Completed && resume.History.Single(h => h.Id == e.SchedulingHistoryId)
                .RelatedEntityIds.Contains(kept.Id.Value)));
        Assert.Equal(world.History.Select(x => x.Id), resume.History.Select(x => x.Id));
        Assert.Equal(world.Organizations[North].Cash, Reload(resume).Organizations[North].Cash);
    }

    [Fact]
    public void Two_new_departures_call_a_vote_without_reusing_a_prior_grievance()
    {
        var w = Start(challenge: false);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2036, 7, 1));
        var replay = Reload(w);
        var votes = replay.History.Where(h => h.Type == TravelMandate.Exits).ToArray();
        var vote = Assert.Single(votes);
        var evidence = vote.RelatedEntityIds.Skip(5).ToArray();
        Assert.Equal(2, evidence.Distinct().Count());
        Assert.All(evidence, id => Assert.Single(w.History, h => h.Id.Value == id && h.Type == "NpcAwayMemberLeft"));
        Assert.Empty(w.History.Where(h => h.Type == TravelMandate.Renewal));
        Assert.Throws<InvalidDataException>(() => Reload(w, data =>
        {
            var row = data["History"]!.AsArray().Single(h => h!["Type"]!.ToString() == TravelMandate.Exits)!;
            row["RelatedEntityIds"]![6] = row["RelatedEntityIds"]![5]!.DeepClone();
        }));
    }

    [Fact]
    public void A_controlled_club_cannot_get_an_automatic_mandate()
    {
        var world = Start();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2027, 9, 17));
        sim.SetPersonalMode(false);
        world.SelectOrganization(North);
        sim.AdvanceTo(new DateOnly(2027, 9, 19));
        Assert.DoesNotContain(world.History, h => h.Type is TravelMandate.Renewal or TravelMandate.Exits);
        Assert.Empty(world.LeadershipDecisions);
    }

    [Fact]
    public void Taking_control_before_the_next_season_close_preserves_the_existing_pledge()
    {
        var world = Start();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2028, 9, 17));
        sim.SetPersonalMode(false);
        world.SelectOrganization(North);
        sim.AdvanceTo(new DateOnly(2028, 9, 18));
        var continued = Reload(world);
        CampaignSimulator.ForLivePilot(continued).AdvanceTo(new DateOnly(2028, 9, 20));
        var receipt = Assert.Single(continued.History, h => h.Type == TravelMandate.Kept);
        Assert.Single(continued.LeadershipDecisions);
        Assert.Single(continued.MatchdayPlans, p => p.Outcome?.HistoryId.Value == receipt.RelatedEntityIds.Last());
    }

    [Fact]
    public void A_paid_booking_alone_cannot_deliver_the_pledge()
    {
        var world = Start();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2028, 7, 23));
        var booking = Assert.Single(world.MatchdayPlans, p => p.OrganizationId == North && p.Outcome == null && p.Cancellation == null);
        Assert.False(TravelMandate.Covers(booking, North, new DateOnly(2027, 9, 18)));
        Assert.DoesNotContain(world.History, h => h.Type == TravelMandate.Kept);
        var resumed = Reload(world);
        var live = CampaignSimulator.ForLivePilot(resumed);
        live.SetPersonalMode(false);
        var dates = resumed.Fixtures.Where(f => f.AwayClubId == resumed.Organizations[North].ClubId
            && f.Date > resumed.CurrentDate && f.Date.Year == 2028).OrderBy(f => f.Date).ToArray();
        int withdrawn = 0;
        foreach (var fixture in dates)
        {
            live.AdvanceTo(fixture.Date.AddDays(-1));
            if (live.MatchdayPlanFor(North, fixture.Id) == null) continue;
            resumed.SelectOrganization(North);
            live.CancelAwayTravel(North, fixture.Id);
            resumed.SelectOrganization(Railway);
            withdrawn++;
        }
        live.AdvanceTo(new DateOnly(2028, 9, 18));
        Assert.True(withdrawn > 0);
        Assert.DoesNotContain(resumed.History, h => h.Type == TravelMandate.Kept);
        Assert.Single(Reload(resumed).History, h => h.Type == TravelMandate.Missed);
    }

    [Fact]
    public void A_manufactured_losing_majority_is_rejected_even_when_the_officeholder_has_one_vote()
    {
        var world = Start(endorse: true);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2028, 7, 1));
        Assert.Throws<InvalidDataException>(() => Reload(world, data =>
        {
            var d = data["LeadershipDecisions"]![0]!;
            var votes = d["Outcome"]!["Ballots"]!.AsArray();
            foreach (var vote in votes.Take(2)) vote!["ChoiceId"] = d["IncumbentAtOpening"]!.DeepClone();
        }));
    }

    [Fact]
    public void A_paid_rota_limits_new_organizer_posts_and_keeps_real_seat_offers()
    {
        var world = Start(challenge: false);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2046, 7, 1));
        var roster = world.Organizations[North].Members;
        Assert.Contains(MembershipStatus.ActiveMember, roster.Values);
        var largest = world.MatchdayPlans.Where(p => p.OrganizationId == North).Max(p => p.Outcome?.Attendance ?? 0);
        var places = MatchdayPlanCatalog.PilotOptions.Single(o => o.Id == MatchdayPlanCatalog.AwayCharter).Capacity!.Value;
        Assert.InRange(roster.Values.Count(x => x == MembershipStatus.Organizer), 1, 1 + (largest + places - 1) / places);
        var kept = world.History.First(h => h.Type == TravelMandate.Kept);
        Assert.Contains(world.History, h => h.Type == CampaignSimulator.NpcSeatGiven && h.Date > kept.Date);
        Assert.Contains(world.History, h => h.Type == "NpcAwaySeatShortage" && h.Date > kept.Date);
        Assert.DoesNotContain(world.History, h => h.Type == "NpcAwayMemberLeft" && h.Date > kept.Date);
    }

    [Theory]
    [InlineData("fare")]
    [InlineData("duplicate")]
    [InlineData("missing")]
    [InlineData("receipt")]
    public void Delivered_trip_requires_a_matching_debit_and_distinct_real_passengers(string change)
    {
        var world = Start();
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2028, 10, 1));
        var visit = world.History.Single(e => e.Type == TravelMandate.Kept).RelatedEntityIds.ElementAt(4);
        Assert.Throws<InvalidDataException>(() => Reload(world, data =>
        {
            var plan = data["MatchdayPlans"]!.AsArray().Single(p =>
                p!["Outcome"]?["HistoryId"]?.GetValue<Guid>() == visit)!;
            var passengers = plan["Outcome"]!["AttendeeIds"]!.AsArray();
            switch (change)
            {
                case "fare": plan["Cost"] = plan["Cost"]!.GetValue<decimal>() + 1m; break;
                case "duplicate": passengers[1] = passengers[0]!.DeepClone(); break;
                case "missing": passengers[0] = Guid.NewGuid(); break;
                case "receipt": plan["ConfirmationHistoryId"] = Guid.NewGuid(); break;
            }
        }));
    }

    [Fact]
    public void Private_mandates_reject_changed_winners_forged_delivery_and_publication()
    {
        var world = Start();
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2028, 10, 1));
        JsonNode Entry(JsonObject data, string type) => data["History"]!.AsArray().Single(e => e!["Type"]!.ToString() == type)!;
        Assert.Throws<InvalidDataException>(() => Reload(world, data => Entry(data,TravelMandate.Kept)["RestrictedTo"] = null));
        Assert.Throws<InvalidDataException>(() => Reload(world, data => Entry(data,TravelMandate.Kept)["RelatedEntityIds"]![4] = Guid.NewGuid()));
        Assert.Throws<InvalidDataException>(() => Reload(world, data => Entry(data,TravelMandate.Renewal)["RelatedEntityIds"]![4] = Guid.NewGuid()));
        Assert.Throws<InvalidDataException>(() => Reload(world, data =>
            data["History"]!.AsArray().Add(Entry(data,TravelMandate.Renewal).DeepClone())));
    }
}
