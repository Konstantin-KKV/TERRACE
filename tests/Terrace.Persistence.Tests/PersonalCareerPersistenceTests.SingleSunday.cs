using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SingleSunday_preserves_the_next_weekend_return_in_either_order(bool ticketFirst)
    {
        const PersonalActionKind plan=PersonalActionKind.SingleSunday;
        var (world, sim, id, match)=HomeRoad();
        var sunday=match.Date.AddDays(-6);
        Assert.Equal(PersonalCareer.NextSunday(world.CurrentDate),sunday);
        var actor=world.Career!.CharacterId;
        if(ticketFirst)
        {
            sim.CommitPersonalAwayDay(match.Id,AwayDayChoice.WithGroup,id);
            Assert.Contains("2026-08-16",sim.PersonalActivityUnavailableReason(PersonalActionKind.FamilySundays) ?? "");
            SavePriorities(world,"one-road");
        }
        var cash=world.PersonalBalance(actor);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var free=sim.PersonalFreeHours(sunday);
        var later=sim.PersonalFreeHours(sunday.AddDays(7));
        var trust=world.Career.FamilySupport;
        sim.DoPersonalActivity(plan);
        Assert.Equal(cash-5,world.PersonalBalance(actor));
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(free-3,sim.PersonalFreeHours(sunday));
        Assert.Equal(later,sim.PersonalFreeHours(sunday.AddDays(7)));
        Assert.Equal(trust,world.Career.FamilySupport);
        Assert.Throws<InvalidOperationException>(()=>sim.DoPersonalActivity(plan));
        Assert.Throws<InvalidOperationException>(()=>sim.DoPersonalActivity(PersonalActionKind.FamilySundays));
        Assert.Equal(cash-5,world.PersonalBalance(actor));
        if(!ticketFirst) sim.CommitPersonalAwayDay(match.Id,AwayDayChoice.WithGroup,id);
        var loaded=ReopenMotion(world);
        var game=CampaignSimulator.ForLivePilot(loaded);
        game.AdvanceTo(sunday);
        Assert.Equal(Math.Min(trust+15,100),loaded.Career!.FamilySupport);
        Assert.Null(loaded.Career.SundayBooking(sunday.AddDays(7)));
        Assert.Contains("2026-08-16",game.PersonalActivityUnavailableReason(plan) ?? "");
        Assert.Throws<InvalidOperationException>(()=>game.DoPersonalActivity(plan));
        Assert.Throws<InvalidOperationException>(()=>game.DoPersonalActivity(PersonalActionKind.Family));
        game.AdvanceTo(sunday.AddDays(8));
        Assert.Single(loaded.Career.Activities,a=>a.Kind==PersonalActionKind.Family && a.TransactionId==null && a.On==sunday);
        Assert.Single(loaded.Transactions,t=>t.Category=="Personal: One family Sunday" && t.Amount==-5);
        Assert.NotNull(Assert.Single(loaded.Career.AwayDays!).Result);
        ReopenMotion(loaded);
    }

    [Fact]
    public void SingleSunday_covers_just_one_carer_week_and_works_across_modes()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita,CareerOpening.Carer);
        const PersonalActionKind plan=PersonalActionKind.SingleSunday;
        Assert.Throws<InvalidOperationException>(()=>sim.DoPersonalActivity(plan));
        sim.AdvanceTo(new DateOnly(2026,10,1));
        SavePriorities(world,"one-care");
        Assert.Equal(48m,sim.PreviewHousehold()!.Cost);
        sim.DoPersonalActivity(plan);
        var forecast=sim.PreviewHousehold()!;
        Assert.Equal(27m,forecast.Cost);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(forecast.Due);
        Assert.Equal(forecast.Remaining,world.PersonalBalance(Nikita));
        Assert.Equal(15,world.Career!.FamilySupport);
        sim.SetPersonalMode(true);
        Assert.Equal(27m+PersonalCareer.CareCost,sim.PreviewHousehold()!.Cost);
        Assert.Null(world.Career.SundayBooking(forecast.Due.AddDays(6)));
        var visit=Assert.Single(world.Career.Activities,a=>a.Kind==PersonalActionKind.Family);
        Assert.DoesNotContain(sim.PersonalHistory(Mikhail),h=>h.Id==visit.RecordId);
        sim.DoPersonalActivity(PersonalActionKind.FamilySundays);
        sim.AdvanceTo(forecast.Due.AddDays(28));
        var saved=ReopenMotion(world);
        Assert.Equal(5,saved.Career!.Activities.Count(a=>a.Kind==PersonalActionKind.Family));
        Assert.Equal(75,saved.Career.FamilySupport);
    }

    [Fact]
    public void SingleSunday_protects_the_receipt_format_and_private_visit()
    {
        var world=LongShiftStart();
        var game=CampaignSimulator.ForLivePilot(world);
        var day=PersonalCareer.NextSunday(world.CurrentDate);
        game.DoPersonalActivity(PersonalActionKind.SingleSunday);
        Assert.Equal(0,game.PersonalFreeHours(world.CurrentDate));
        game.AdvanceTo(day);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            Assert.Equal(311,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode> change)
            {
                var data=JsonNode.Parse(original)!;
                change(data);
                File.WriteAllText(path,data.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(data=>data["FormatVersion"]=310);
            Reject(data=>data["PersonalCareer"]!["Activities"]!.AsArray().RemoveAt(2));
            Reject(data=>data["PersonalCareer"]!["Activities"]![1]!["Kind"]=5);
            Reject(data=>data["PersonalCareer"]!["Activities"]![2]!["Hours"]=1);
            Reject(data=>data["Transactions"]!.AsArray().Single(t=>
                t!["Category"]!.ToString()=="Personal: One family Sunday")!["Amount"]=-20);
            Reject(data=>data["History"]!.AsArray().Last(h=>
                h!["Type"]!.ToString()=="PersonalActivity")!["RestrictedTo"]=null);
        });
    }
}
