using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Group, CharacterId Worker) ReferencesStart(int seed,
        bool dispatch=true,bool practice=true,int gap=7,bool absent=false)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(seed);
        var group=world.Organizations.Values.Single(g=>g.Name=="Tidegate Rope Crew");
        var worker=group.Members.Keys.Single(id=>world.Characters[id].Name=="Fyodor Lukin");
        world.SelectOrganization(group.Id);
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=world.CurrentDate;
        void Shift(CommunityEventKind kind,int day,CrewTask task,bool missing=false)
        {
            var meeting=sim.ScheduleCommunityEvent(group.Id,kind,CommunityEventScale.Local,start.AddDays(day),null);
            var offer=sim.CrewOffers(meeting.Id).Single(o=>o.Job.Task==task && o.Job.Worker==worker);
            Assert.Null(offer.Block);
            sim.AssignCrew(offer);
            var member=group.Members[worker];
            if (missing) group.Members[worker]=MembershipStatus.InactiveMember;
            sim.AdvanceTo(meeting.EventDate);
            group.Members[worker]=member;
        }
        Shift(CommunityEventKind.Tournament,4,CrewTask.Accounts);
        Shift(CommunityEventKind.Charity,4+gap,dispatch?CrewTask.Dispatch:CrewTask.Table);
        if (practice)
        {
            var meeting=sim.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,start.AddDays(15),null);
            var artist=sim.CrewOffers(meeting.Id).First(o=>o.Job.Task==CrewTask.Artwork && o.Job.Worker!=worker && o.Block==null);
            sim.AssignCrew(artist);
            sim.AdvanceTo(meeting.EventDate);
        }
        if (absent) Shift(CommunityEventKind.Tournament,20,CrewTask.Accounts,true);
        return (CivicSave(world),group.Id,worker);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(99)]
    [InlineData(18)]
    public void Booking_references_use_actual_team_roles_and_only_delegate_one_paid_event(int seed)
    {
        var (w,owner,person)=ReferencesStart(seed);
        var live=CampaignSimulator.ForLivePilot(w);
        var day=w.CurrentDate.AddDays(6);
        var credits=BookingReferences.Credits(w,owner,person,w.CurrentDate).ToArray();
        Assert.Equal(2,credits.Count(c=>c.Field==ServiceField.Coordination));
        Assert.Single(credits,c=>c.Field==ServiceField.Sport);
        Assert.Single(credits,c=>c.Field==ServiceField.Aid);
        Assert.Equal(2,credits.Count(c=>c.Field==ServiceField.Reliability));
        Assert.DoesNotContain(credits,c=>c.Field==ServiceField.Art);
        var artist=w.CommunityEvents.Last().Team!.Jobs[0].Worker;
        Assert.Single(BookingReferences.Credits(w,owner,artist,w.CurrentDate),c=>c.Field==ServiceField.Art);
        Assert.DoesNotContain(CharacterSkill.CulturalWork,w.Characters[person].Skills);
        var offer=Assert.Single(live.ProgrammeOffers(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day),
            o=>o.Order.Worker==person);
        var proof=Assert.IsType<BookingReferences>(offer.Order.References);
        if (seed==2026) SavePriorities(w,"references");
        var before=w.Organizations[owner].Cash;
        Assert.Throws<InvalidOperationException>(()=>live.DelegateProgramme(
            offer with {Order=offer.Order with {References=null}},false));
        var order=live.DelegateProgramme(offer,false);
        Assert.Equal(before,w.Organizations[owner].Cash);
        Assert.Equal(6,order.Parties().Length);
        var copy=CivicSave(w);
        var next=CampaignSimulator.ForLivePilot(copy);
        next.AdvanceTo(copy.CurrentDate.AddDays(1));
        var actual=Assert.Single(copy.ProgrammeOrders);
        Assert.Equal(BookingReply.Placed,actual.Answer!.Reply);
        Assert.Equal(proof,actual.References);
        Assert.Equal(35m,copy.CommunityEvents.Single(e=>e.Id==actual.Answer.Booking).Cost);
        Assert.Equal(before-35,copy.Organizations[owner].Cash);
        next.AdvanceTo(day);
        Assert.Contains(person,copy.CommunityEvents.Single(e=>e.Id==actual.Answer.Booking).Outcome!.Participants);
        Assert.DoesNotContain(CharacterSkill.CulturalWork,copy.Characters[person].Skills);
        next.AdvanceTo(day.AddYears(5));
        var old=CivicSave(copy);
        Assert.Equal(proof,Assert.Single(old.ProgrammeOrders).References);
        Assert.Null(BookingReferences.For(old,owner,person,CommunityEventKind.Culture,old.CurrentDate));
    }

    [Theory]
    [InlineData(false,true,false)]
    [InlineData(true,false,false)]
    [InlineData(true,true,true)]
    public void Booking_references_reject_noncoordination_missing_practice_and_an_absence(bool dispatch,bool practice,bool absent)
    {
        var (w,owner,worker)=ReferencesStart(2026,dispatch,practice,7,absent);
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.Null(BookingReferences.For(w,owner,worker,CommunityEventKind.Culture,w.CurrentDate));
        Assert.DoesNotContain(sim.ProgrammeOffers(owner,CommunityEventKind.Culture,
            CommunityEventScale.Local,w.CurrentDate.AddDays(6)),o=>o.Order.Worker==worker);
        if (absent)
            Assert.Single(BookingReferences.Credits(w,owner,worker,w.CurrentDate),c=>c.Field==ServiceField.Absent);
    }

    [Fact]
    public void Booking_references_reject_replaced_and_deleted_proof_even_on_an_old_save()
    {
        var (w,owner,worker)=ReferencesStart(18);
        var live=CampaignSimulator.ForLivePilot(w);
        var offer=live.ProgrammeOffers(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            w.CurrentDate.AddDays(6)).Single(o=>o.Order.Worker==worker);
        var order=live.DelegateProgramme(offer,false);
        var proof=order.References!;
        foreach(var bad in new BookingReferences?[]{null,proof with {First=proof.Last},
            proof with {Last=proof.Practice},proof with {Practice=order.Minute}})
        {
            w.ProgrammeOrders[0]=order with {References=bad};
            Assert.Throws<InvalidDataException>(()=>CivicSave(w));
        }
    }
}
