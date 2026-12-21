using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(34,IntervalResult.Rested,29)]
    [InlineData(35,IntervalResult.Met,28)]
    public void Interval_rest_threshold_uses_health_left_after_actual_entry(int health,IntervalResult result,int remaining)
    {
        var (world,play,game,_) = HomeDesk();
        var offer = play.IntervalOffers(game.Id).Last();
        play.ArrangeInterval(offer);
        play.AdvanceTo(game.Date.AddDays(-1));
        world.Career!.Health = health;
        play.AdvanceTo(game.Date);
        var saved=CoastsLoad(world);
        var end=saved.Career!.Trips[0].Interval!.End!;
        Assert.Equal(result,end.Result);
        Assert.Equal(health-5,end.Energy);
        Assert.Equal(remaining,saved.Career.Health);
        Assert.Equal(result==IntervalResult.Met,play.ReadContactBook(Mikhail,offer.Peer)!=null);
    }

    [Fact]
    public void Interval_requires_both_named_stamps_private_evidence_and_unaltered_terms()
    {
        var (w,sim,f,_) = HomeDesk();
        sim.ChooseWelcome(sim.WelcomeDesk(f.Id)!);
        sim.ArrangeInterval(sim.IntervalOffers(f.Id).First());
        sim.AdvanceTo(f.Date);
        WithSave(path=>
        {
            var file=new JsonCampaignStore();
            file.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Stub(JsonNode j)=>j["PersonalCareer"]!["Trips"]![0]!["Interval"]!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==IntervalMeeting.Settlement)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=162,
                j=>Stub(j)["Peer"]!["Value"]=Mikhail.Value,
                j=>Stub(j)["Plan"]!["Value"]=Guid.Empty,
                j=>Stub(j)["End"]=null,
                j=>Stub(j)["End"]!["Result"]=(int)IntervalResult.Away,
                j=>Stub(j)["End"]!["Energy"]=0,
                j=>Stub(j)["End"]!["HolderStamp"]=Stub(j)["End"]!["PeerStamp"]!.DeepClone(),
                j=>Note(j)["RestrictedTo"]=null,
                j=>Note(j)["RelatedEntityIds"]![1]=Guid.Empty,
                j=>{var a=j["History"]!.AsArray();var row=Note(j);a.Remove(row);a.Insert(0,row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(163,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>file.Load(path));
            }
        });
    }
}
