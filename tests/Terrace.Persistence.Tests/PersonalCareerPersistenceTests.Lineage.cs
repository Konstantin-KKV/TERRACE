using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Archive_lineage_links_two_independent_claimants_to_a_dissolved_host_without_copying_private_history()
    {
        var world=PortClosure();
        var lease=world.NorthportLease!;
        var sim=new CampaignSimulator(world);
        var original=sim.CollectiblesOf(lease.Host).ToArray();
        var first=sim.SponsorHarbour(lease.Visitor,HarbourBid.Dockers);
        var second=sim.SponsorHarbour(lease.Visitor,HarbourBid.Printers);
        var history=world.History.Select(e=>e.Id).ToArray();
        world=CivicSave(world);
        sim=new CampaignSimulator(world);
        foreach(var observer in new[]{lease.Visitor,first.Group,second.Group})
        {
            var archive=sim.Timeline(observer);
            var view=sim.VisibleHistory(observer);
            foreach(var source in new[]{first.Record,second.Record,lease.Ruling!.Id})
            {
                var links=sim.ArchiveLineage(observer,source).ToArray();
                var origin=Assert.Single(links,l=>l.Role==LineageRole.Predecessor);
                Assert.Equal(lease.Host,origin.Group);
                Assert.Equal(new[]{first.Group,second.Group},links.Skip(1).Select(c=>c.Group));
                foreach(var link in links) Assert.True(archive.Matches(link.Anchor,archive.GroupById(link.Group)!));
                var old=new TimelineFilter(archive.GroupById(origin.Group));
                var results=view.Where(e=>old.Includes(e,archive)).ToArray();
                Assert.Contains(results,e=>e.Id==lease.Ruling!.Id);
                Assert.Contains(results,e=>e.Date<lease.Hearing() && e.Type=="CommunityEventResolved");
                Assert.DoesNotContain(results,e=>e.Id==first.Record || e.Id==second.Record);
                Assert.DoesNotContain(results,e=>e.Type=="CommunityEventScheduled");
            }
        }
        Assert.Equal(history,world.History.Select(e=>e.Id));
        Assert.Equal(original,sim.CollectiblesOf(lease.Host));
        Assert.Empty(sim.CollectiblesOf(first.Group));
        Assert.Empty(sim.CollectiblesOf(second.Group));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_LINEAGE_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,"port.json.gz"),compress:true);
    }
}
