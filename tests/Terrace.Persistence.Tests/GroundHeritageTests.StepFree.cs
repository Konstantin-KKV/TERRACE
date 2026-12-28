using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void Wharf_priority_keeps_one_dated_pass_through_a_real_release(bool release,bool alternate)
    {
        var (world,sim,owner,game,_)=QuayDesk(true,true,true);
        var trial=sim.FileWharf(sim.ConsultWharf(owner,WharfPreference.Gallery)!);
        Assert.Equal(WharfPlan.Gallery,trial.Verdict);
        sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(game.Date.AddDays(-1));
        sim.SetPersonalMode(true);
        var actor=world.Career!.CharacterId;
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        Assert.Null(sim.WaitForLevel(game.Id));
        sim.SetPersonalMode(false);
        ExchangeOption Level(CampaignSimulator play)=>play.HomePlaces(game.Id,owner)!.Inventory.Single(s=>s.Section==HomeSection.Level).Option!;
        sim.ExchangeHome(Level(sim));
        sim.SetPersonalMode(true);
        var moves=world.Transactions.Count;
        if(!release) EndSlot(world,"priority");
        var shown=sim.WaitForLevel(game.Id)!;
        Assert.NotNull(shown);
        Assert.Throws<InvalidOperationException>(()=>sim.JoinStepFreeList(game.Id,shown with {Request=shown.Request with {Deadline=game.Date}}));
        sim.JoinStepFreeList(game.Id,shown);
        Assert.Throws<InvalidOperationException>(()=>sim.JoinStepFreeList(game.Id,shown));
        Assert.Null(world.Career!.Trips.Last().Place);
        if(alternate) sim.ExchangeHome(sim.HomePlaces(game.Id)!.Inventory.Single(s=>s.Section==HomeSection.Gallery).Option!);
        Saved(world,(path,store)=>
        {
            var next=store.Load(path);
            var active=CampaignSimulator.ForLivePilot(next);
            var pass=next.Career!.HomeBooks!.Single().Pass!;
            active.SetPersonalMode(false);
            if(release) active.ExchangeHome(Level(active));
            active.SetPersonalMode(true);
            var seat=next.Career.Trips.Last();
            Assert.Equal(altSeat(),seat.Place?.Section);
            HomeSection? altSeat()=>alternate ? HomeSection.Gallery : release ? HomeSection.Level : null;
            Assert.Equal(moves,next.Transactions.Count);
            Assert.Equal(pass.Payment,seat.TransactionId);
            Assert.Equal(shown.Request,seat.StepFree);
            store.Save(next,path,compress:false);
            var live=store.Load(path);
            CampaignSimulator.ForLivePilot(live).AdvanceTo(game.Date);
            store.Save(live,path,compress:false);
            var end=store.Load(path);
            Assert.Single(end.PassportStamps,s=>s.CharacterId==actor && s.FixtureId==game.Id);
            Assert.Equal(release ? PersonalTripResult.Attended : PersonalTripResult.AttendedWithGroup,end.Career!.Trips.Last().Result);
            Assert.Single(end.Transactions,t=>t.Id==pass.Payment);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            JsonNode Request(JsonNode j)=>j["PersonalCareer"]!["Trips"]![2]!["StepFree"]!;
            void Reject(Action<JsonNode> edit)
            {
                var j=json.DeepClone();
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=238);
            Reject(j=>Request(j)["Held"]!["Value"]=seat.BookedId.Value);
            Reject(j=>Request(j)["Deadline"]=game.Date.ToString("yyyy-MM-dd"));
            Reject(j=>j["History"]!.AsArray().Single(h=>(string?)h!["Type"]==StepFreeRequest.Asked)!["RestrictedTo"]=null);
        });
    }
}
