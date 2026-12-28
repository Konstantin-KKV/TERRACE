using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Fact]
    public void DivisionAppeal_reserves_each_week_already_due_without_charging_the_rent_early()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var room=sim.RentHeadquartersRoom(owner);
        var count=world.Transactions.Count;
        var plan=sim.FindPreparedMeeting(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(21),null)!;
        Assert.Equal(3*room.Decision.WeeklyRent,plan.Committed);
        Assert.Equal(count,world.Transactions.Count);
        Assert.Null(sim.WithDivisionAppeal(plan));
        sim.BookPreparedMeeting(plan);
        Assert.Equal(count+3,world.Transactions.Count);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void DivisionAppeal_a_change_of_division_can_recall_a_worker_once_after_the_final_round(int seed)
    {
        var w=CampaignStories.Create(seed,OpeningKind.Drummers);
        var owner=w.Opening!.Group;
        var sim=CampaignSimulator.ForLivePilot(w);
        int promotions=0,drops=0,stories=0,parcels=0;
        decimal extra=0;
        var changes=new List<string>();
        for(int year=2026;year<2051;year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            var season=w.Seasons.Last(s=>s.Participants.Contains(w.Opening.Club));
            bool lower=season.CompetitionId==PilotPyramid.SecondCompetitionId;
            var kind=lower ? CommunityEventKind.Culture : CommunityEventKind.Charity;
            PreparedMeeting? Search()=>sim.FindPreparedMeeting(owner,kind,CommunityEventScale.Local,
                w.CurrentDate.AddDays(4),null);
            var first=Search();
            if(first!=null)
            {
                Assert.Null(sim.WithDivisionAppeal(first));
                sim.BookPreparedMeeting(first);
            }
            sim.AdvanceTo(new DateOnly(year,10,1));
            var normal=Search();
            if(normal==null || sim.WithDivisionAppeal(normal) is not {} revised) continue;
            var call=revised.Appeal!;
            Assert.Equal(lower,call.Promoted);
            var decision=w.History.Single(e=>e.Id==call.Decision);
            var worker=lower?revised.Second:revised.First;
            int files=EventTeam.Credits(w,owner,decision.Date).Where(t=>t.Job.Worker==worker.Worker &&
                t.Job.Task==worker.Task && t.Day<decision.Date && LifeChapter.Season(t.Day)>=year-2)
                .Select(t=>LifeChapter.Season(t.Day)).Distinct().Count();
            Assert.Equal(files,call.Seasons());
            Assert.Equal(lower ? 6+2*files : 9+3*files,call.ExtraCost());
            Assert.Equal(lower ? 3+files : 6+2*files,call.ExtraUnits());
            Assert.Equal(year,decision.Date.Year);
            Assert.Equal(owner,w.CommunityEvents.Single(e=>e.Id.Value==
                w.History.Single(h=>h.Id==call.PriorShift).RelatedEntityIds.ElementAt(1)).OrganizationId);
            Assert.Equal(normal.OrdinaryAfter-call.ExtraCost(),revised.OrdinaryAfter);
            if(revised.OrdinaryAfter<revised.Committed)
            {
                Assert.Throws<InvalidOperationException>(()=>sim.BookPreparedMeeting(revised));
                continue;
            }
            if((lower ? promotions : drops)==0)
            {
                if(seed==99) EndSlot(w,lower?"up":"down");
                var before=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
                var forged=lower ? revised with {Second=revised.Second with {Appeal=call with {Promoted=false}}}
                    : revised with {First=revised.First with {Appeal=call with {Promoted=true}}};
                Assert.Throws<InvalidOperationException>(()=>sim.BookPreparedMeeting(forged));
                Assert.Equal(before,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
            }
            int baseline=0;
            Saved(w,(p,store)=>
            {
                var copy=store.Load(p);
                var other=CampaignSimulator.ForLivePilot(copy);
                var basic=other.BookPreparedMeeting(normal);
                other.AdvanceTo(basic.EventDate);
                baseline=copy.CommunityEvents.Single(m=>m.Id==basic.Id).Outcome!.Impact;
                Assert.Equal(normal.OrdinaryAfter,copy.Organizations[owner].Cash);
                // Force just the edge of affordability on a disposable copy.
                // No synthetic cash enters the campaign or any saved fixture.
                var tight=store.Load(p);
                tight.Organizations[owner]=tight.Organizations[owner] with {Cash=normal.Fee+normal.Supplies};
                var poor=CampaignSimulator.ForLivePilot(tight);
                var plain=poor.PreparedFor(owner,kind,normal.Scale,normal.Day,null)!;
                var less=poor.WithDivisionAppeal(plain)!;
                Assert.Equal(0,plain.OrdinaryAfter);
                Assert.Equal(-call.ExtraCost(),less.OrdinaryAfter);
                int debits=tight.Transactions.Count;
                Assert.Throws<InvalidOperationException>(()=>poor.BookPreparedMeeting(less));
                Assert.Equal(debits,tight.Transactions.Count);
                poor.BookPreparedMeeting(plain);
                Assert.Equal(0,tight.Organizations[owner].Cash);
            });
            var accepted=sim.BookPreparedMeeting(revised);
            Assert.Equal(revised.OrdinaryAfter,w.Organizations[owner].Cash);
            Assert.Throws<InvalidOperationException>(()=>sim.BookPreparedMeeting(revised));
            Saved(w,(p,store)=>
            {
                var pending=store.Load(p);
                var order=pending.CommunityEvents.Single(m=>m.Id==accepted.Id);
                Assert.Null(order.Outcome);
                Assert.Equal(call,order.Team!.Jobs.Single(j=>j.Appeal!=null).Appeal);
                var doc=JsonNode.Parse(File.ReadAllText(p))!;
                InvitationSaveChecks.Verify(w, pending, doc["FormatVersion"]!.GetValue<int>(), 244, p, store);
                var job=doc["CommunityEvents"]!.AsArray().Last()!["Team"]!["Jobs"]!.AsArray().Single(j=>j!["Appeal"]!=null)!;
                job["Appeal"]!["PriorShift"]!["Value"]=Guid.Empty;
                File.WriteAllText(p,doc.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(p));
            });
            sim.AdvanceTo(accepted.EventDate);
            var result=w.CommunityEvents.Single(m=>m.Id==accepted.Id).Outcome!;
            Assert.Equal(baseline+call.ExtraUnits(),result.Impact);
            if(Search() is {} again) Assert.Null(sim.WithDivisionAppeal(again));
            changes.Add(year+(lower?"+":"-"));
            if(lower){promotions++;stories+=call.ExtraUnits();}
            else {drops++;parcels+=call.ExtraUnits();}
            extra+=call.ExtraCost();
        }
        Console.WriteLine($"APPEALS {seed} up={promotions} down={drops} extra={extra} stories={stories} parcels={parcels} cash={w.Organizations[owner].Cash} dates={string.Join(",",changes)}");
        Assert.True(promotions>0 && drops>0);
        Saved(w,(p,store)=>
        {
            var restored=store.Load(p);
            Assert.Equal(promotions+drops,EventTeam.Credits(restored,owner,restored.CurrentDate).Count(c=>c.Job.Appeal!=null));
        });
    }
}
