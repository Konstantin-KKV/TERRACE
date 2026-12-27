using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void InterviewSlot(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_INTERVIEW_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,name+".json.gz"),compress:true);
    }

    [Fact]
    public void Stand_interviews_preserve_conflicting_accounts_and_reject_rewritten_extracts()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        var match=sim.UpcomingMatchdays(group).First();
        sim.ConfirmMatchdayPlan(group,match.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(match.Date);
        var plan=world.MatchdayPlans.Single(p=>p.FixtureId==match.Id && p.OrganizationId==group);
        var fact=plan.Outcome!.HistoryId;
        var report=world.History.First(e=>e.Id==fact);
        Assert.Empty(sim.StandInterviewOffers(group,fact));
        sim.AdvanceTo(match.Date.AddDays(7));
        var offers=sim.StandInterviewOffers(group,fact);
        Assert.True(offers.Select(o=>o.Entry.Speaker).Distinct().Count()>=2);
        Assert.DoesNotContain(offers,o=>o.Entry.Focus==ReadingFocus.Access);
        var start=offers.First(o=>o.Entry.Focus==ReadingFocus.Together);
        var balance=world.Organizations[group].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.FileStandInterview(start,false));
        Assert.Throws<InvalidOperationException>(()=>sim.FileStandInterview(start with { Memory=start.Memory with { Summary="Changed" } },true));
        Assert.Equal(balance,world.Organizations[group].Cash);
        InterviewSlot(world,"home");
        var first=sim.FileStandInterview(start,true);
        Assert.Empty(sim.StandInterviewOffers(group,fact));
        Assert.Equal(balance-StandInterview.Cost,world.Organizations[group].Cash);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var alternative=sim.StandInterviewOffers(group,fact).First(o=>o.Entry.Focus==ReadingFocus.Expense);
        Assert.NotEqual(start.Entry.Speaker,alternative.Entry.Speaker);
        Assert.Equal(first.Id,alternative.Entry.Previous);
        InterviewSlot(world,"another");
        var second=sim.FileStandInterview(alternative,true);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var pages=sim.StandAccounts(group,fact);
        Assert.Equal([first.Id,second.Id],pages.Select(p=>p.Paper));
        Assert.Equal(report.Description,world.History.Single(e=>e.Id==fact).Description);
        Assert.Null(sim.HistoryTextFor(first.Id,world.Organizations.Keys.First(id=>id!=group)));
        var source=world.Memories.FindIndex(m=>m.Id==start.Memory.Id);
        world.Memories[source]=start.Memory with { Summary="Other words" };
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(world));
    }

    [Fact]
    public void Stand_interviews_respect_distrust_and_cannot_be_promoted_to_public_testimony()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        var match=sim.UpcomingMatchdays(group).First();
        sim.ConfirmMatchdayPlan(group,match.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(match.Date.AddDays(8));
        var fact=world.MatchdayPlans.Single(p=>p.FixtureId==match.Id && p.OrganizationId==group).Outcome!.HistoryId;
        var source=sim.StandInterviewOffers(group,fact).First(o=>o.Entry.Speaker!=o.Entry.Editor);
        var value=world.Organizations[group].Cash;
        sim.SetRelationship(new(source.Entry.Speaker,source.Entry.Editor,-30,0,true));
        Assert.Throws<InvalidOperationException>(()=>sim.FileStandInterview(source,true));
        Assert.Equal(value,world.Organizations[group].Cash);
        sim.SetRelationship(new(source.Entry.Speaker,source.Entry.Editor,45,20,true));
        var page=sim.FileStandInterview(sim.StandInterviewOffers(group,fact).First(o=>o.Entry.Speaker==source.Entry.Speaker),true);
        world.History[world.History.IndexOf(page)]=page with {RestrictedTo=null};
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(world));
    }

    [Fact]
    public void Stand_interviews_can_credit_a_retired_witness_without_putting_them_back_on_duty()
    {
        var w=CampaignFactory.CreateNewCampaign(2026);
        var group=w.SelectedOrganizationId!.Value;
        w.SelectOrganization(w.Organizations.Keys.Single(id=>id!=group));
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(new(Guid.Parse("30000000-0000-0000-0000-000000000004")),CareerOpening.Regular);
        sim.AdvanceTo(new DateOnly(2075,7,1));
        sim.SetPersonalMode(false);
        w.SelectOrganization(group);
        var retired=w.History.Last(h=>h.Type==SeasonOffice.Retired && h.RelatedEntityIds.First()==group.Value);
        var fact=new EventId(retired.RelatedEntityIds.ElementAt(3));
        var person=new CharacterId(retired.RelatedEntityIds.ElementAt(1));
        Assert.Equal(MembershipStatus.InactiveMember,w.Organizations[group].Members[person]);
        var offers=sim.StandInterviewOffers(group,fact);
        Assert.True(offers.Any(o=>o.Entry.Speaker==person),$"{offers.Count} offers, cash {w.Organizations[group].Cash}, leader {w.Organizations[group].LeaderId}");
        var offer=offers.First(o=>o.Entry.Speaker==person);
        Assert.Equal(retired.Id,offer.Entry.Retirement);
        InterviewSlot(w,"retired");
        sim.FileStandInterview(offer,true);
        var copy=CoastsLoad(w);
        Assert.Equal(MembershipStatus.InactiveMember,copy.Organizations[group].Members[person]);
        Assert.Equal(offer.Entry,Assert.Single(CampaignSimulator.ForLivePilot(copy).StandAccounts(group,fact)).Entry);
    }
}
