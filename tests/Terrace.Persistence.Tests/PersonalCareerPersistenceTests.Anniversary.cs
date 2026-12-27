using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState FirstBirthday()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var parent=world.SelectedOrganizationId!.Value;
        var aida=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var vera=CampaignFactory.PilotVeraId;
        Assert.Null(FoundingDay.For(world,parent));
        sim.NominateCandidate(parent,vera);
        Assert.True(sim.SeekRecommendation(parent,vera,aida));
        sim.AdmitCandidate(parent,vera);
        Assert.True(sim.FoundBranch(parent,BranchPolicy.Kalinovka,vera,BranchAutonomy.SelfGoverning));
        var site=world.RegionalBranches.Single();
        world.SelectOrganization(site.BranchOrganizationId);
        Assert.Empty(sim.AnniversaryOptions(site.BranchOrganizationId));
        sim.AdvanceTo(site.FoundedOn.AddYears(1).AddDays(-7));
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Anniversary_keeps_one_dated_bill_and_counts_actual_volunteers(bool food,bool withdraw)
    {
        var w=FirstBirthday();
        var sim=CampaignSimulator.ForLivePilot(w);
        var id=w.SelectedOrganizationId!.Value;
        var group=w.Organizations[id];
        var offers=sim.AnniversaryOptions(id);
        Assert.True(offers.Count==2,$"Found {offers.Count} on {w.CurrentDate} with {group.Cash} for {group.LeaderId}, {group.Members.Count} registered");
        var first=offers.Single(o=>o.Kind==(food?CommunityEventKind.Charity:CommunityEventKind.Culture));
        var cash=group.Cash;
        var entries=w.History.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversary(first with { Cost=1 }));
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversary(first with { Volunteers=Guid.Empty }));
        Assert.Equal(entries,w.History.Count);
        if(!food && Environment.GetEnvironmentVariable("TERRACE_QA_ANNIVERSARY_OUT") is { } folder)
            new JsonCampaignStore().Save(w,Path.Combine(folder,"first.json.gz"),compress:true);
        var session=sim.BookAnniversary(first);
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversary(offers.Last()));
        Assert.Equal(cash-first.Cost,w.Organizations[id].Cash);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Empty(sim.AnniversaryOptions(id));
        if(withdraw)
            foreach(var who in w.Organizations[id].Members.Keys.Where(c=>c!=first.Organizer).ToArray())
                sim.ChangeMembershipStatus(id,who,MembershipStatus.InactiveMember);
        sim.AdvanceTo(session.EventDate);
        var restored=CoastsLoad(w);
        var entry=Assert.Single(CampaignSimulator.ForLivePilot(restored).Anniversaries(id));
        Assert.Equal(first.Origin.Founded.AddYears(1),entry.Birthday);
        var outcome=entry.Session.Outcome!;
        Assert.Equal(withdraw?CommunityEventResult.Understaffed:CommunityEventResult.Completed,outcome.Result);
        Assert.Equal(!withdraw,restored.Collectibles.Any(c=>c.SourceEventId==session.Id));
        Assert.Single(restored.Transactions,t=>t.Id==session.TransactionId && t.Amount==-first.Cost);
    }

    [Theory]
    [InlineData("place")]
    [InlineData("day")]
    [InlineData("author")]
    [InlineData("scope")]
    public void Anniversary_rejects_rewritten_contracts(string field)
    {
        var world=FirstBirthday();
        var sim=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var offer=sim.AnniversaryOptions(id).First();
        var booked=sim.BookAnniversary(offer);
        var bill=world.History.Single(AnniversaryOffer.Tagged);
        switch(field)
        {
            case "day": world.CommunityEvents[^1]=booked with { EventDate=booked.EventDate.AddDays(1) }; break;
            case "place": world.CommunityEvents[^1]=booked with { Venue="Changed room" }; break;
            case "author":
                var ids=bill.RelatedEntityIds.ToArray();
                ids[5]=world.Characters.Keys.First(c=>c!=offer.Organizer).Value;
                world.History[world.History.IndexOf(bill)]=bill with { RelatedEntityIds=ids };
                break;
            case "scope": world.History[world.History.IndexOf(bill)]=bill with { RestrictedTo=null }; break;
        }
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(world));
    }

    [Fact]
    public void Anniversary_year_five_is_a_choice_and_never_charges_on_its_own()
    {
        var world=FirstBirthday();
        var sim=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var offer=sim.AnniversaryOptions(id).First();
        var first=sim.BookAnniversary(offer);
        var fifth=offer.Origin.Founded.AddYears(5);
        sim.AdvanceTo(fifth.AddDays(-31));
        Assert.Empty(sim.AnniversaryOptions(id));
        sim.AdvanceTo(fifth.AddDays(-30));
        var repeat=sim.AnniversaryOptions(id);
        Assert.NotEmpty(repeat);
        Assert.Equal(fifth,repeat.First().Date);
        Assert.Single(sim.Anniversaries(id));
        var second=sim.BookAnniversary(repeat.Last());
        sim.AdvanceTo(fifth.AddDays(8));
        var copy=CoastsLoad(world);
        var log=CampaignSimulator.ForLivePilot(copy).Anniversaries(id).ToArray();
        Assert.Equal([first.Id,second.Id],log.Select(e=>e.Session.Id));
        Assert.All(log,e=>Assert.NotNull(e.Session.Outcome));
        Assert.Equal(fifth.AddYears(5),offer.Origin.Next(copy.CurrentDate));
    }

    [Fact]
    public void Anniversary_leap_days_use_the_original_charter()
    {
        var start=new DateOnly(2028,2,29);
        var origin=new FoundingDay(default,start,default);
        Assert.Equal(new DateOnly(2029,2,28),origin.Next(start));
        Assert.Equal(new DateOnly(2033,2,28),origin.Next(new(2029,3,8)));
        Assert.Equal(new DateOnly(2048,2,29),origin.Next(new(2044,1,1)));
        Assert.Null(origin.Next(DateOnly.MaxValue));
    }
}
