using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Archive_timeline_keeps_four_contexts_and_scoped_access_after_loading()
    {
        var world=AnniversaryDesk(false);
        var sim=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var night=sim.AnniversaryOptions(id).First();
        var programme=sim.AnniversaryIssue(night,"First train","We met at the railway club.")!;
        var session=sim.BookAnniversaryProgramme(programme);
        sim.AdvanceTo(session.EventDate);
        world=CoastsLoad(world);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_TIMELINE_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,"reading.json.gz"),compress:true);
        sim=CampaignSimulator.ForLivePilot(world);
        var archive=sim.Timeline(id);
        var report=world.History.Single(e=>e.Type==AnniversaryEdition.Shown);
        var linked=archive.Context(report.Id).ToArray();
        Assert.Equal(4,linked.Length);
        Assert.Contains(linked,s=>s.Domain==TimelineDomain.Person && s.Id==night.Organizer.Value);
        Assert.Contains(linked,s=>s.Domain==TimelineDomain.Group && s.Id==id.Value);
        Assert.Contains(linked,s=>s.Domain==TimelineDomain.Club && s.Id==world.Organizations[id].ClubId.Value);
        Assert.Contains(linked,s=>s.Domain==TimelineDomain.City && s.Name=="Kalinovka");
        var person=linked.Single(s=>s.Domain==TimelineDomain.Person);
        var filter=new TimelineFilter(person,FanzineCatalog.HistoryType,true);
        var result=Assert.Single(sim.VisibleHistory(id),e=>filter.Includes(e,archive));
        Assert.Equal(night.AsOf,result.Date);
        Assert.True(archive.Matches(session.SchedulingHistoryId,person));
        var parent=world.RegionalBranches.Single().ParentId;
        var elsewhere=sim.Timeline(parent);
        Assert.Empty(elsewhere.Context(report.Id));
        Assert.Empty(elsewhere.Context(result.Id));
        Assert.Empty(elsewhere.Context(session.SchedulingHistoryId));
        Assert.False(filter.Includes(result,elsewhere));
    }

    [Fact]
    public void Archive_timeline_follows_historical_ground_and_never_uses_an_address_or_a_mention_as_evidence()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        var id=w.SelectedOrganizationId!.Value;
        var fixture=w.Fixtures.First(f=>w.GroundIdOf(f)!=null);
        var person=w.Characters.Values.First();
        var record=new HistoricalEvent(new(w.NextDeterministicGuid()),w.CurrentDate,"FixtureReminder",
            person.Name,[id.Value,fixture.Id.Value]) { RestrictedTo=[id] };
        var sealedVote=new HistoricalEvent(new(w.NextDeterministicGuid()),w.CurrentDate,"BallotCount",
            "The ballot was counted.",[id.Value,person.Id.Value]) { RestrictedTo=[id] };
        w.History.Add(record);
        w.History.Add(sealedVote);
        var index=sim.Timeline(id);
        Assert.Contains(index.Context(record.Id),s=>s.Domain==TimelineDomain.City &&
            s.Id==w.Venues[w.GroundIdOf(fixture)!.Value].CityId.Value);
        Assert.Contains(index.Context(record.Id),s=>s.Domain==TimelineDomain.Fixture && s.Id==fixture.Id.Value && s.Day==fixture.Date);
        Assert.DoesNotContain(index.Context(record.Id),s=>s.Domain==TimelineDomain.Person);
        Assert.DoesNotContain(index.Context(sealedVote.Id),s=>s.Domain is TimelineDomain.Person or TimelineDomain.City);
    }

    [Fact]
    public void Archive_timeline_date_ranges_are_distinct_from_ordinary_search()
    {
        Assert.Null(TimelineFilter.Interval("Depot..news"));
        Assert.Null(TimelineFilter.Interval("2027-02-29..2028-03-01"));
        var range=TimelineFilter.Interval("2028-02-29..2030-07-01")!.Value;
        Assert.Equal(new DateOnly(2028,2,29),range.Start);
        Assert.Equal(new DateOnly(2030,7,1),range.End);
    }
}
