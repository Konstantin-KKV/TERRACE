using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Group, Fixture Home) AdmissionMeeting(
        bool doors, bool book, bool early = false)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var home = sim.UpcomingMatchdays(group).First();
        if (early) sim.NominateCandidate(group, Nikita);
        var members = world.Organizations[group].Members.Keys.Where(k => k != Nikita).ToArray();
        foreach (var member in members)
        {
            world.CharacterBeliefs.RemoveAll(b => b.CharacterId == member && b.Dimension == BeliefDimension.Traditionalism);
            world.CharacterBeliefs.Add(new(member, BeliefDimension.Traditionalism, doors ? -70 : 70, true));
        }
        sim.SetRelationship(new(members.Single(m => m != Mikhail), Mikhail, 64, 10, true));
        sim.RaisePolicyQuestion(group, GovernancePolicy.OpenTerraceAdmission);
        sim.CallLeadershipReview(group);
        var rule = doors ? PolicyPosition.For : PolicyPosition.Against;
        Assert.True(sim.NegotiateLeadership(group, new(Mikhail, rule, null)));
        Assert.Equal(rule, sim.AdmissionAt(group)!.Rule);
        if (book) sim.ConfirmMatchdayPlan(group, home.Id, MatchdayPlanCatalog.HomeBanner);
        return (CivicSave(world), group, home);
    }

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, true, true)]
    public void Admission_article_binds_new_applications_in_minute_order(bool doors, bool book, bool early, bool eligible)
    {
        var (world, group, home) = AdmissionMeeting(doors, book, early);
        var play = CampaignSimulator.ForLivePilot(world);
        if (!early) play.NominateCandidate(group, Nikita);
        Assert.Equal(early, play.OpenCandidacy(group, Nikita)!.Article == null);
        Assert.NotNull(play.AdmissionUnavailableReason(group, Nikita));
        play.AdvanceTo(home.Date);
        var restored = CivicSave(world);
        var sim = CampaignSimulator.ForLivePilot(restored);
        var view = sim.ViewCandidacy(group, Nikita);
        Assert.Equal(doors || early, view.Routes.Any(r => r.Route == AdmissionRoute.TrialMatchday));
        Assert.Equal(eligible, view.AdmitUnavailableReason == null);
        SavePriorities(restored, early ? "prior" : doors ? book ? "open" : "absent" : "word");
        if (!eligible)
        {
            Assert.Throws<InvalidOperationException>(() => sim.AdmitCandidate(group, Nikita));
            sim.WaiveAdmissionRule(group, Nikita);
        }
        sim.AdmitCandidate(group, Nikita);
        var outcome = CivicSave(restored).MembershipCandidacies.Single(b => b.CharacterId == Nikita);
        Assert.Equal(eligible ? AdmissionRoute.TrialMatchday : AdmissionRoute.Waiver, outcome.AdmittedBy);
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, false)]
    public void Admission_article_last_day_needs_both_stamps(bool doors, bool groupTicket, bool own, bool pass, bool noFunds = false)
    {
        var (world, group, home) = AdmissionMeeting(doors, groupTicket);
        var sim = CampaignSimulator.ForLivePilot(world);
        // Under personal control the other group can still buy its own banner.
        if (noFunds) sim.Spend(group, world.Organizations[group].Cash, "Earlier commitments");
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(home.Date.AddDays(-7));
        if (own) sim.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        sim.DoCareerChoice(CareerCommitmentKind.Apply, group);
        sim.AdvanceTo(home.Date.AddDays(-1));
        var pending = CivicSave(world);
        Assert.True(pending.MembershipCandidacies.Single(b => b.CharacterId == Nikita).IsOpen);
        SavePriorities(pending, !groupTicket ? noFunds ? "private-poor" : "private-auto"
            : !doors ? "private-word" : own ? "private-both" : "private-home");
        CampaignSimulator.ForLivePilot(pending).AdvanceTo(home.Date);
        Assert.Equal(!noFunds, pending.MatchdayPlans.Any(p => p.OrganizationId == group && p.FixtureId == home.Id &&
            p.Cost > 0 && p.Outcome is { Attendees.Count: > 0 }));
        var result = CivicSave(pending).MembershipCandidacies.Single(b => b.CharacterId == Nikita);
        Assert.Equal(pass ? CandidacyStatus.Admitted : CandidacyStatus.Declined, result.Status);
        Assert.Equal(pass ? AdmissionRoute.TrialMatchday : null, result.AdmittedBy);
    }

    [Fact]
    public void Admission_article_one_paid_home_cannot_admit_two_bids()
    {
        var (world, group, home) = AdmissionMeeting(true, true);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.NominateCandidate(group, Nikita);
        sim.NominateCandidate(group, CampaignFactory.PilotVeraId);
        sim.AdvanceTo(home.Date);
        Assert.Null(sim.AdmissionUnavailableReason(group, CampaignFactory.PilotVeraId));
        sim.AdmitCandidate(group, Nikita);
        var second = CampaignSimulator.ForLivePilot(CivicSave(world));
        Assert.NotNull(second.AdmissionUnavailableReason(group, CampaignFactory.PilotVeraId));
        Assert.Throws<InvalidOperationException>(() => second.AdmitCandidate(group, CampaignFactory.PilotVeraId));
    }

    [Fact]
    public void Admission_article_later_career_preserves_prior_group_trial()
    {
        var (world, group, home) = AdmissionMeeting(true, true);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.NominateCandidate(group, Nikita);
        sim.AdvanceTo(home.Date);
        sim.AdmitCandidate(group, Nikita);
        sim.BeginPersonalCareer(Nikita);
        var restored = CivicSave(world);
        var bid = restored.MembershipCandidacies.Single(b => b.CharacterId == Nikita);
        Assert.False(bid.AppliedInPerson(restored.Career));
        Assert.Equal(AdmissionRoute.TrialMatchday, bid.AdmittedBy);
    }

    [Fact]
    public void Admission_article_signed_sponsorship_and_tampered_motion()
    {
        var (world, group, _) = AdmissionMeeting(false, false);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.NominateCandidate(group, Nikita);
        var sponsor = world.Organizations[group].Members.Keys.Single(k => k != Mikhail && k != Nikita);
        sim.SetRelationship(new(sponsor, Nikita, 80, 10, true));
        Assert.True(sim.SeekRecommendation(group, Nikita, sponsor));
        sim.AdmitCandidate(group, Nikita);
        Assert.Equal(AdmissionRoute.Recommendation, Assert.Single(CivicSave(world).MembershipCandidacies).AdmittedBy);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress:false);
            var original = File.ReadAllText(path);
            foreach (var fault in new[] { "vote", "source", "format", "omission", "signer", "sponsor" })
            {
                var json = JsonNode.Parse(original)!;
                Assert.Equal(266, json["FormatVersion"]!.GetValue<int>());
                var bid = json["MembershipCandidacies"]![0]!;
                switch (fault)
                {
                    case "vote": bid["Article"]!["Rule"] = (int)PolicyPosition.For; break;
                    case "source": bid["Article"]!["Motion"]!["Value"] = bid["NominationHistoryId"]!.DeepClone(); break;
                    case "format": json["FormatVersion"] = 265; break;
                    case "omission": bid["Article"] = null; break;
                    case "signer": bid["Recommendation"]!["CharacterId"] = Mikhail.Value; break;
                    default: bid["Recommendation"] = null; break;
                }
                File.WriteAllText(path, json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
