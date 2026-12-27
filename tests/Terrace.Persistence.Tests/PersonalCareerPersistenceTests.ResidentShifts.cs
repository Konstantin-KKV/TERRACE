using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(165,0)]
    [InlineData(175,2)]
    public void Resident_shifts_use_actual_away_incidentals_keep_accounts_separate_and_expire(int percent,int count)
    {
        var (w,sim,plan)=OpenTown();
        var country=w.CountryOf(w.Characters[plan.Crew[0]].ClubAffinity)!;
        var rate=EconomyRates.Normal with { Transport=percent/100m };
        w.Countries[country.Id]=country with {SimulatedEconomy=rate};
        if(Environment.GetEnvironmentVariable("TERRACE_QA_SHIFT_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,$"reserve-{percent}.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        var copy=CoastsLoad(w);
        var replay=CampaignSimulator.ForLivePilot(copy);
        replay.AdvanceTo(plan.Due);
        sim.AdvanceTo(plan.Due.AddDays(-1));
        var ties=w.Relationships.ToArray();
        sim.AdvanceTo(plan.Due);
        var shifts=w.History.Where(h=>h.Type==ResidentShift.Type).ToList();
        var arrived=sim.NeighbourhoodBulletin()!.Present!;
        Assert.Equal(count,shifts.Count);
        Assert.Equal(3-count,arrived.Length);
        Assert.Equal(count!=0,sim.ShiftOnBulletin(plan));
        Assert.Equal(arrived,replay.NeighbourhoodBulletin()!.Present);
        Assert.Equal(shifts.Select(e=>e.Id),copy.History.Where(h=>h.Type==ResidentShift.Type).Select(e=>e.Id));
        Assert.Empty(w.Career!.Commitments);
        Assert.Equal(w.Transactions,copy.Transactions);
        Assert.Equal(w.History.Count,CoastsLoad(w).History.Count);
        if(count==0)
        {
            Assert.Equal(plan.Crew,arrived);
            return;
        }
        Assert.Equal(ties,w.Relationships);
        Assert.Contains(CharacterSkill.Logistics,w.Characters[Assert.Single(arrived)].Skills);
        foreach(var work in shifts)
        {
            var id=new CharacterId(work.RelatedEntityIds.ElementAt(1));
            Assert.DoesNotContain(id,arrived);
            Assert.Equal("10.00/10.50/6.00",work.Description);
            Assert.Empty(work.RestrictedTo!);
            Assert.DoesNotContain(sim.PersonalHistory(Nikita),e=>e.Id==work.Id);
            var team=w.PassportStamps.Single(s=>s.CharacterId==id && s.FixtureId==plan.Latest).OrganizationId!.Value;
            var failure=Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,team,id));
            Assert.Contains("extra shift",failure.Message);
        }
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonObject,JsonArray,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!.AsObject();
                var rows=root["History"]!.AsArray();
                var work=rows.First(h=>h!["Type"]!.GetValue<string>()==ResidentShift.Type)!;
                change(root,rows,work);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((_,rows,e)=>rows.Remove(e));
            Reject((_,_,e)=>e["Description"]="10.00/10.50/8.30");
            Reject((_,_,e)=>e["RelatedEntityIds"]![2]=Guid.Empty);
            Reject((_,_,e)=>e["RestrictedTo"]=null);
            Reject((_,rows,e)=>rows.Add(e.DeepClone()));
            var interim=JsonNode.Parse(original)!.AsObject();
            Assert.True(interim["FormatVersion"]!.GetValue<int>()<211);
            interim["FormatVersion"]=211;
            File.WriteAllText(path,interim.ToJsonString());
            var upgraded=store.Load(path);
            store.Save(upgraded,path);
            Assert.Equal(JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>(),
                JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            Assert.Equal(shifts.Select(h=>h.Id),upgraded.History.Where(h=>h.Type==ResidentShift.Type).Select(h=>h.Id));
        });
        var later=CoastsLoad(w);
        var next=CampaignSimulator.ForLivePilot(later);
        next.AdvanceTo(new DateOnly(2026,10,8));
        var second=next.NeighbourhoodBulletin()!;
        Assert.True(second.Present!.Length>=2);
        Assert.False(next.ShiftOnBulletin(second.Outing));
        var returning=shifts.Select(h=>new CharacterId(h.RelatedEntityIds.ElementAt(1))).First(second.Present!.Contains);
        var receipts=later.PassportStamps.Where(s=>s.CharacterId==returning);
        Assert.NotNull(ResidentShift.Choose(second.Outing,later.Characters[returning],rate,receipts,null));
        Assert.Null(ResidentShift.Choose(second.Outing,later.Characters[returning],rate,receipts,
            shifts.Single(h=>ResidentShift.Covers(h,returning,plan.Due))));
        var past=shifts.Single(h=>ResidentShift.Covers(h,returning,plan.Due));
        var lastJourney=ResidentShift.Journeys(receipts,second.Outing.Due).Last();
        var lean=rate with {Transport=2.1m};
        Assert.Null(ResidentShift.Choose(second.Outing,later.Characters[returning],lean,receipts,past));
        foreach(var days in new[]{43,731,732})
        {
            var day=plan.Due.AddDays(days);
            var proposed=second.Outing with {Posted=day.AddDays(-7)};
            var recent=new[]{lastJourney with { Date=day.AddDays(-8) }};
            Assert.NotNull(ResidentShift.Choose(proposed,later.Characters[returning],lean,recent,past));
            Assert.Equal(days>731,ResidentShift.Choose(proposed,later.Characters[returning],rate,recent,past)!=null);
        }
        Assert.Equal(later.History.Count,CoastsLoad(later).History.Count);
    }
}
