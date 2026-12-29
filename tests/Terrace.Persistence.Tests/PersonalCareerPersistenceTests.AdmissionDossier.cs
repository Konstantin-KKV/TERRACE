using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Admission_dossier_warns_only_for_a_distinct_sponsor_and_retains_the_original_decision(bool leaderSigns)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.Organizations[owner];
        var sponsor = leaderSigns ? Mikhail : group.Members.Keys.Single(k => k != Mikhail);
        sim.SetRelationship(new SetRelationshipCommand(sponsor, Nikita, 80, 50, true));
        sim.NominateCandidate(owner,Nikita);
        Assert.Null(sim.ViewCandidacy(owner,Nikita).SponsorAffectedByRefusal);
        Assert.True(sim.SeekRecommendation(owner,Nikita,sponsor));
        var view = sim.ViewCandidacy(owner,Nikita);
        Assert.Equal(leaderSigns ? (CharacterId?)null : sponsor, view.SponsorAffectedByRefusal);
        MotionSlot(world,leaderSigns ? "chair-signed" : "member-signed");
        int Trust(WorldState state) => state.Relationships.SingleOrDefault(r => r.From == sponsor && r.To == Mikhail)?.Trust ?? 0;
        var trust = Trust(world);
        sim.DeclineCandidate(owner,Nikita);
        Assert.Throws<InvalidOperationException>(() => sim.DeclineCandidate(owner,Nikita));
        var restored = ReopenMotion(world);
        var application = restored.MembershipCandidacies.Single(b => b.OrganizationId == owner);
        Assert.Equal(CandidacyStatus.Declined, application.Status);
        Assert.Equal(trust + (leaderSigns ? 0 : GovernancePolicy.DeclinedSponsorTrustShift), Trust(restored));
        var record = restored.History.Single(h => h.Id == application.ResolutionHistoryId);
        Assert.Contains(owner, record.RestrictedTo!);
        Assert.Equal(world.Characters[sponsor].Name, AdmissionReceipt.Read(record.Type,record.Description)!.Member);
        if (!leaderSigns)
        {
            foreach (var prospect in sim.RecruitmentProspects(owner)) sim.RecruitMember(owner,prospect.Id);
            Assert.Empty(sim.PendingCandidates(owner));
            Assert.Empty(sim.RecruitmentProspects(owner));
            MotionSlot(ReopenMotion(world), "no-bids");
        }
    }

    [Fact]
    public void Admission_dossier_preserves_public_ties_and_exact_sponsor_rules_across_a_large_roll()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[owner];
        var sim = CampaignSimulator.ForLivePilot(world);
        for (var i = 3; i <= 200; i++)
        {
            var id = new CharacterId(Guid.Parse($"34000000-0000-0000-0000-{i:000000000000}"));
            world.Characters.Add(id, new Character(id, $"Member {i:000} Peters", new DateOnly(1998,1,1), group.ClubId)
                { Provenance = DataProvenance.Fictional });
            group.Members.Add(id, MembershipStatus.RegularMember);
            if (i <= 42 || i == 200)
                world.Relationships.Add(new Relationship(id, Nikita, i == 200 ? 73 : 25, 0, i != 3));
        }
        sim.NominateCandidate(owner, Nikita);
        world = ReopenMotion(world);
        sim = CampaignSimulator.ForLivePilot(world);
        MotionSlot(world, "large-roll");
        var profile = sim.ViewCandidacy(owner, Nikita);
        Assert.Equal(200, profile.Recommenders.Count);
        Assert.DoesNotContain(profile.Grounds, line => line.Contains("Member 003"));
        Assert.Contains(profile.Grounds, line => line.Contains("Member 200"));
        Assert.Equal(40, profile.Grounds.Count(line => line.StartsWith("Known tie: Member ")));
        Assert.Contains("no known tie", profile.Recommenders.Single(x => x.Name == "Member 003 Peters").KnownTie);
        foreach (var option in profile.Recommenders)
            Assert.Equal(sim.RecommendationUnavailableReason(owner, Nikita, option.MemberId), option.UnavailableReason);
        if (Environment.GetEnvironmentVariable("TERRACE_QA_VOICE_OUT") is { Length: >0 } folder)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            for (var pass=0; pass<20; pass++) sim.ViewCandidacy(owner, Nikita);
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            timer.Stop();
            using var log = new StreamWriter(File.Open(Path.Combine(folder,"profile.txt"), FileMode.CreateNew, FileAccess.Write));
            log.WriteLine($"20 reads {timer.Elapsed.TotalMilliseconds:F3} ms {bytes} B");
        }
        Assert.False(sim.SeekRecommendation(owner, Nikita, Mikhail));
        profile = sim.ViewCandidacy(owner, Nikita);
        Assert.NotNull(profile.Recommenders.Single(r => r.MemberId == Mikhail).UnavailableReason);
        Assert.True(sim.SeekRecommendation(owner, Nikita, profile.Recommenders.Last().MemberId));
        Assert.All(sim.ViewCandidacy(owner, Nikita).Recommenders, r => Assert.NotNull(r.UnavailableReason));
        sim.AdmitCandidate(owner, Nikita);
        var restored = ReopenMotion(world);
        var bid = restored.MembershipCandidacies.Single(b => b.OrganizationId == owner);
        Assert.Equal(AdmissionRoute.Recommendation, bid.AdmittedBy);
        Assert.Equal(profile.Recommenders.Last().MemberId, bid.Recommendation!.RecommenderId);
    }
}
