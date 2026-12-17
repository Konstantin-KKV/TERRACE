using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CivilJob.ParcelCounter,38,5,5,1)]
    [InlineData(CivilJob.LibraryDesk,24,9,8,3)]
    public void Civil_appointment_settles_four_real_pay_weeks_and_reverts_after_reload(
        CivilJob job,int pay,int wed,int fri,int health)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var group=world.SelectedOrganizationId!.Value;
        var cash=world.Organizations[group].Cash;
        var before=world.PersonalBalance(Nikita);
        var opening=sim.PreviewPersonalEmployment(PersonalEmployment.PartTime);
        var quote=sim.PreviewCivilPost(job);
        Assert.Null(quote.Block);
        Assert.Equal(((decimal)pay,wed,fri),(quote.Pay,quote.HoursWed,quote.HoursFri));
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(quote with {Pay=100}));
        var post=sim.SignCivilPost(quote);
        Assert.Equal(new DateOnly(2026,7,6),post.First);
        Assert.Equal(opening,sim.PreviewPersonalEmployment(PersonalEmployment.PartTime));
        Assert.Equal(PostBlock.Hold,sim.PreviewCivilPost(CivilJob.LibraryDesk).Block);
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(quote));
        Assert.Throws<InvalidOperationException>(()=>sim.ChangePersonalEmployment(PersonalEmployment.Unemployed));
        Assert.Equal(cash,world.Organizations[group].Cash);
        Assert.Equal(before,world.PersonalBalance(Nikita));
        Assert.Null(sim.PublishedNewsItem(group,post.Entry(world.Career!).Id));
        Assert.Contains(sim.PersonalHistory(Nikita),h=>h.Type==CivilPosting.Evidence);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(post.First);
        Assert.Equal(before+30,world.PersonalBalance(Nikita));
        for(int i=0;i<4;i++)
        {
            var day=post.First.AddDays(7*i);
            Assert.Equal(7,sim.PersonalFreeHours(day));
            Assert.Equal(wed,sim.PersonalFreeHours(day.AddDays(2)));
            Assert.Equal(fri,sim.PersonalFreeHours(day.AddDays(4)));
            var next=sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay;
            Assert.Equal(pay,next.Amount);
            Assert.Equal(health,next.HealthChange);
            sim.AdvanceTo(next.PayDay);
            world=CoastsLoad(world);
            sim=CampaignSimulator.ForLivePilot(world);
            Assert.Equal(pay,world.Transactions.Single(t=>t.Date==next.PayDay && t.Category=="Personal: Weekly pay").Amount);
        }
        Assert.Null(world.Career!.PostingOn(post.End));
        Assert.Equal(30,sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay.Amount);
        Assert.Equal(7,sim.PersonalFreeHours(post.End.AddDays(2)));
        Assert.Null(sim.PreviewCivilPost(job).Block);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Civil_extra_hours_affect_recovery_after_the_age_cap_and_scale_with_local_pay(bool familyVisit)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Bosnia,99,EditorialRegister.Group(405));
        var sim=CampaignSimulator.ForLivePilot(w);
        var person=w.Characters.Values.Single(c=>c.Name=="Mira Tadić");
        sim.BeginPersonalCareer(person.Id);
        sim.AdvanceTo(w.CurrentDate.AddYears(1));
        var offer=sim.PreviewCivilPost(CivilJob.ParcelCounter);
        Assert.Equal(36.10m,offer.Pay);
        sim.SignCivilPost(offer);
        var on=offer.Post.First.AddDays(7);
        sim.AdvanceTo(on.AddDays(-1));
        if(familyVisit) sim.DoPersonalActivity(PersonalActionKind.Family);
        var predicted=sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay;
        var age=person.Age(on);
        Assert.True(age>=60);
        var health=w.Career!.Health;
        Assert.Equal(familyVisit || health<80 ? -1 : -2,predicted.HealthChange);
        sim.AdvanceTo(on);
        Assert.Equal(offer.Pay,w.Transactions.Single(t=>t.Date==on && t.Category=="Personal: Weekly pay").Amount);
        var c=CoastsLoad(w).Career!;
        var week=c.PayWeek(on,0.95m);
        Assert.Equal(2,week.LongDays);
        Assert.Equal(Math.Max(0,health+predicted.HealthChange),c.Health);
    }

    [Fact]
    public void Civil_returning_to_part_time_cannot_revive_a_terminated_assignment()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=new CampaignSimulator(w);
        sim.BeginPersonalCareer(Nikita);
        var p=sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.ParcelCounter));
        sim.AdvanceTo(p.First.AddDays(3));
        sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        Assert.Equal(PostBlock.Contract,sim.PreviewCivilPost(CivilJob.LibraryDesk).Block);
        sim.AdvanceTo(p.First.AddDays(4));
        sim.ChangePersonalEmployment(PersonalEmployment.PartTime);
        Assert.Equal(7,sim.PersonalFreeHours(w.CurrentDate));
        Assert.Null(w.Career!.PostingOn(w.CurrentDate));
        Assert.Equal(28m,sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay.Amount);
        var later=sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.LibraryDesk));
        Assert.NotEqual(p.Contract,later.Contract);
        sim.AdvanceTo(later.First.AddDays(7));
        var back=CoastsLoad(w);
        Assert.Equal(2,back.Career!.Postings!.Count);
        Assert.Equal(28m,back.Transactions.Single(t=>t.Date==later.First && t.Category=="Personal: Weekly pay").Amount);
        Assert.Equal(24m,back.Transactions.Single(t=>t.Date==back.CurrentDate && t.Category=="Personal: Weekly pay").Amount);
    }

    [Fact]
    public void Civil_post_honours_a_previously_booked_away_trip_and_an_existing_study_placement()
    {
        var (w,sim,g,fixture)=ShiftStart(opening:CareerOpening.Regular);
        var prior=sim.PreviewCivilPost(CivilJob.ParcelCounter);
        Assert.Null(prior.Block);
        sim.CommitPersonalAwayDay(fixture.Id,AwayDayChoice.WithGroup,g);
        var conflict=sim.PreviewCivilPost(CivilJob.ParcelCounter);
        Assert.Equal(PostBlock.Hours,conflict.Block);
        Assert.Equal(fixture.Date,conflict.Clash);
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(prior));
        var post=sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.LibraryDesk));
        Assert.Equal(3,sim.PersonalFreeHours(fixture.Date));
        sim.AdvanceTo(fixture.Date);
        Assert.Equal(AwayDayResult.Travelled,CoastsLoad(w).Career!.AwayDays!.Single().Result);
        var trainee=CampaignFactory.CreateNewCampaign();
        var training=new CampaignSimulator(trainee);
        training.BeginPersonalCareer(Nikita,CareerOpening.Trainee);
        Assert.Equal(PostBlock.Training,training.PreviewCivilPost(CivilJob.LibraryDesk).Block);
    }

    [Fact]
    public void Civil_post_cannot_change_private_payroll_by_editing_a_saved_appointment()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=new CampaignSimulator(w);
        sim.BeginPersonalCareer(Nikita);
        var p=sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.ParcelCounter));
        sim.AdvanceTo(p.First.AddDays(7));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["Postings"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=124);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("Postings"));
            Reject((_,p)=>p["Job"]=1);
            Reject((_,p)=>p["Signed"]="2026-07-02");
            Reject((s,_)=>s["Transactions"]!.AsArray().Last(t=>t!["Category"]!.GetValue<string>()=="Personal: Weekly pay")!["Amount"]=30);
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==CivilPosting.Evidence)!["RestrictedTo"]=null);
        });
    }
}
