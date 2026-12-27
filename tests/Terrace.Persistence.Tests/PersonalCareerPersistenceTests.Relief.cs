using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Relief_work_reserves_a_real_date_and_requires_presence_to_earn_the_agreed_pay(bool stay)
    {
        var (w,sim,plan)=OpenTown();
        var country=w.CountryOf(w.Characters[plan.Crew[0]].ClubAffinity)!;
        w.Countries[country.Id]=country with {SimulatedEconomy=EconomyRates.Normal with {Transport=4m}};
        var start=new DateOnly(2026,10,8);
        var due=start.AddMonths(1);
        sim.AdvanceTo(start);
        var work=w.History.Where(h=>h.Type==ResidentCover.Accepted).ToArray();
        Assert.NotEmpty(work);
        var owner=w.SelectedOrganizationId!.Value;
        var worker=work.Select(h=>new CharacterId(h.RelatedEntityIds.First()))
            .First(id=>w.Organizations[owner].Members.ContainsKey(id));
        var booking=work.Single(h=>h.RelatedEntityIds.First()==worker.Value);
        Assert.Equal(start,booking.Date);
        Assert.Empty(booking.RestrictedTo!);
        Assert.Null(sim.NeighbourhoodBulletin()!.Contact);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(due.AddDays(-1));
        var pending=sim.GroupRelief(owner).Single(p=>p.Person==worker);
        Assert.Equal(ResidentCover.Accepted,pending.Stage);
        Assert.Equal(due,pending.Due);
        Assert.Empty(sim.GroupRelief(w.Organizations.Keys.First(id=>id!=owner)));
        if(!stay) w.Characters[worker]=w.Characters[worker] with { Locality="Kalinovka" };
        if(Environment.GetEnvironmentVariable("TERRACE_QA_RELIEF_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,stay?"work.json.gz":"moved.json.gz");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        var copy=CoastsLoad(w);
        var other=CampaignSimulator.ForLivePilot(copy);
        other.AdvanceTo(due);
        sim.AdvanceTo(due);
        var row=Assert.Single(w.History.Where(h=>h.Type is ResidentCover.Worked or ResidentCover.Released &&
            h.RelatedEntityIds.Contains(booking.Id.Value)));
        Assert.Equal(stay?ResidentCover.Worked:ResidentCover.Released,row.Type);
        Assert.Equal(row.Type,sim.GroupRelief(owner).Single(p=>p.Person==worker).Stage);
        Assert.Contains(copy.History,h=>h.Id==row.Id);
        Assert.False(sim.IsHistoryVisibleTo(row,owner));
        Assert.DoesNotContain(w.PassportStamps,s=>s.Date==due && s.CharacterId==worker);
        Assert.DoesNotContain(w.History,h=>h.Type==CityOuting.Held && h.Date==due && h.RelatedEntityIds.Contains(worker.Value));
        Assert.Equal(w.Transactions,copy.Transactions);
        var saved=CoastsLoad(w);
        Assert.Equal(w.History.Count,saved.History.Count);
        foreach(var offset in new[]{-1,0,1,42,43})
        {
            var paid=ResidentCover.Reserve(worker,due.AddDays(offset),saved.History,saved.History);
            Assert.Equal(stay && offset is >0 and <=42?6m:0m,paid);
        }
        // Keep all terms, journeys and abilities unchanged and vary just
        // the earned relief. A cancelled job cannot pay for future trips.
        var notice=plan with {Posted=due.AddMonths(1).AddDays(-7)};
        var train=w.PassportStamps.First(p=>p.CharacterId==worker && p.Venue==MatchdayVenue.Away)
            with {Date=notice.Due.AddDays(-7)};
        var amount=ResidentCover.Reserve(worker,notice.Due,saved.History,saved.History);
        var prior=w.History.Single(e=>e.Id.Value==booking.RelatedEntityIds.Last());
        var rates=EconomyRates.Normal with {Transport=2.5m};
        var extra=ResidentShift.Choose(notice,saved.Characters[worker],rates,[train],prior,amount);
        Assert.Equal(stay,extra==null);
        sim.SetPersonalMode(true);
        if(stay)
        {
            var failure=Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,owner,worker));
            Assert.Contains("extra shift",failure.Message);
        }
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonArray,JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                var rows=root["History"]!.AsArray();
                JsonNode Pick(EventId id)=>rows.Single(h=>h!["Id"]!.GetValue<Guid>()==id.Value)!;
                change(rows,Pick(booking.Id),Pick(row.Id));
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((rows,b,_)=>rows.Remove(b));
            Reject((rows,_,r)=>rows.Remove(r));
            Reject((_,_,r)=>r["Type"]=stay?ResidentCover.Released:ResidentCover.Worked);
            Reject((_,b,_)=>b["RelatedEntityIds"]![1]=Guid.Empty);
            Reject((_,_,r)=>r["RestrictedTo"]=null);
        });
    }
}
