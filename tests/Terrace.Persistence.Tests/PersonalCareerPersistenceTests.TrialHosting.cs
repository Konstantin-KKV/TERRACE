using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void ResolveTrialAgenda(WorldState world, CampaignSimulator sim)
    {
        foreach (var ev in sim.PendingPlayerEvents())
        {
            var choice = world.EventDefinitions[ev.DefinitionId].Choices
                .FirstOrDefault(c => sim.ChoiceUnavailableReason(ev.Id, c.Id) == null);
            if (choice != null) sim.ResolveEvent(ev.Id, choice.Id);
        }
    }

    private static void TrialBooking(WorldState world, CampaignSimulator sim, OrganizationId owner, Fixture fixture)
    {
        sim.AdvanceTo(fixture.Date.AddDays(-1));
        ResolveTrialAgenda(world,sim);
        var best = sim.PreviewMatchdayOptions(owner, fixture.Id).Where(q => q.UnavailableReason == null)
            .OrderByDescending(q => q.ProjectedAttendance).ThenBy(q => q.Option.Cost).FirstOrDefault();
        if (best != null) sim.ConfirmMatchdayPlan(owner, fixture.Id, best.Option.Id);
        sim.AdvanceTo(fixture.Date);
        ResolveTrialAgenda(world,sim);
    }

    [Fact]
    public void TrialHost_the_named_sponsor_can_help_after_a_different_member_declines()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var aida = world.Organizations[owner].Members.Keys.Single(k => k != Mikhail);
        foreach (var p in sim.RecruitmentProspects(owner).Where(p => p.Id != Nikita).Take(4))
            sim.RecruitMember(owner,p.Id);
        sim.NominateCandidate(owner,Nikita);
        var options = sim.ViewCandidacy(owner,Nikita).Recommenders;
        Assert.True(options.Count > 4);
        MotionSlot(world, "sponsors");
        Assert.False(sim.SeekRecommendation(owner,Nikita,Mikhail));
        Assert.Throws<InvalidOperationException>(() => sim.SeekRecommendation(owner,Nikita,Mikhail));
        Assert.True(sim.SeekRecommendation(owner,Nikita,aida));
        sim.AdmitCandidate(owner,Nikita);
        var bid = ReopenMotion(world).MembershipCandidacies.Single(b => b.OrganizationId == owner);
        Assert.Equal(AdmissionRoute.Recommendation,bid.AdmittedBy);
        Assert.Equal(Mikhail,Assert.Single(bid.Refusals).MemberId);
        Assert.Equal(aida,bid.Recommendation!.RecommenderId);
    }

    [Fact]
    public void TrialHost_one_real_home_visit_accepts_only_one_bid_and_never_uses_an_unbooked_fixture()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2027,7,1));
        ResolveTrialAgenda(world,sim);
        var applicants = sim.RecruitmentProspects(owner).Take(2).Select(p => p.Id).ToArray();
        Assert.Equal(2,applicants.Length);
        foreach (var person in applicants) sim.NominateCandidate(owner, person);
        var games = sim.UpcomingMatchdays(owner).Where(f => f.HomeClubId == world.Organizations[owner].ClubId).ToArray();
        sim.AdvanceTo(games[0].Date);
        Assert.All(applicants, person => Assert.NotNull(sim.AdmissionUnavailableReason(owner,person)));
        MotionSlot(world, "unbooked");
        TrialBooking(world,sim,owner,games[1]);
        Assert.All(applicants, person => Assert.Null(sim.AdmissionUnavailableReason(owner,person)));
        MotionSlot(world, "two-bids");
        sim.AdmitCandidate(owner, applicants[0]);
        Assert.Throws<InvalidOperationException>(() => sim.AdmitCandidate(owner, applicants[1]));
        world = ReopenMotion(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.NotNull(sim.AdmissionUnavailableReason(owner,applicants[1]));
        TrialBooking(world,sim,owner,games[2]);
        sim.AdmitCandidate(owner, applicants[1]);
        var paid = ReopenMotion(world).History.Where(h=>h.Type=="CandidateAdmitted" &&
            h.RelatedEntityIds.ElementAt(1)==owner.Value).ToArray();
        Assert.Equal(games.Skip(1).Take(2).Select(f=>f.Id.Value), paid.Select(h=>h.RelatedEntityIds.ElementAt(3)));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(17)]
    [InlineData(2026)]
    public void TrialHost_repeat_shortages_require_real_return_visits_without_blocking_a_waiver(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var team = world.Organizations[owner];
        WorldState? held = null;
        while(world.CurrentDate.Year < 2060)
        {
            ResolveTrialAgenda(world,sim);
            foreach (var person in sim.RecruitmentProspects(owner))
                if (sim.NominationUnavailableReason(owner,person.Id) == null) sim.NominateCandidate(owner,person.Id);
            var year = world.CurrentDate.Year;
            foreach (var game in sim.UpcomingMatchdays(owner).ToArray())
            {
                TrialBooking(world,sim,owner,game);
                foreach(var pending in sim.PendingCandidates(owner))
                {
                    var bid = sim.OpenCandidacy(owner,pending.Id)!;
                    var duty = sim.HostingDuty(bid);
                    if (duty is { Waiting: > 0 } && game.HomeClubId == team.ClubId &&
                        sim.MatchdayPlanFor(owner,game.Id)?.Outcome?.Attendance > 0)
                    {
                        Assert.NotNull(sim.AdmissionUnavailableReason(owner,pending.Id));
                        if (held == null && sim.WaiverUnavailableReason(owner,pending.Id) == null)
                        {
                            held = ReopenMotion(world);
                            var branch = CampaignSimulator.ForLivePilot(held);
                            if (seed == 99) MotionSlot(held, "claims");
                            var confidence = held.Organizations[owner].LeadershipConfidence;
                            branch.WaiveAdmissionRule(owner,pending.Id);
                            branch.AdmitCandidate(owner,pending.Id);
                            Assert.True(held.Organizations[owner].LeadershipConfidence < confidence);
                            Assert.Equal(AdmissionRoute.Waiver, ReopenMotion(held).MembershipCandidacies.Single(b=>b.Id==bid.Id).AdmittedBy);
                        }
                    }
                    if(sim.AdmissionUnavailableReason(owner,pending.Id) != null) continue;
                    bool witnessed = held != null && duty is { Claims.Length: > 0, Waiting: 0 };
                    if (witnessed && seed==99) MotionSlot(world, "returned");
                    sim.AdmitCandidate(owner,pending.Id);
                    if(!witnessed) continue;
                    var loaded = ReopenMotion(world);
                    var entry = loaded.History.Single(e => e.Type == "CandidateAdmitted" && e.RelatedEntityIds.First() == bid.Id.Value);
                    Assert.Equal(6+duty!.Claims.Length*4,entry.RelatedEntityIds.Count);
                    Console.WriteLine($"HOST {seed} {year} {duty.Claims.Length} supported before {entry.Date:yyyy-MM-dd}");
                    if(seed != 99) return;
                    JsonNode Ids(JsonNode root) => root["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==entry.Id.Value)!["RelatedEntityIds"]!;
                    foreach (Action<JsonNode> edit in new Action<JsonNode>[] {
                        j=>j["FormatVersion"]=250, j=>Ids(j)[3]=Guid.Empty,
                        j=>Ids(j)[7]=Ids(j)[8]!.DeepClone(), j=>Ids(j)[9]=Ids(j)[4]!.DeepClone()
                    }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,edit,251));
                    return;
                }
            }
            sim.AdvanceTo(new DateOnly(year+1,7,1));
        }
        Assert.Fail("No blocked trial followed by an admission with repeat claims.");
    }
}
