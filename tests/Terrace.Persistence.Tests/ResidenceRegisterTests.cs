using System.Diagnostics;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class ResidenceRegisterTests
{
    private static readonly CityId Town=DepotPlacement.Origin, City=DepotPlacement.Destination;
    private static ResidenceRegister Check(WorldState world)
    {
        var summary=ResidenceRegister.Read(world);
        Assert.Equal(0,summary.Unplaced);
        Assert.Equal(world.Characters.Count,summary.Residents.Values.Sum());
        Assert.Equal(summary.Flows.Sum(f=>f.Count),summary.Residents.Keys.Sum(id=>summary.Changes(id).In));
        Assert.Equal(summary.Flows.Sum(f=>f.Count),summary.Residents.Keys.Sum(id=>summary.Changes(id).Out));
        return summary;
    }

    [Fact]
    public void The_January_register_keeps_last_years_departure_and_counts_the_return_only_once()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var original=Check(world);
        sim.AdvanceTo(new DateOnly(2026,12,1));
        var dispute=sim.FollowRegionalCrisis(world.SelectedOrganizationId!.Value);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var abroad=Check(world);
        Assert.Equal(original.Residents[City]+1,abroad.Residents[City]);
        Assert.Equal(2,abroad.Residents[Town]);
        Assert.Equal((0,1),abroad.Changes(Town,2026));
        Assert.Equal((0,0),abroad.Changes(Town,2027));
        sim.AdvanceTo(dispute.EndsOn);
        var back=Check(world);
        Assert.Equal((1,1),back.Changes(Town));
        Assert.Equal((0,1),back.Changes(City,2027));
        Assert.Equal(3,back.Residents[Town]);
        Assert.Equal(2,back.Flows.Count);
    }

    [Fact]
    public void The_register_uses_only_distinct_public_intakes_and_keeps_their_original_year()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2028,10,1));
        var arrival=world.History.First(e=>e.Type==SupporterIntake.HistoryType &&
            e.RelatedEntityIds.Contains(DepotPlacement.Club.Value));
        var index=world.History.IndexOf(arrival);
        var original=Check(world);
        Assert.Equal(2,original.NewAdults(City));
        Assert.Equal(1,original.NewAdults(City,2027,2027));
        Assert.Equal(0,original.NewAdults(Town));
        world.History[index]=arrival with { RestrictedTo=[world.SelectedOrganizationId!.Value] };
        Assert.Equal(1,Check(world).NewAdults(City));
        world.History[index]=arrival;
        world.History.Add(arrival);
        Assert.Equal(2,Check(world).NewAdults(City));
        Assert.Equal(original.Flows,Check(world).Flows);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    public void A_century_of_adult_arrivals_does_not_inflate_recorded_movement(int seed)
    {
        var world=CivicPilot.Create(seed,coast:CoastStart.Application);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=world.CurrentDate;
        var clock=Stopwatch.StartNew();
        sim.FollowRegionalCrisis(group);
        var folder=Directory.CreateTempSubdirectory("terrace-register-");
        try
        {
            foreach (var years in new[]{1,5,10,25,50,100})
            {
                clock.Restart();
                sim.AdvanceTo(start.AddYears(years));
                var step=clock.Elapsed.TotalMilliseconds;
                var before=world.IdentifierSequence;
                var measured=Check(world);
                clock.Restart();
                for (int i=0;i<32;i++) ResidenceRegister.Read(world);
                var elapsed=clock.Elapsed.TotalMilliseconds/32;
                Assert.Equal(before,world.IdentifierSequence);
                Assert.Equal((1,1),measured.Changes(Town));
                Assert.Equal(3,measured.Residents[Town]);
                Assert.Equal(2,measured.Flows.Count);
                var file=Path.Combine(folder.FullName,"case.json");
                var store=new JsonCampaignStore();
                store.Save(world,file,compress:true);
                var saved=new FileInfo(file).Length;
                var entries=world.History.Count;
                world=store.Load(file);
                Assert.Equal(entries,world.History.Count);
                Assert.Equal(years+1,world.CoastAgreements.Count);
                var restored=Check(world);
                Assert.Equal(measured.Flows,restored.Flows);
                Assert.Equal(years-1,restored.NewAdults(City));
                Assert.Equal(Math.Min(years-1,4),restored.NewAdults(City,world.CurrentDate.Year-4));
                Assert.Equal(world.History.Count(e=>e.Type==SupporterIntake.HistoryType),
                    world.Cities.Keys.Sum(id=>restored.NewAdults(id)));
                Assert.Equal(measured.NewAdults(City),restored.NewAdults(City));
                Assert.Equal(measured.Residents.OrderBy(r=>r.Key.Value),restored.Residents.OrderBy(r=>r.Key.Value));
                Assert.True(world.Organizations.ContainsKey(group));
                sim=CampaignSimulator.ForLivePilot(world);
                Console.WriteLine(FormattableString.Invariant($"ROLL seed={seed} years={years} people={world.Characters.Count} events={entries} groups={world.Organizations.Count} bytes={saved} step_ms={step:F2} read_ms={elapsed:F4}"));
            }
        }
        finally { folder.Delete(recursive:true); }
    }
}
