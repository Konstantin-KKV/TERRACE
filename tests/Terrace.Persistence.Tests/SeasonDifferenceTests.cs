using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void SeasonDifference_counts_only_real_work_during_the_shared_part_of_the_two_seasons(int seed)
    {
        var world=CampaignStories.Create(seed,OpeningKind.Tidegate);
        var owner=world.Opening!.Group;
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(SeasonStatement.Compare(world,sim,owner,2026));
        void Crew(CommunityEventKind kind)
        {
            var e=sim.BookPreparedMeeting(sim.FindPreparedMeeting(owner,kind,CommunityEventScale.Local,
                world.CurrentDate.AddDays(4),null)!);
            sim.AdvanceTo(e.EventDate);
        }
        Crew(CommunityEventKind.Culture);
        sim.AdvanceTo(new DateOnly(2026,11,1));
        sim.PublishFanzine(owner,"Winter number","Novembers in the stand",50);
        sim.AdvanceTo(new DateOnly(2027,7,1));
        Crew(CommunityEventKind.Charity);
        sim.PublishFanzine(owner,"July number","Volunteers at the table",20);
        var game=sim.UpcomingMatchdays(owner).First(f=>f.AwayClubId==world.Opening.Club);
        var train=sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.AwayRail);
        var pending=SeasonStatement.Compare(world,sim,owner,2027)!.Value;
        Assert.Equal(0,pending.Later.Visits);
        Assert.Contains(pending.Later.Lines,l=>l.Source==train.TransactionId);
        sim.AdvanceTo(game.Date);
        var (a,b)=SeasonStatement.Compare(world,sim,owner,2027)!.Value;
        Assert.Equal(game.Date.AddYears(-1),a.Through);
        Assert.Equal(0,a.Copies);
        Assert.Equal(20,b.Copies);
        Assert.True(a.Stories>0 && a.Parcels==0 && b.Stories==0 && b.Parcels>0);
        Assert.Equal(5,a.CrewHours);
        Assert.Equal(5,b.CrewHours);
        Assert.Equal(world.MatchdayPlans.Single(p=>p.Id==train.Id).Outcome!.Attendance,b.Visits);
        Assert.True(b.Visits>0);
        if(seed==99) EndSlot(world,"comparison");
        Saved(world,(p,store)=>
        {
            var w=store.Load(p);
            var active=CampaignSimulator.ForLivePilot(w);
            var old=SeasonStatement.Compare(w,active,owner,2027)!.Value;
            Assert.Equal(a.Lines,old.Earlier.Lines);
            Assert.Equal(b.Lines,old.Later.Lines);
            active.AdvanceTo(new DateOnly(2028,2,29));
            var leap=SeasonStatement.Compare(w,active,owner,2027)!.Value;
            Assert.Equal(new DateOnly(2027,2,28),leap.Earlier.Through);
            Assert.Equal(50,leap.Earlier.Copies);
            Assert.Equal(20,leap.Later.Copies);
        });
    }

    private record PolicyOutcome(int Visits,int Stories,int Parcels,int Copies,int Hours,decimal Cash,int Quiet);

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void SeasonDifference_compares_affordable_strategies_from_the_same_lower_division_start(int seed)
    {
        int seasons=Environment.GetEnvironmentVariable("TERRACE_QA_STRATEGY_YEARS")=="25" ? 25 : 5;
        PolicyOutcome Run(string policy)
        {
            var w=CampaignStories.Create(seed,OpeningKind.Drummers);
            var owner=w.Opening!.Group;
            var sim=CampaignSimulator.ForLivePilot(w);
            int visits=0,stories=0,parcels=0,copies=0,hours=0,quiet=0;
            for(int year=2026;year<2026+seasons;year++)
            {
                var july=new DateOnly(year,7,1);
                sim.AdvanceTo(july);
                if(policy=="away")
                {
                    foreach(var f in sim.UpcomingMatchdays(owner).Where(f=>f.Date.Year==year && f.AwayClubId==w.Opening.Club).ToArray())
                    {
                        if(f.Date<=w.CurrentDate) continue;
                        var offer=sim.PreviewMatchdayOptions(owner,f.Id)
                            .Where(x=>x.ProjectedAttendance>=2 && x.UnavailableReason==null && x.BalanceAfter>=10)
                            .OrderBy(x=>x.Option.Cost).FirstOrDefault();
                        if(offer!=null) sim.ConfirmMatchdayPlan(owner,f.Id,offer.Option.Id);
                        sim.AdvanceTo(f.Date);
                    }
                }
                else for(int i=0;i<4;i++)
                {
                    var day=july.AddMonths(3*i);
                    sim.AdvanceTo(day);
                    if(policy=="print")
                    {
                        string title=$"Behind the goal {year} / {i+1}";
                        const string note="The drum line at the close of play.";
                        var quote=sim.QuoteFanzine(owner,title,note,20);
                        if(quote.UnavailableReason==null && w.Organizations[owner].Cash>=quote.Cost+10)
                            sim.PublishFanzine(owner,title,note,20);
                    }
                    else if(policy is "stories" or "aid")
                    {
                        var meeting=sim.FindPreparedMeeting(owner,policy=="stories" ? CommunityEventKind.Culture :
                            CommunityEventKind.Charity,CommunityEventScale.Local,day.AddDays(4),null);
                        if(meeting is {OrdinaryAfter:>=10}) sim.BookPreparedMeeting(meeting);
                    }
                }
                sim.AdvanceTo(july.AddYears(1).AddDays(-1));
                var statement=SeasonStatement.Read(w,sim,owner,year);
                Assert.True(statement.Closed);
                Assert.True(w.Organizations[owner].Cash>=0);
                if(statement.Visits+statement.Stories+statement.Parcels+statement.Copies==0) quiet++;
                visits+=statement.Visits;
                stories+=statement.Stories;
                parcels+=statement.Parcels;
                copies+=statement.Copies;
                hours+=statement.CrewHours;
            }
            var result=new PolicyOutcome(visits,stories,parcels,copies,hours,w.Organizations[owner].Cash,quiet);
            Console.WriteLine($"CHOICE {seasons} {seed} {policy} {result}");
            Saved(w,(p,store)=>
            {
                var copy=store.Load(p);
                var s=CampaignSimulator.ForLivePilot(copy);
                var next=w.CurrentDate.AddDays(1);
                s.AdvanceTo(next);
                sim.AdvanceTo(next);
                Assert.Equal(w.Organizations[owner].Cash,copy.Organizations[owner].Cash);
                Assert.Equal(SeasonStatement.Read(w,sim,owner,next.Year-1).Lines,SeasonStatement.Read(copy,s,owner,next.Year-1).Lines);
            });
            return result;
        }
        var keep=Run("reserve");
        var art=Run("print");
        var room=Run("stories");
        var drive=Run("aid");
        var away=Run("away");
        Assert.True(art.Copies>0 && room.Stories>0 && drive.Parcels>0 && away.Visits>0);
        Assert.True(room.Hours>0 && drive.Hours>0);
        Assert.True(keep.Cash>drive.Cash && keep.Cash>away.Cash);
        Assert.All(new[]{art,room,drive,away},r=>Assert.True(r.Quiet<seasons));
    }
}
