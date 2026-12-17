using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,CivilPosting Post,EconomicCrisis Crisis) StopDepot(
        CivilJob job=CivilJob.ParcelCounter,int days=7)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var me=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        sim.BeginPersonalCareer(me);
        var post=sim.SignCivilPost(sim.PreviewCivilPost(job));
        sim.AdvanceTo(world.CurrentDate.AddDays(days));
        sim.SetPersonalMode(false);
        var crisis=sim.FollowRegionalCrisis(world.SelectedOrganizationId!.Value);
        sim.SetPersonalMode(true);
        return (world,sim,post,crisis);
    }

    [Theory]
    [InlineData(true,18)]
    [InlineData(false,22.5)]
    public void Depot_notice_pays_the_worked_Wednesday_and_allows_other_jobs_without_rewriting_the_past(bool change,double next)
    {
        var (world,sim,post,crisis)=StopDepot();
        var career=world.Career!;
        var notice=career.ParcelLoss!;
        Assert.Equal(crisis.AnnouncementId,notice.Announcement);
        Assert.Equal(5,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(7,sim.PersonalFreeHours(crisis.StartsOn));
        Assert.Null(sim.PublishedNewsItem(crisis.OrganizerId,notice.Entry(career).Id));
        Assert.Contains(sim.PersonalHistory(career.CharacterId),h=>h.Id==notice.Entry(career).Id);
        Assert.Equal(25.50m,sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay.Amount);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(crisis.StartsOn);
        Assert.Null(world.Career!.PostingOn(world.CurrentDate));
        var blocked=sim.PreviewCivilPost(CivilJob.ParcelCounter);
        Assert.Equal(PostBlock.Depot,blocked.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(blocked));
        if(change) sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.LibraryDesk));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var monday=post.First.AddDays(7);
        sim.AdvanceTo(monday);
        Assert.Equal(25.50m,world.Transactions.Single(t=>t.Date==monday && t.Category=="Personal: Weekly pay").Amount);
        Assert.Equal(change?9:7,sim.PersonalFreeHours(monday.AddDays(2)));
        Assert.Equal((decimal)next,sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay.Amount);
        sim.AdvanceTo(crisis.EndsOn);
        Assert.Null(sim.PreviewCivilPost(CivilJob.ParcelCounter).Block);
        sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.ParcelCounter));
        sim.AdvanceTo(crisis.EndsOn.AddDays(14));
        world=CoastsLoad(world);
        Assert.Equal(notice,world.Career!.ParcelLoss);
        Assert.Equal(38,world.Transactions.Last(t=>t.Category=="Personal: Weekly pay").Amount);
        Assert.Single(world.History.Where(r=>r.Type==ParcelNotice.Evidence));
    }

    [Fact]
    public void Depot_notice_covers_undelivered_contracts_but_never_an_expired_or_unrelated_job()
    {
        var (w,sim,post,crisis)=StopDepot(days:0);
        Assert.NotNull(w.Career!.ParcelLoss);
        sim.AdvanceTo(crisis.StartsOn);
        Assert.Null(CoastsLoad(w).Career!.PostingOn(post.First));
        var (b,library,book,regional)=StopDepot(CivilJob.LibraryDesk);
        library.AdvanceTo(regional.StartsOn);
        Assert.Null(b.Career!.ParcelLoss);
        Assert.Equal(book,CoastsLoad(b).Career!.PostingOn(regional.StartsOn));
        var (late,_,_,_)=StopDepot(days:32);
        Assert.Null(CoastsLoad(late).Career!.ParcelLoss);
        var (left,employee,_,_)=StopDepot();
        employee.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        Assert.Equal(PersonalEmployment.Unemployed,CoastsLoad(left).Career!.Employment);
    }

    [Fact]
    public void Depot_notice_rejects_spliced_dates_wrong_job_and_omitted_public_or_private_source()
    {
        var (world,_,_,_)=StopDepot();
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["ParcelLoss"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=127);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("ParcelLoss"));
            Reject((_,p)=>p["Closed"]="2026-07-14");
            Reject((_,p)=>p["Appointment"]!["Value"]=Guid.NewGuid());
            Reject((_,p)=>p["Announcement"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==ParcelNotice.Evidence)!["RestrictedTo"]=null);
        });
    }
}
