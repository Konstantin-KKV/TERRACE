using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,CityOuting Plan) OpenTown()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026,9,1));
        var entry=Assert.Single(world.History.Where(h=>h.Type==CityOuting.Notice));
        var plan=CityOuting.Read(entry);
        Assert.DoesNotContain(Nikita,plan.Crew);
        Assert.Equal(3,plan.Crew.Length);
        Assert.True(world.PassportStamps.Where(s=>s.FixtureId==plan.Latest && plan.Crew.Contains(s.CharacterId))
            .Select(s=>s.OrganizationId).Distinct().Count()>=2);
        return (world,sim,plan);
    }

    [Fact]
    public void City_outing_is_initiated_without_the_holder_then_a_real_follow_up_costs_time()
    {
        var (world,sim,plan)=OpenTown();
        var notice=sim.NeighbourhoodBulletin()!;
        Assert.NotNull(notice);
        Assert.Null(notice.Present);
        var ties=world.Relationships.ToArray();
        Assert.Throws<InvalidOperationException>(()=>sim.MeetCityContributor(notice));
        Assert.Equal(ties,world.Relationships);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_OUTING_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,"town.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:true);
        }
        var copy=CoastsLoad(world);
        var replay=CampaignSimulator.ForLivePilot(copy);
        replay.SetPersonalMode(false);
        replay.AdvanceTo(plan.Due);
        sim.AdvanceTo(plan.Due);
        var now=sim.NeighbourhoodBulletin()!;
        Assert.Equal(plan.Crew,now.Present);
        Assert.Null(now.Contact);
        Assert.Empty(world.Career!.Commitments);
        Assert.Empty(world.Career.CityVisits??[]);
        var held=Assert.Single(world.History.Where(h=>h.Type==CityOuting.Held));
        Assert.Equal(held.Id,Assert.Single(copy.History.Where(h=>h.Type==CityOuting.Held)).Id);
        foreach(var a in plan.Crew)
        foreach(var b in plan.Crew.Where(p=>p!=a))
            Assert.Contains(world.Relationships,r=>r.From==a && r.To==b && r.IsKnown);
        Assert.DoesNotContain(sim.PersonalHistory(Nikita),e=>e.Id==held.Id);
        sim.AdvanceTo(plan.Due.AddDays(1));
        var follow=sim.NeighbourhoodBulletin()!;
        Assert.NotNull(follow.Contact);
        var later=CampaignSimulator.ForLivePilot(CoastsLoad(world));
        later.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>later.MeetCityContributor(follow));
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var ledger=world.Transactions.ToArray();
        sim.MeetCityContributor(follow);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(ledger,world.Transactions);
        Assert.Throws<InvalidOperationException>(()=>sim.MeetCityContributor(follow));
        Assert.Equal(follow.Contact,Assert.Single(world.Career.Commitments).Counterpart);
        Assert.Null(CampaignSimulator.ForLivePilot(CoastsLoad(world)).NeighbourhoodBulletin()!.Contact);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonArray> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root["History"]!.AsArray());
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            JsonNode Pick(JsonArray rows,string type)=>rows.Single(h=>h!["Type"]!.GetValue<string>()==type)!;
            Reject(rows=>rows.Remove(Pick(rows,CityOuting.Notice)));
            Reject(rows=>rows.Remove(Pick(rows,CityOuting.Held)));
            Reject(rows=>Pick(rows,CityOuting.Notice)["Description"]="Archive");
            Reject(rows=>Pick(rows,CityOuting.Held)["RestrictedTo"]=null);
        });
    }

    [Fact]
    public void City_outings_change_hosts_and_topics_after_new_visits_without_a_player_order()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026,10,9));
        var all=world.History.Where(h=>h.Type==CityOuting.Notice).Select(CityOuting.Read).ToArray();
        Assert.Equal(2,all.Length);
        Assert.NotEqual(all[0].Latest,all[1].Latest);
        Assert.NotEqual(all[0].Interest,all[1].Interest);
        Assert.NotEqual(all[0].Crew[0],all[1].Crew[0]);
        Assert.True(all[0].Crew.Intersect(all[1].Crew).Any());
        Assert.False(all[0].Crew.ToHashSet().SetEquals(all[1].Crew));
        Assert.Empty(world.Career!.Commitments);
        Assert.Equal(2,CoastsLoad(world).History.Count(h=>h.Type==CityOuting.Held));
    }

    [Fact]
    public void City_outings_survive_a_career_started_between_notice_and_meeting()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(new DateOnly(2026,9,1));
        var plan=CityOuting.Read(Assert.Single(w.History.Where(h=>h.Type==CityOuting.Notice)));
        sim.BeginPersonalCareer(plan.Crew[0]);
        sim.AdvanceTo(plan.Due);
        Assert.DoesNotContain(plan.Crew[0],sim.NeighbourhoodBulletin()!.Present!);
        Assert.Empty(CoastsLoad(w).Career!.Commitments);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void City_outing_rechecks_residents_and_never_credits_absentees(int moved)
    {
        var (w,sim,plan)=OpenTown();
        foreach(var id in plan.Crew.Take(moved))
            w.Characters[id]=w.Characters[id] with {Locality="Kalinovka"};
        if(moved==2 && Environment.GetEnvironmentVariable("TERRACE_QA_OUTING_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,"away.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        sim.AdvanceTo(plan.Due.AddDays(-1));
        var before=w.Relationships.ToArray();
        sim.AdvanceTo(plan.Due);
        var card=sim.NeighbourhoodBulletin()!;
        Assert.Equal(plan.Crew.Skip(moved),card.Present!);
        Assert.Single(w.History.Where(h=>h.Type==(moved==1?CityOuting.Held:CityOuting.Lapsed)));
        foreach(var who in plan.Crew.Take(moved))
            Assert.Equal(before.Where(r=>r.From==who || r.To==who),w.Relationships.Where(r=>r.From==who || r.To==who));
        if(moved>1) Assert.Equal(before,w.Relationships);
        else
        {
            foreach(var who in card.Present!)
            {
                var old=before.FirstOrDefault(r=>r.From==who && r.To==card.Present!.Single(id=>id!=who));
                var current=w.Relationships.Single(r=>r.From==who && r.To==card.Present!.Single(id=>id!=who));
                Assert.Equal(old?.Trust??0,current.Trust);
                Assert.True(current.IsKnown && current.Affinity>=(old?.Affinity??0));
            }
        }
        Assert.NotNull(CoastsLoad(w));
    }
}
