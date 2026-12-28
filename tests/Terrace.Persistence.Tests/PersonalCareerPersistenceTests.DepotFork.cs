using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState DepotFork(int seed,bool open)
    {
        var world=CivicPilot.Create(seed);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var third=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        sim.RecruitMember(owner,third);
        var crisis=sim.FollowRegionalCrisis(owner);
        var drive=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,
            open ? CommunityEventScale.Open : CommunityEventScale.Local,new DateOnly(2026,7,7),null);
        sim.AdvanceTo(drive.EventDate);
        var actual=world.CommunityEvents.Single(e=>e.Id==drive.Id).Outcome!;
        Assert.Equal(3,actual.Participants.Count);
        Assert.Equal(!open,actual.Result==CommunityEventResult.Completed);
        sim.ChangeMembershipStatus(owner,third,MembershipStatus.FormerMember);
        sim.AdvanceTo(crisis.HearingOn.AddDays(-7));
        var pending=CivicSave(world);
        return pending;
    }

    [Fact]
    public void DepotFork_same_volunteers_do_not_earn_a_community_endorsement_for_a_failed_drive()
    {
        var shortfall=DepotFork(99,true);
        var local=DepotFork(99,false);
        var owner=local.SelectedOrganizationId!.Value;
        SavePriorities(local,"ready");
        SavePriorities(shortfall,"short");
        Assert.Equal(3,CampaignSimulator.ForLivePilot(local).CrisisHearingEndorsements(owner));
        Assert.Equal(2,CampaignSimulator.ForLivePilot(shortfall).CrisisHearingEndorsements(owner));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void DepotFork_only_prior_delivery_counts_and_filed_minutes_survive_later_departures(int offset)
    {
        var world=CivicPilot.Create(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var third=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        sim.RecruitMember(owner,third);
        var crisis=sim.FollowRegionalCrisis(owner);
        sim.AdvanceTo(crisis.StartsOn);
        sim.SetRegionalCrisisResponse(owner,CrisisResponseKind.PublicHearing);
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,
            crisis.HearingOn.AddDays(offset),null);
        Assert.Null(sim.CrisisHearingDelivery(owner));
        sim.AdvanceTo(crisis.HearingOn);
        var delivery=world.CommunityEvents.Single(e=>e.OrganizationId==owner && e.Kind==CommunityEventKind.Charity).Outcome!;
        Assert.True(delivery.Impact>0);
        Assert.Equal(offset<0,sim.CrisisHearingDelivery(owner)!=null);
        var count=offset<0?4:3;
        Assert.Equal(count,world.EconomicCrises.Single().Hearing!.Endorsements);
        sim.ChangeMembershipStatus(owner,third,MembershipStatus.FormerMember);
        var next=CampaignSimulator.ForLivePilot(CivicSave(world));
        Assert.Equal(count,next.CrisisHearingEndorsements(owner));
        Assert.Equal(offset<0,next.CrisisHearingDelivery(owner)!=null);
    }

    [Fact]
    public void DepotFork_paid_projects_and_public_hearings_diverge_under_independent_civic_reviews()
    {
        var histories=new HashSet<string>();
        foreach(var seed in new[]{18,99,2026})
        {
            WorldState Run(WorldState start,bool petition,bool reload)
            {
                var world=CivicSave(start);
                var owner=world.SelectedOrganizationId!.Value;
                var sim=CampaignSimulator.ForLivePilot(world);
                var crisis=world.EconomicCrises.Single();
                if(petition) sim.SetRegionalCrisisResponse(owner,CrisisResponseKind.PublicHearing);
                if(reload)
                {
                    world=CivicSave(world);
                    sim=CampaignSimulator.ForLivePilot(world);
                }
                sim.AdvanceTo(crisis.HearingOn);
                var decision=world.EconomicCrises.Single();
                bool success=world.CommunityEvents.Single(e=>e.OrganizationId==owner && e.Kind==CommunityEventKind.Charity).Outcome!.Impact>0;
                Assert.Equal(success && petition,decision.Hearing!.Accepted);
                Assert.Equal(!petition?0:success?3:2,decision.Hearing.Endorsements);
                if(reload)
                {
                    world=CivicSave(world);
                    sim=CampaignSimulator.ForLivePilot(world);
                }
                sim.AdvanceTo(new DateOnly(2031,7,1));
                var copy=CivicSave(world);
                Assert.Equal(decision.Hearing,copy.EconomicCrises.Single().Hearing);
                Assert.Equal(start.CivicLife,copy.CivicLife.Take(start.CivicLife.Count));
                var report=copy.CivicOn(FictionalPilot,new DateOnly(2026,10,1))!;
                Assert.Equal(decision.Hearing.Accepted ? 26 : 40,report.Signals.DisruptedDays);
                Assert.Equal(6,copy.CivicLife.Count(p=>p.Country==FictionalPilot));
                return copy;
            }
            var local=DepotFork(seed,false);
            var open=DepotFork(seed,true);
            Assert.Equal(local.CivicLife,open.CivicLife);
            var backed=Run(local,true,false);
            var replay=Run(local,true,true);
            var declined=Run(open,true,true);
            var silent=Run(local,false,true);
            Assert.Equal(backed.CivicLife,replay.CivicLife);
            Assert.Equal(backed.Transactions,replay.Transactions);
            Assert.Equal(backed.IdentifierSequence,replay.IdentifierSequence);
            Assert.Equal(backed.History.Select(h=>h.Id),replay.History.Select(h=>h.Id));
            var first=new DateOnly(2026,10,1);
            var supported=backed.CivicOn(FictionalPilot,first)!;
            var missed=declined.CivicOn(FictionalPilot,first)!;
            var noRequest=silent.CivicOn(FictionalPilot,first)!;
            Assert.True(missed.Signals.Understaffed>supported.Signals.Understaffed);
            Assert.True(supported.Signals.Meetings>missed.Signals.Meetings);
            Assert.NotEqual(noRequest.Mood,supported.Mood);
            Assert.NotEqual(missed.Mood,supported.Mood);
            Assert.Equal(backed.CivicOn(PilotWorldGeography.Norhaven,first),declined.CivicOn(PilotWorldGeography.Norhaven,first));
            string Series(WorldState w)=>string.Join("/",w.CivicLife.Where(p=>p.Country==FictionalPilot).Skip(1)
                .Select(p=>$"{p.Change}-{p.Stability}"));
            Assert.NotEqual(Series(backed),Series(declined));
            if (seed==18) Assert.NotEqual(supported.Change,missed.Change);
            histories.Add(Series(backed));
            Console.WriteLine($"FORK {seed} backed={Series(backed)} short={Series(declined)} silent={Series(silent)} trust={supported.Mood.Trust}/{missed.Mood.Trust}/{noRequest.Mood.Trust}");
        }
        Assert.Equal(3,histories.Count);
    }
}
