using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, OfficialOpportunity Reply) OfficialPressFixture()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var home = sim.UpcomingMatchdays(owner).First();
        sim.ConfirmMatchdayPlan(owner, home.Id, MatchdayPlanCatalog.HomeBanner);
        sim.PrepareChant(owner, home.Id, ChantCatalog.NorthBankPulse);
        sim.ConfirmChoreography(owner, home.Id, ChoreographyCatalog.CardStripes);
        Assert.Empty(sim.OfficialPressOpportunities(owner));
        sim.AdvanceTo(home.Date);
        var issue = sim.OfficialPressOpportunities(owner);
        var reply = issue.Single(p => p.Subject.Subject == PressSubject.Display);
        Assert.True(reply.Subject.Question);
        Assert.Equal((2,4), (reply.Subject.Participants,reply.Subject.Needed));
        Assert.Equal(PressSubject.Voices,reply.WithEvidence!.Citation!.Subject);
        return (world, sim, owner, reply);
    }

    [Fact]
    public void OfficialPress_only_current_management_can_answer_public_material_and_never_grants_power()
    {
        var (world, sim, owner, reply) = OfficialPressFixture();
        var witness = world.Organizations[owner].Members.Keys.First(c => c != reply.Signer);
        var other = world.Organizations.Keys.First(id => id != owner);
        var secret = world.History.First(e => e.RestrictedTo != null).Id;
        var source = reply.Subject.Source;
        var before = (world.IdentifierSequence,world.History.Count,world.Transactions.Count,world.Organizations[owner]);
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,witness,source));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,secret));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,source,secret));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,source,source));
        world.SelectOrganization(other);
        Assert.Empty(sim.OfficialPressOpportunities(owner));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,source));
        world.SelectOrganization(owner);
        Assert.Equal(before, (world.IdentifierSequence,world.History.Count,world.Transactions.Count,world.Organizations[owner]));
        var signed = sim.PublishOfficialStatement(owner,reply.Signer,source,reply.WithEvidence!.Citation!.Source);
        Assert.Equal(reply.WithEvidence,signed);
        Assert.Equal((1,1,1),(signed.Reach,signed.NewReaders,signed.Audience));
        Assert.Equal(witness,Assert.Single(Assert.Single(world.OfficialLetters).Delivered));
        Assert.DoesNotContain(witness.Value,world.History.Last().RelatedEntityIds);
        var publicCopy = sim.PublishedNewsItem(other,signed.Id)!;
        Assert.Equal(OfficialStatement.Reply,publicCopy.Type);
        Assert.DoesNotContain(world.Characters[witness].Name,publicCopy.Text);
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count-1,world.Transactions.Count,world.Organizations[owner]));
        Assert.Empty(sim.OfficialPressOpportunities(owner));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,source));
        sim.AdvanceTo(signed.Issued.AddDays(7));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,source));
        var second = sim.PublishOfficialStatement(owner,reply.Signer,signed.Citation!.Source);
        Assert.Equal((1,0,1),(second.Reach,second.NewReaders,second.Audience));
        sim.AdvanceTo(second.Issued.AddDays(90));
        Assert.Equal(0,sim.OfficialReadership(owner));
        Assert.NotNull(sim.PublishedNewsItem(other,signed.Id));
    }

    [Fact]
    public void OfficialPress_keeps_office_and_real_reach_through_succession_and_save()
    {
        var (world, sim, owner, reply) = OfficialPressFixture();
        var signed = sim.PublishOfficialStatement(owner,reply.Signer,reply.Subject.Source);
        var next = world.Organizations[owner].Members.Keys.First(c => c != reply.Signer && sim.IsEligibleLeader(owner,c));
        sim.SetLeader(owner,next);
        sim.AdvanceTo(signed.Issued.AddDays(7));
        var decision = sim.OfficialPressOpportunities(owner).Single(p => p.Subject.Subject == PressSubject.Succession);
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,decision.Subject.Source));
        Assert.Equal(0,decision.Basic.Reach);
        var publication = sim.PublishOfficialStatement(owner,next,decision.Subject.Source,decision.WithEvidence!.Citation!.Source);
        Assert.Equal((1,1,2),(publication.Reach,publication.NewReaders,publication.Audience));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            Assert.Equal(new[]{signed,publication},active.OfficialLetters.Select(m => m.Statement));
            Assert.Equal(2,new CampaignSimulator(active).OfficialReadership(owner));
            Assert.Equal(decision.Subject.Source,active.OfficialLetters.Last().Appointment);
        });
    }

    [Fact]
    public void OfficialPress_a_personal_career_cannot_speak_for_the_group_and_old_news_expires()
    {
        var (world, sim, owner, reply) = OfficialPressFixture();
        sim.BeginPersonalCareer(reply.Signer);
        Assert.Empty(sim.OfficialPressOpportunities(owner));
        Assert.Throws<InvalidOperationException>(() => sim.PublishOfficialStatement(owner,reply.Signer,reply.Subject.Source));
        var (other, second, group, offer) = OfficialPressFixture();
        second.AdvanceTo(other.CurrentDate.AddDays(15));
        Assert.Throws<InvalidOperationException>(() => second.PublishOfficialStatement(group,offer.Signer,offer.Subject.Source));
        Assert.Empty(world.OfficialLetters);
        Assert.Empty(other.OfficialLetters);
    }

    [Fact]
    public void OfficialPress_a_completed_community_gathering_retains_only_a_bounded_readership()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var lead = world.Organizations[owner].LeaderId!.Value;
        var next = world.Organizations[owner].Members.Keys.First(c => c != lead && sim.IsEligibleLeader(owner,c));
        sim.RecruitMember(owner,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005")));
        sim.RecruitMember(owner,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        var day = world.CurrentDate.AddDays(2);
        sim.ScheduleCommunityEvent(owner, CommunityEventKind.Culture, CommunityEventScale.Local, day, null);
        sim.AdvanceTo(day);
        var item = sim.OfficialPressOpportunities(owner).Single(p => p.Subject.Subject == PressSubject.Community);
        var report = sim.PublishOfficialStatement(owner,lead,item.Subject.Source);
        Assert.True(report.Subject.Completed);
        Assert.Equal(3,report.Reach);
        sim.SetLeader(owner,next);
        sim.AdvanceTo(day.AddDays(7));
        var decision = sim.OfficialPressOpportunities(owner).Single(p => p.Subject.Subject == PressSubject.Succession);
        var follow = sim.PublishOfficialStatement(owner,next,decision.Subject.Source);
        Assert.Equal((2,0,3),(follow.Reach,follow.NewReaders,follow.Audience));
        Assert.DoesNotContain(next,world.OfficialLetters.Last().Delivered);
        sim.AdvanceTo(day.AddDays(90));
        Assert.Equal(2,sim.OfficialReadership(owner));
        sim.AdvanceTo(day.AddDays(97));
        Assert.Equal(0,sim.OfficialReadership(owner));
    }

    [Fact]
    public void OfficialPress_cannot_rewrite_sources_bylines_deliveries_or_appointments_in_a_save()
    {
        var (world, sim, owner, reply) = OfficialPressFixture();
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.DoesNotContain("OfficialLetters",File.ReadAllText(path));
            Assert.Empty(store.Load(path).OfficialLetters);
            sim.PublishOfficialStatement(owner,reply.Signer,reply.Subject.Source,reply.WithEvidence!.Citation!.Source);
            store.Save(world,path);
            var bytes = File.ReadAllText(path);
            Assert.Single(store.Load(path).OfficialLetters);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var data = JsonNode.Parse(bytes)!;
                change(data,data["OfficialLetters"]![0]!);
                File.WriteAllText(path,data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((_,m) => m["Statement"]!["Reach"] = 200);
            Reject((_,m) => m["Statement"]!["Byline"] = "Unverified");
            Reject((_,m) => m["Statement"]!["Subject"]!["Participants"] = 4);
            Reject((_,m) => m["Statement"]!["Citation"] = null);
            Reject((_,m) => m["Delivered"]![0]!["Value"] = reply.Signer.Value.ToString());
            Reject((_,m) => m["Appointment"] = m["Statement"]!["Id"]!.DeepClone());
            Reject((j,_) => j["OfficialLetters"] = null);
            Reject((j,_) => j["FormatVersion"] = 52);
            Reject((j,_) => j["History"]!.AsArray().Last()!["Description"] = "Other words");
            Reject((j,_) => j["History"]!.AsArray().Last()!["RelatedEntityIds"]!.AsArray().Add(Guid.NewGuid()));
        });
    }
}
