using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void City_host_only_offers_followup_after_meeting_and_earns_one_real_volunteer_shift()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        Assert.Null(sim.CurrentCityInvitation());
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var trust = world.Relationships.Single(t => t.From == visit.Host && t.To == Nikita).Trust;
        var invitation = Assert.IsType<CityInvitation>(sim.CurrentCityInvitation());
        Assert.Null(invitation.Blocked);
        var condition = world.Career!.Health;
        var answer = sim.AnswerCityInvitation(invitation,true);
        Assert.Equal(CityVisit.FollowUp,answer.Type);
        Assert.Null(sim.PublishedNewsItem(owner,answer.Id));
        Assert.Equal(PersonalActionKind.Volunteer,Assert.Single(world.Career.Activities).Kind);
        Assert.Equal(hours-3,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(condition-6,world.Career.Health);
        Assert.Equal(1,sim.CareerPractice().WorkshopWeeks);
        Assert.Equal(Math.Min(100,trust+3),world.Relationships.Single(t => t.From == visit.Host && t.To == Nikita).Trust);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(invitation,true));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var restored = new CampaignSimulator(active);
            Assert.Null(restored.CurrentCityInvitation());
            Assert.Equal(answer.Id,restored.CityReply(active.Career!.CityVisits!.Single())!.Id);
            var saved = File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var root = JsonNode.Parse(saved)!;
                var entry = root["History"]!.AsArray().Single(h => h!["Type"]!.ToString() == CityVisit.FollowUp)!;
                edit(entry);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(row => row["RelatedEntityIds"]![1] = Nikita.Value);
            Reject(row => row["RelatedEntityIds"]![3] = visit.Meeting.Value);
            Reject(row => row["RelatedEntityIds"]![2] = visit.Payment);
            Reject(row => row["Type"] = CityVisit.Declined);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void City_court_course_has_a_real_choice_with_cost_and_time_persisted(bool accept)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(world.CurrentDate.AddDays(3));
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        var offer = Assert.IsType<CityInvitation>(sim.CurrentCityInvitation());
        var balance = world.PersonalBalance(Nikita);
        Assert.Equal(12,offer.Cost);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var answer = sim.AnswerCityInvitation(offer,accept);
        Assert.Equal(accept ? CityVisit.FollowUp : CityVisit.Declined,answer.Type);
        Assert.Equal(balance - (accept ? 12 : 0),world.PersonalBalance(Nikita));
        Assert.Equal(hours - (accept ? 3 : 0),sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(accept ? 1 : 0,world.Career!.EducationSessions);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(offer,!accept));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,false,true);
            var active = new CampaignSimulator(store.Load(path));
            Assert.Equal(answer.Id,active.CityReply(visit)!.Id);
            Assert.Null(active.CurrentCityInvitation());
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void City_gallery_invitation_requires_the_actual_open_show_and_credits_the_correct_group(bool closeFirst)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var banner = sim.CreateBanner(owner,new BannerSpecification("Club cloth","TERRACE",BannerMaterial.PaintedCloth,
            DesignColour.Red,DesignColour.White,3,1,Mikhail));
        sim.OpenMuseumExhibition(owner,[banner.Id.Value]);
        sim.BeginPersonalCareer(Mikhail);
        sim.AdvanceTo(world.CurrentDate.AddDays(4));
        sim.AttendCitySession(sim.CityCalendar(owner).First());
        var offer = Assert.IsType<CityInvitation>(sim.CurrentCityInvitation());
        Assert.Null(offer.Blocked);
        if (!closeFirst) sim.AnswerCityInvitation(offer,true);
        sim.SetPersonalMode(false);
        sim.CloseMuseumExhibition(owner,sim.MuseumExhibitionsOf(owner).Single().Id);
        sim.SetPersonalMode(true);
        Assert.Null(sim.CurrentCityInvitation());
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(offer,true));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var shifts = active.Career!.Commitments.Where(c => c.Kind == CareerCommitmentKind.HelpGroup);
            if (closeFirst) Assert.Empty(shifts);
            else Assert.Equal(owner,Assert.Single(shifts).OrganizationId);
        });
    }

    [Fact]
    public void City_offers_expire_with_the_host_or_spent_time_and_do_not_create_absent_workers()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        var offer = Assert.IsType<CityInvitation>(sim.CurrentCityInvitation());
        var group = world.Organizations[owner];
        var status = group.Members[visit.Host];
        group.Members[visit.Host] = MembershipStatus.FormerMember;
        Assert.Null(sim.CurrentCityInvitation());
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(offer,true));
        Assert.Empty(world.Career!.Activities);
        group.Members[visit.Host] = status;
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        var blocked = Assert.IsType<CityInvitation>(sim.CurrentCityInvitation());
        Assert.NotNull(blocked.Blocked);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(offer,true));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(blocked,true));
        Assert.Null(sim.CityReply(visit));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(sim.CurrentCityInvitation());
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(blocked,false));
    }
}
