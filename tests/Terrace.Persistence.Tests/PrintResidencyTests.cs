using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PrintResidencyTests
{
    private static WorldState Load(WorldState world,bool reject=false)
    {
        var dir=Directory.CreateTempSubdirectory("terrace-table-");
        try
        {
            var store=new JsonCampaignStore();
            var path=Path.Combine(dir.FullName,"case.json");
            store.Save(world,path,compress:true);
            if (reject)
            {
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
                return world;
            }
            var restored=store.Load(path);
            var copy=Path.Combine(dir.FullName,"restored.json");
            store.Save(restored,copy,compress:true);
            Assert.Equal(File.ReadAllBytes(path),File.ReadAllBytes(copy));
            return restored;
        }
        finally {dir.Delete(recursive:true);}
    }

    private static WorldState Cross(bool travel=true,CoastStart contact=CoastStart.Partnership)
    {
        var world=CivicPilot.Create(15,coast:contact);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var offer=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        Assert.Null(sim.PrintStayOffer(group));
        if (travel) sim.ConfirmMatchdayPlan(group,offer.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var date=world.Fixtures.Single(f=>f.Id==offer.FixtureId).Date;
        sim.AdvanceTo(date.AddDays(6));
        Assert.Null(sim.PrintStayOffer(group));
        sim.AdvanceTo(date.AddDays(7));
        return Load(world);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_artist_decides_from_two_separate_shared_evenings_not_the_accommodation_payment(int nights)
    {
        var world=Cross();
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var initial=world.Organizations[host];
        var guest=PrintResidency.Guest;
        var place=sim.PrintStayOffer(host)!;
        Assert.NotNull(place);
        Assert.Throws<InvalidOperationException>(()=>sim.HostPrintGuest(place with { Crossing=default }));
        var stay=sim.HostPrintGuest(place);
        Assert.Equal(initial.Cash-90,world.Organizations[host].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.HostPrintGuest(place));
        Assert.Equal("Moscow",world.Characters[guest].Locality);
        Assert.Equal((0,1),ResidenceRegister.Read(world).Changes(PrintResidency.Port));
        Assert.Empty(stay.Work(world));
        for (int i=0;i<nights;i++)
        {
            world=Load(world);
            sim=CampaignSimulator.ForLivePilot(world);
            var next=sim.NextSharedEvening(host)!;
            Assert.NotNull(next);
            Assert.Equal(3,next.ExpectedParticipants);
            var booking=sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
            Assert.Equal(35,booking.Cost);
            Assert.Null(sim.NextSharedEvening(host));
            sim.AdvanceTo(next.Date);
            var dinner=stay.Work(world).Last();
            Assert.Equal(next.EstimatedImpact,dinner.Outcome!.Impact);
            Assert.Contains(guest,dinner.Outcome.Participants);
            Assert.Equal(3,dinner.Outcome.Participants.Count);
            Assert.NotNull(dinner.Outcome.CollectibleId);
            if (i==0)
            {
                var soon=sim.PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date.AddDays(2));
                Assert.Equal(2,soon.ExpectedParticipants);
                Assert.Equal(3,next.EstimatedImpact-soon.EstimatedImpact);
            }
        }
        sim.AdvanceTo(stay.ReviewOn().AddDays(-1));
        Assert.Null(world.PrintStay!.Decision);
        world=Load(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(stay.ReviewOn());
        world=Load(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var settled=nights==2;
        Assert.Equal(settled,world.PrintStay!.Settled);
        Assert.Equal(settled ? "Moscow":null,world.Characters[guest].Locality);
        Assert.Equal(PrintResidency.Athletic,world.Characters[guest].ClubAffinity);
        Assert.DoesNotContain(guest,world.Organizations[host].Members.Keys);
        Assert.Contains(guest,world.Organizations[PrintResidency.Assembly].Members.Keys);
        Assert.Equal(settled ? (0,1):(1,1),ResidenceRegister.Read(world).Changes(PrintResidency.Port));
        var end=Assert.Single(world.History,h=>h.Type==(settled ? PrintResidency.Stayed:PrintResidency.Left));
        Assert.Equal(nights+3,end.RelatedEntityIds.Count);
        Assert.Single(world.Transactions,t=>t.Category==PrintResidency.Account);
        Assert.Null(sim.PrintStayOffer(host));
        if (settled)
        {
            var next=sim.NextSharedEvening(host)!;
            sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
            sim.AdvanceTo(next.Date);
            Assert.Null(sim.NextSharedEvening(host));
            Assert.Equal(3,stay.Work(Load(world)).Length);
        }
        else Assert.Null(sim.NextSharedEvening(host));
    }

    [Fact]
    public void Neither_an_empty_visit_nor_a_short_term_permit_entitles_a_group_to_house_a_guest()
    {
        foreach (var world in new[]{Cross(false),Cross(true,CoastStart.Application)})
        {
            Assert.Null(CampaignSimulator.ForLivePilot(world).PrintStayOffer(world.SelectedOrganizationId!.Value));
            Assert.Null(world.PrintStay);
            Assert.Null(world.Characters[PrintResidency.Guest].Locality);
        }
    }

    [Fact]
    public void A_grant_cannot_be_forged_extended_or_converted_to_early_settlement()
    {
        var world=Cross();
        var run=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var stay=run.HostPrintGuest(run.PrintStayOffer(host)!);
        foreach (var fake in new[]{stay with { Crossing=default },stay with { Settled=true },stay with { Arrival=stay.Arrival.AddDays(1) },
            stay with { Charge=Guid.Empty },stay with { Accord=default }})
        {
            world.PrintStay=fake;
            Load(world,true);
        }
        world.PrintStay=stay;
        run.AdvanceTo(stay.ReviewOn());
        world.History.RemoveAll(h=>h.Type==PrintResidency.Left);
        Load(world,true);
    }
}
