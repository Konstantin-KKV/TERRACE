using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,Fixture Fixture,OrganizationId Id) FirstPrint(DisplaySetback why)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var id=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var match=sim.UpcomingMatchdays(id).First();
        var job=sim.ConfirmChoreography(id,match.Id,why==DisplaySetback.Programme ?
            ChoreographyCatalog.CoordinatedFlags : ChoreographyCatalog.CardStripes);
        var edition=sim.OrderStandEdition(id,match.Id,StandProgramme.Panorama);
        if(why==DisplaySetback.Cancelled) sim.CancelChoreography(id,match.Id,"Дождь");
        if(why is DisplaySetback.Programme or DisplaySetback.NoHolders)
        {
            var change=sim.FollowClubTransition(id);
            sim.AdvanceTo(change.TransferOn);
            if(why==DisplaySetback.Programme) sim.RequestSupporterCredentials(id);
        }
        sim.AdvanceTo(match.Date);
        var order=sim.ChoreographyFor(id,match.Id)!;
        Assert.Single(world.Transactions,t=>t.Id==job.TransactionId && t.Amount==-job.Cost);
        Assert.Single(world.Transactions,t=>t.Id==edition.Payment && t.Amount==-edition.Cost);
        Assert.Equal(why,DisplayShortfall.Read(order)!.Reason);
        EditionResult? expected=why switch
        {
            DisplaySetback.Cancelled=>null, DisplaySetback.Programme=>EditionResult.PermissionWithdrawn,
            DisplaySetback.NoHolders=>EditionResult.Absent,_=>EditionResult.ClothOnly
        };
        Assert.Equal(expected,order.Edition!.Result);
        if(why==DisplaySetback.NoHolders)
        {
            var blocked=sim.RevisitDisplay(id,match.Id)!;
            Assert.Null(blocked.Proposal);
            Assert.Equal(DisplayObstacle.NoCrew,blocked.Block);
            sim.RequestSupporterCredentials(id);
        }
        return (world,sim,match,id);
    }

    [Theory]
    [InlineData(DisplaySetback.NoHolders)]
    [InlineData(DisplaySetback.Incomplete)]
    [InlineData(DisplaySetback.Cancelled)]
    [InlineData(DisplaySetback.Programme)]
    public void Follow_up_preview_uses_the_previous_outcome_and_bills_only_a_new_job(DisplaySetback why)
    {
        var (w,sim,f,id)=FirstPrint(why);
        var ledger=w.Transactions.ToArray();
        var old=sim.ChoreographyFor(id,f.Id)!;
        var before=w.Organizations[id].Cash;
        var offer=sim.RevisitDisplay(id,f.Id)!.Proposal!;
        Assert.Equal("coordinated-flags",offer.Layout);
        Assert.Equal(new DateOnly(2026,8,7),offer.Day);
        Assert.Equal(2,offer.Hands);
        Assert.Equal(before-60,offer.Left);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmFollowUp(offer with {Price=0m}));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_SHOW_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,$"{why}.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        Assert.Equal(ledger,w.Transactions);
        var bank=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(bank);
        var next=play.ConfirmFollowUp(offer);
        Assert.Equal(offer.Left,bank.Organizations[id].Cash);
        Assert.Equal(ledger.Length+1,bank.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>play.ConfirmFollowUp(offer));
        Assert.Single(bank.Transactions,t=>t.Id==next.TransactionId && t.Amount==-60m);
        Assert.Equal(old.Id,next.FollowUp!.Original);
        var ready=CoastsLoad(bank);
        var live=CampaignSimulator.ForLivePilot(ready);
        Assert.Equal(next.Id,live.RevisitDisplay(id,f.Id)!.Paid!.Id);
        live.AdvanceTo(offer.Day);
        var end=CoastsLoad(ready);
        var repeat=CampaignSimulator.ForLivePilot(end);
        var improved=repeat.ChoreographyFor(id,offer.Match)!;
        Assert.Equal(ChoreographyResult.Complete,improved.Outcome!.Result);
        Assert.Null(repeat.RevisitDisplay(id,offer.Match));
        Assert.Equal(why,repeat.RevisitDisplay(id,f.Id)!.Problem.Reason);
        Assert.Null(repeat.RevisitDisplay(id,f.Id)!.Proposal);
        if(why==DisplaySetback.Incomplete)
        {
            repeat.AdvanceTo(f.Date.AddYears(5));
            end=CoastsLoad(end);
        }
        Assert.Single(end.History,h=>h.Type==DisplayRevision.EvidenceType && h.RestrictedTo!.Single()==id &&
            h.Id==next.FollowUp.Evidence(improved).Id);
        Assert.Single(end.Transactions,t=>t.Id==old.TransactionId);
        Assert.Single(end.Transactions,t=>t.Id==next.TransactionId);
    }

    [Fact]
    public void Follow_up_declines_expired_short_money_and_already_sold_dates()
    {
        var (w,sim,f,g)=FirstPrint(DisplaySetback.Incomplete);
        var stale=sim.RevisitDisplay(g,f.Id)!.Proposal!;
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmFollowUp(stale));
        var old=w.Organizations[g];
        w.Organizations[g]=old with {Cash=59m};
        Assert.Equal(DisplayObstacle.Funds,sim.RevisitDisplay(g,f.Id)!.Block);
        w.Organizations[g]=old;
        sim.ConfirmChoreography(g,stale.Match,ChoreographyCatalog.CardStripes);
        var updated=sim.RevisitDisplay(g,f.Id)!;
        Assert.True(updated.Proposal?.Day>stale.Day || updated.Block==DisplayObstacle.NoDate);
        Assert.DoesNotContain(w.History,h=>h.Type==DisplayRevision.EvidenceType);
    }

    [Fact]
    public void Follow_up_validates_earlier_failure_owner_forecast_and_payment()
    {
        var (w,sim,f,g)=FirstPrint(DisplaySetback.Incomplete);
        sim.ConfirmFollowUp(sim.RevisitDisplay(g,f.Id)!.Proposal!);
        WithSave(path=>
        {
            var file=new JsonCampaignStore();
            file.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Stub(JsonNode data)=>data["Choreographies"]![1]!["FollowUp"]!;
            JsonNode Note(JsonNode data)=>data["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==DisplayRevision.EvidenceType)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=160,
                j=>Stub(j)["Original"]!["Value"]=Guid.Empty,
                j=>Stub(j)["Record"]!["Value"]=Guid.Empty,
                j=>Stub(j)["Forecast"]=3,
                j=>j["Choreographies"]![1]!["FollowUp"]=null,
                j=>Note(j)["RestrictedTo"]=null,
                j=>Note(j)["RelatedEntityIds"]![6]=Guid.Empty,
                j=>{var a=j["History"]!.AsArray();var row=Note(j);a.Remove(row);a.Insert(0,row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(161,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>file.Load(path));
            }
        });
    }
}
