using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Welcome_service_reserves_one_hour_and_one_person_but_never_an_extra_ticket(bool serve)
    {
        var (w,sim,f,g) = HomeDesk();
        var original=sim.ProjectedMatchdayMembers(g,f.Id);
        var payment=w.Transactions.ToArray();
        int hours=sim.PersonalHoursBalance(f.Date);
        var shift=Assert.IsType<WelcomeOffer>(sim.WelcomeDesk(f.Id));
        Assert.Null(shift.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.ChooseWelcome(shift with { AvailableHours=hours+1 }));
        sim.ChooseWelcome(shift);
        Assert.Equal(hours-1,sim.PersonalHoursBalance(f.Date));
        Assert.Throws<InvalidOperationException>(()=>sim.ChooseWelcome(shift));
        Assert.DoesNotContain(Mikhail,sim.ProjectedMatchdayMembers(g,f.Id));
        Assert.Equal(0,w.Career!.Recognition(w).Workshop);
        var next=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(next);
        Assert.Empty(play.PersonalHistory(original.First(x=>x!=Mikhail)));
        Assert.Single(play.PersonalHistory(Mikhail),h=>h.Type==WelcomeShift.Signup);
        var release=play.WelcomeDesk(f.Id)!;
        Assert.True(release.Release);
        if (!serve)
        {
            play.ChooseWelcome(release);
            Assert.Equal(hours,play.PersonalHoursBalance(f.Date));
            Assert.Equal(original,play.ProjectedMatchdayMembers(g,f.Id));
            Assert.Throws<InvalidOperationException>(()=>play.ChooseWelcome(release));
            Assert.Null(play.WelcomeDesk(f.Id));
        }
        Assert.Equal(payment,next.Transactions);
        play.SetPersonalMode(false);
        var after=CoastsLoad(next);
        var live=CampaignSimulator.ForLivePilot(after);
        Assert.Null(live.WelcomeDesk(f.Id));
        live.AdvanceTo(f.Date.AddDays(1));
        var ticket=Assert.Single(after.Career!.Trips);
        var closed=ticket.Welcome!.End!;
        Assert.Equal(serve ? WelcomeResult.Served : WelcomeResult.Released,closed.Result);
        Assert.Equal(serve ? ticket.OutcomeId : null,closed.Source);
        Assert.Equal(serve ? f.Date : w.CurrentDate,closed.Day);
        Assert.Equal(serve ? PersonalTripResult.Attended : PersonalTripResult.AttendedWithGroup,ticket.Result);
        Assert.Equal(original.Count-(serve ? 1 : 0),live.MatchdayPlanFor(g,f.Id)!.Outcome!.Attendance);
        var stamp=Assert.Single(after.PassportStamps,s=>s.FixtureId==f.Id && s.CharacterId==Mikhail);
        Assert.Equal(serve ? ticket.Id : null,stamp.PersonalTripId);
        Assert.Equal(serve ? 5 : 0,after.Career.Recognition(after).Workshop);
        Assert.Equal(hours-(serve ? 1 : 0),live.PersonalHoursBalance(f.Date));
        var restored=CoastsLoad(after);
        var follow=CampaignSimulator.ForLivePilot(restored);
        follow.SetPersonalMode(true);
        var evidence=Assert.Single(follow.PersonalHistory(Mikhail),h=>h.Type==WelcomeShift.Settlement);
        Assert.Empty(evidence.RestrictedTo!);
        Assert.Null(follow.WelcomeDesk(f.Id));
        Assert.Throws<InvalidOperationException>(()=>follow.ChooseWelcome(release));
        follow.AdvanceTo(f.Date.AddYears(serve ? 5 : 1));
        var later=CoastsLoad(restored);
        Assert.Equal(closed,later.Career!.Trips[0].Welcome!.End);
        Assert.Equal(evidence.Id,Assert.Single(later.History,h=>h.Type==WelcomeShift.Settlement).Id);
        Assert.Single(later.PassportStamps,s=>s.FixtureId==f.Id && s.CharacterId==Mikhail);
    }

    [Fact]
    public void Welcome_customer_must_refresh_after_changing_seat_even_without_a_time_change()
    {
        var (w,sim,f,_) = HomeDesk();
        var stale=sim.WelcomeDesk(f.Id)!;
        sim.ExchangeHome(Section(sim,f,HomeSection.Level).Option!);
        Assert.Throws<InvalidOperationException>(()=>sim.ChooseWelcome(stale));
        sim.ChooseWelcome(sim.WelcomeDesk(f.Id)!);
        sim.AdvanceTo(f.Date);
        Assert.Equal(WelcomeResult.Served,CoastsLoad(w).Career!.Trips[0].Welcome!.End!.Result);
    }

    [Fact]
    public void Welcome_rejects_forged_results_missing_private_records_and_bad_order()
    {
        var (w,sim,f,_) = HomeDesk();
        sim.ChooseWelcome(sim.WelcomeDesk(f.Id)!);
        sim.AdvanceTo(f.Date);
        WithSave(path=>
        {
            var file=new JsonCampaignStore();
            file.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Ticket(JsonNode j)=>j["PersonalCareer"]!["Trips"]![0]!;
            JsonNode Stub(JsonNode j)=>Ticket(j)["Welcome"]!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==WelcomeShift.Settlement)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=161,
                j=>Ticket(j)["Welcome"]=null,
                j=>Stub(j)["MatchDay"]="2026-07-14",
                j=>Stub(j)["End"]=null,
                j=>Stub(j)["End"]!["Result"]=(int)WelcomeResult.Released,
                j=>Stub(j)["End"]!["Source"]!["Value"]=Guid.Empty,
                j=>Note(j)["RestrictedTo"]=null,
                j=>Note(j)["RelatedEntityIds"]![2]=Guid.Empty,
                j=>{var a=j["History"]!.AsArray();var row=Note(j);a.Remove(row);a.Insert(0,row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(162,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>file.Load(path));
            }
        });
    }
}
