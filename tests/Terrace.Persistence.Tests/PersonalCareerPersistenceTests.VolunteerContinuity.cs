using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CrewTask.Artwork,true)]
    [InlineData(CrewTask.Camera,false)]
    public void VolunteerContinuity_busy_does_not_consume_a_recommendation(CrewTask task,bool busy)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.SetRelationship(new(Mikhail,Nikita,30,10,true));
        var project=sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(4),null);
        sim.AssignCrew(sim.CrewOffers(project.Id).Single(o=>o.Job.Worker==Mikhail && o.Job.Task==task));
        sim.NominateCandidate(group,Nikita);
        var saved=CivicSave(world);
        var live=CampaignSimulator.ForLivePilot(saved);
        var option=live.ViewCandidacy(group,Nikita).Recommenders.Single(o=>o.MemberId==Mikhail);
        Assert.Equal(busy?CampaignSimulator.BusySponsor:null,option.UnavailableReason);
        SavePriorities(saved,busy ? "busy" : "light");
        if(busy)
        {
            Assert.Throws<InvalidOperationException>(()=>live.SeekRecommendation(group,Nikita,Mikhail));
            Assert.Empty(live.OpenCandidacy(group,Nikita)!.Refusals);
            live.AdvanceTo(project.EventDate);
        }
        Assert.True(live.SeekRecommendation(group,Nikita,Mikhail));
        var bid=CivicSave(saved).MembershipCandidacies.Single(b=>b.CharacterId==Nikita);
        Assert.Equal(Mikhail,bid.Recommendation!.RecommenderId);
        Assert.Empty(bid.Refusals);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VolunteerContinuity_automatic_nomination_uses_the_available_sponsor(bool busy)
    {
        var (world,group,deputy)=NeutralStand();
        var sim=new CampaignSimulator(world,recurringPilotSeasons:true,autonomousRecruitment:true);
        var rival=world.Characters.Values.Single(c=>c.Name.StartsWith("Sofia ")).Id;
        sim.SetRelationship(new(deputy,Nikita,55,10,true));
        sim.SetRelationship(new(Mikhail,rival,40,10,true));
        sim.AdvanceTo(new DateOnly(2027,7,1));
        var season=world.Seasons.Single(item=>item.Id==PilotLeagueCalendar.SeasonIdFor(2027));
        var day=world.Fixtures.Where(f=>season.FixtureIds.Contains(f.Id)).Min(f=>f.Date);
        var project=sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day.AddDays(2),null);
        var task=busy?CrewTask.Artwork:CrewTask.Camera;
        sim.AssignCrew(sim.CrewOffers(project.Id).Single(o=>o.Job.Worker==deputy && o.Job.Task==task));
        world.SelectOrganization(world.Organizations.Keys.Single(id=>id!=group));
        sim.AdvanceTo(day.AddDays(-1));
        var bid=Assert.Single(world.MembershipCandidacies.Where(b=>b.OrganizationId==group));
        Assert.Equal(busy ? rival : Nikita,bid.CharacterId);
        var restored=CivicSave(world);
        new CampaignSimulator(restored,recurringPilotSeasons:true,autonomousRecruitment:true).AdvanceTo(day);
        Assert.Equal(MembershipStatus.RegularMember,CivicSave(restored).Organizations[group].Members[bid.CharacterId]);
    }

    [Fact]
    public void VolunteerContinuity_real_trip_shortages_compare_solo_duty_and_a_returning_partner()
    {
        var (world,group,_)=NeutralStand();
        var other=world.Organizations.Keys.Single(id=>id!=group);
        world.SelectOrganization(other);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(world.Characters.Values.Single(c=>c.Name=="Elena Sokolova").Id);
        sim.AdvanceTo(new DateOnly(2031,9,4));
        var season=world.Seasons.Single(item=>item.Id==PilotLeagueCalendar.SeasonIdFor(2031));
        var end=world.Fixtures.Where(f=>season.FixtureIds.Contains(f.Id)).Max(f=>f.Date);
        var vera=CampaignFactory.PilotVeraId;
        Console.WriteLine($"WORK RETENTION last={end} cash={world.Organizations[group].Cash}");
        Assert.Contains(world.History,h=>h.Type=="NpcAwaySeatShortage" && h.Date==world.CurrentDate &&
            h.RelatedEntityIds.First()==group.Value && h.RelatedEntityIds.Contains(vera.Value) && h.RelatedEntityIds.Contains(Nikita.Value));
        sim.SetPersonalMode(false);
        world.SelectOrganization(group);
        foreach(var (worker,pair,trust,expected) in new[]{(vera,false,20,vera),(Nikita,true,20,vera),(Nikita,true,19,Nikita)})
        {
            var copy=CivicSave(world);
            var live=CampaignSimulator.ForLivePilot(copy);
            var leader=copy.Organizations[group].LeaderId!.Value;
            CampaignPosition(copy,vera,49);
            CampaignPosition(copy,Nikita,49);
            live.SetRelationship(new(worker,leader,trust,5,true));
            var fund=live.HoldFundraiser(group,CommunityEventCatalog.FundingPurpose);
            for(int i=0;i<3;i++)
            {
                // Three two-hour shifts across two weeks. The second contributor can cover
                // the first and last dates, never the intervening one.
                var day=new DateOnly(2031,9,i switch { 0=>6,1=>9,_=>13 });
                var project=live.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day,fund.Id);
                live.AssignCrew(live.CrewOffers(project.Id).Single(o=>o.Job.Worker==worker && o.Job.Task==CrewTask.Camera));
                if(pair && i!=1) live.AssignCrew(live.CrewOffers(project.Id).Single(o=>o.Job.Worker==leader && o.Job.Task==CrewTask.Artwork));
                live.AdvanceTo(day);
            }
            Assert.Equal(pair ? (trust>=20?-1:0) : 1,live.VolunteerPressure(group,worker,copy.CurrentDate));
            if(trust==20) SavePriorities(copy,pair?"partner":"solo");
            copy.SelectOrganization(other);
            live.SetPersonalMode(true);
            live.AdvanceTo(end);
            var restored=CivicSave(copy);
            var exit=Assert.Single(restored.History.Where(h=>h.Type=="NpcAwayMemberLeft" && h.Date==end &&
                h.RelatedEntityIds.First()==group.Value));
            Console.WriteLine($"WORK RETENTION {worker} pair={pair} trust={trust} exit={exit.Description}");
            Assert.Equal(expected.Value,exit.RelatedEntityIds.ElementAt(1));
            Assert.Equal(MembershipStatus.FormerMember,restored.Organizations[group].Members[expected]);
        }
    }
}
