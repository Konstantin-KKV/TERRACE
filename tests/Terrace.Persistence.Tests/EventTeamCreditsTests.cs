using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EventTeam_three_shows_keep_the_photographer_and_shared_lesson_distinct_from_ordinary_attendance(bool camera)
    {
        var (world,sim,owner,first)=CrewStart();
        var actor=world.Organizations[owner].LeaderId!.Value;
        var worker=world.Organizations[owner].Members.Keys.Single(id=>id!=actor);
        var e=first;
        foreach(var day in new[]{first.EventDate,first.EventDate.AddDays(7),first.EventDate.AddYears(1).AddDays(1)})
        {
            if(day!=first.EventDate)
            {
                sim.AdvanceTo(day.AddDays(-4));
                e=sim.ScheduleCommunityEvent(owner,first.Kind,first.Scale,day,null);
            }
            if(camera) sim.AssignCrew(sim.CrewOffers(e.Id).Single(o=>o.Job.Worker==worker && o.Job.Task==CrewTask.Camera));
            Assert.DoesNotContain(EventTeam.Credits(world,owner,day),s=>s.Day==day);
            sim.AdvanceTo(day);
        }
        var book=SupporterYearbook.ForGroup(world,owner);
        Assert.Empty(GroupBiography.Through(world,owner,book,e.EventDate.AddDays(-1)));
        var lives=GroupBiography.Through(world,owner,book,e.EventDate);
        var bio=lives.Single(l=>l.Person==worker);
        Assert.Equal(3,bio.Days);
        Assert.Equal(3,bio.Evidence.Count);
        Assert.DoesNotContain(lives.Single(l=>l.Person==actor).Evidence,x=>x.Role!=null);
        Assert.Equal(camera ? 3 : 0,bio.Evidence.Count(x=>x.Role==CrewTask.Camera));
        Assert.All(bio.Evidence,x=>Assert.Contains(world.History,h=>h.Id==x.Record &&
            (camera ? h.Type==CrewJob.Closed && h.RestrictedTo!.Single()==owner : h.Type=="CommunityEventResolved")));
        Assert.Equal(actor,world.Organizations[owner].LeaderId);
        Assert.DoesNotContain(book.Edition(2026,HonoursScope.Local),n=>n.Contributor==worker);
        if(camera) EndSlot(world,"byline");
        sim.BeginPersonalCareer(actor);
        Assert.Empty(GroupBiography.Through(world,owner,book,e.EventDate));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,owner,worker);
        sim.AdvanceTo(world.CurrentDate.AddDays(ServiceRecord.Gap));
        var offer=Assert.Single(sim.ServicePractices());
        Assert.Equal(camera?CrewTask.Camera:(CrewTask?)null,offer.Task);
        if(camera) EndSlot(world,"learner");
        sim.AttendServicePractice(offer);
        Saved(world,(p,s)=>
        {
            var restored=s.Load(p);
            Assert.Contains(CharacterSkill.CulturalWork,restored.Characters[actor].Skills);
            Assert.Empty(CampaignSimulator.ForLivePilot(restored).ServicePractices());
            Assert.Equal(2,restored.Career!.Commitments.Last().Hours);
            Assert.Equal(camera?3:0,EventTeam.Credits(restored,owner,restored.CurrentDate).Count());
        });
    }

    [Fact]
    public void EventTeam_deliveries_give_the_courier_logistics_evidence_but_only_shared_service_to_other_attendees()
    {
        var owner=CircuitStarts.Options(true).Where(c=>c.Region.Name=="Calandra Coast")
            .OrderByDescending(c=>c.Members).First().Group;
        var world=CircuitStarts.Create(99,true,owner);
        var sim=CampaignSimulator.ForLivePilot(world);
        CharacterId? courier=null;
        foreach(var year in new[]{2026,2026,2027})
        {
            if(world.CurrentDate.Year!=year) sim.AdvanceTo(new DateOnly(year,8,1));
            const CommunityEventKind kind=CommunityEventKind.Charity;
            var day=Enumerable.Range(8,15).Select(n=>world.CurrentDate.AddDays(n))
                .First(d=>sim.PreviewCommunityEvent(owner,kind,CommunityEventScale.Local,d)
                    .Funding.Any(f=>f.UnavailableReason==null));
            var e=sim.ScheduleCommunityEvent(owner,kind,CommunityEventScale.Local,day,null);
            var offer=sim.CrewOffers(e.Id).First(o=>o.Block==null && o.Job.Task==CrewTask.Dispatch &&
                o.Job.Worker!=o.Lead && (courier==null || o.Job.Worker==courier));
            courier=sim.AssignCrew(offer).Worker;
            sim.AdvanceTo(day);
        }
        Saved(world,(p,s)=>
        {
            var loaded=s.Load(p);
            var records=ServiceRecord.ForTeam(loaded,owner,loaded.CurrentDate).ToArray();
            var specialised=Assert.Single(records,r=>r.Skill==CharacterSkill.Logistics);
            Assert.Equal(courier,specialised.Member);
            Assert.All(specialised.Days,d=>Assert.Equal(CrewTask.Dispatch,d.Role));
            Assert.True(records.Count(r=>r.Skill==CharacterSkill.CommunityWork)>=3);
            Assert.All(records.Where(r=>r.Member!=courier),r=>Assert.All(r.Days,d=>Assert.Null(d.Role)));
        });
    }
}
