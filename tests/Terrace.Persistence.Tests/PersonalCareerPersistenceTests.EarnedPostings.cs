using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play) EarnPost(CivilJob job)
    {
        if(job==CivilJob.CopyDesk)
        {
            var (report,press,_)=IndependentPressStart();
            Assert.Equal(PostBlock.Portfolio,press.PreviewCivilPost(job).Block);
            var next=press.UpcomingPersonalFixtures().First();
            press.BookPersonalTrip(next.Id,press.PersonalTripOffers(next.Id).First(o=>o.UnavailableReason==null).Travel);
            press.AdvanceTo(next.Date.AddDays(1));
            press.DraftDispatch(next.Id,PressDesk.InTheEnd,"An away report from the second match.");
            Assert.Equal(PostBlock.Portfolio,press.PreviewCivilPost(job).Block);
            press.PublishDispatch(next.Id);
            press.AdvanceTo(report.CurrentDate.AddDays(1));
            return (report,press);
        }
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        Assert.Empty(sim.EarnedPostings());
        if(job==CivilJob.SportsHall)
        {
            var opening=world.CurrentDate;
            sim.RegisterForCourt(sim.CourtCalendar().First());
            sim.RegisterForCourt(sim.CourtCalendar().Single(s=>s.Slot.Day==opening.AddDays(7)));
            Assert.Equal(PostBlock.Portfolio,sim.PreviewCivilPost(job).Block);
            sim.AdvanceTo(opening.AddDays(8));
            return (world,sim);
        }
        foreach(var day in new[]{FairDay,FairDay.AddDays(7)})
        {
            sim.AdvanceTo(day);
            if(job==CivilJob.CommunityDesk) sim.DoPersonalActivity(PersonalActionKind.Volunteer);
            else
            {
                var copy=sim.ProgrammeMarket().Listings.First();
                sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Purchase,copy.Serial));
            }
            Assert.Equal(PostBlock.Portfolio,sim.PreviewCivilPost(job).Block);
        }
        sim.AdvanceTo(FairDay.AddDays(8));
        return (world,sim);
    }

    [Theory]
    [InlineData(CivilJob.CommunityDesk,34,6,6,1)]
    [InlineData(CivilJob.SportsHall,32,5,8,2)]
    [InlineData(CivilJob.ArchiveRoom,32,8,5,2)]
    [InlineData(CivilJob.CopyDesk,36,6,5,1)]
    public void Earned_posting_uses_two_real_outcomes_schedule_and_four_weeks_of_wages(CivilJob job,int pay,int wed,int fri,int recovery)
    {
        var (world,sim)=EarnPost(job);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_POST_OUT") is {Length:>0} directory)
        {
            Assert.True(Path.IsPathFullyQualified(directory) && Directory.Exists(directory));
            var slot=Path.Combine(directory,job+".json.gz");
            Assert.False(File.Exists(slot));
            new JsonCampaignStore().Save(world,slot,compress:true);
        }
        var offer=sim.EarnedPostings().Single(s=>s.Post.Job==job);
        Assert.Equal(sim.PreviewCivilPost(job),offer);
        Assert.Null(offer.Block);
        Assert.Equal(((decimal)pay,wed,fri),(offer.Pay,offer.HoursWed,offer.HoursFri));
        Assert.NotEqual(offer.Post.Work!.First.Subject,offer.Post.Work.Latest.Subject);
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(offer with {Post=offer.Post with {Work=null}}));
        var cash=world.PersonalBalance(world.Career!.CharacterId);
        var count=world.Transactions.Count;
        var post=sim.SignCivilPost(offer);
        Assert.Equal(cash,world.PersonalBalance(world.Career.CharacterId));
        Assert.Equal(count,world.Transactions.Count);
        Assert.Equal(PostBlock.Hold,sim.PreviewCivilPost(CivilJob.LibraryDesk).Block);
        var copy=CoastsLoad(world);
        var career=copy.Career!;
        Assert.Equal(post,Assert.Single(career.Postings!));
        Assert.Empty(Assert.Single(copy.History,h=>h.Type==CivilPosting.Evidence).RestrictedTo!);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(post.First);
        for(int i=1;i<=4;i++)
        {
            var payday=post.First.AddDays(7*i);
            var week=career.PayWeek(payday,1m);
            Assert.Equal(pay,week.Amount);
            Assert.Equal(recovery,week.HealthChange);
            play.AdvanceTo(payday);
            Assert.Equal(pay,Assert.Single(copy.Transactions,t=>t.Date==payday && t.Category=="Personal: Weekly pay").Amount);
        }
        Assert.Null(career.PostingOn(copy.CurrentDate));
        Assert.Equal(PostBlock.Portfolio,play.PreviewCivilPost(job).Block);
        Assert.Equal(post,Assert.Single(CoastsLoad(copy).Career!.Postings!));
    }

    [Fact]
    public void Earned_posting_rejects_reuse_stale_work_and_a_forged_source()
    {
        var (world,sim)=EarnPost(CivilJob.CommunityDesk);
        var offer=sim.PreviewCivilPost(CivilJob.CommunityDesk);
        var later=CoastsLoad(world);
        var week=CampaignSimulator.ForLivePilot(later);
        week.AdvanceTo(later.CurrentDate.AddDays(43));
        Assert.Empty(week.EarnedPostings());
        Assert.Throws<InvalidOperationException>(()=>week.SignCivilPost(offer));
        sim.SignCivilPost(offer);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                var entry=root["PersonalCareer"]!["Postings"]!.AsArray().Last()!;
                edit(root,entry);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=208);
            Reject((_,entry)=>entry["Work"]=null);
            Reject((_,entry)=>entry["Job"]=2);
            Reject((_,entry)=>entry["Work"]!["First"]=entry["Work"]!["Latest"]!.DeepClone());
            Reject((_,entry)=>entry["Work"]!["Latest"]=null);
        });
    }
}
