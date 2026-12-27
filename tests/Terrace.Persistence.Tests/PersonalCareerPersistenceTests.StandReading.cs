using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void StandReading_binds_each_circuit_to_its_own_examples_and_opening_rules()
    {
        foreach(var key in StandTerms.All.Select(b=>b.Circuit).Append(CircuitStarts.Belarus).Append(CircuitStarts.Germany))
        {
            var w=CircuitStarts.CreateCountry(key,99,null);
            var sim=CampaignSimulator.ForLivePilot(w);
            var clubs=w.Organizations.Values.Where(g=>w.RegisterFor(g.ClubId)?.Key==key).ToArray();
            Assert.NotEmpty(clubs);
            foreach(var group in clubs)
            {
                var note=Assert.IsType<StandReading>(sim.ReadStand(group.Id));
                Assert.Equal(key,note.Register.Key);
                Assert.NotNull(note.Register.Schedule);
                Assert.Equal(note.Register.AssociationOn(group.ClubId,note.Register.Epoch),note.Association);
                Assert.NotEmpty(note.Languages);
                Assert.True((note.Table!=null)^(note.Editorial!=null));
                Assert.Equal(note.Table!=null,note.Reference!=null);
                var other=note.Example!.Value;
                Assert.Equal(key,w.RegisterFor(w.Organizations[other].ClubId)!.Key);
                if(NeighbourhoodVoices.Subject(w,group.Id)!=null || EditorialRegister.Context(w,group.Id)!=null)
                    Assert.Equal(group.Id,other);
                if(group.Id!=w.SelectedOrganizationId) Assert.Null(sim.NextStoryEvening(group.Id));
                Assert.Null(note.Origin);
                Assert.Equal(0,note.Meetings);
            }
            if(key==CircuitStarts.Belarus) SavePriorities(w,"berezina");
        }
        var original=CircuitStarts.Create(99,false,RegionalCircuitCampaign.CustomsHouseStand);
        var fictional=CampaignSimulator.ForLivePilot(original).ReadStand(RegionalCircuitCampaign.CustomsHouseStand)!;
        Assert.Null(fictional.Example);
        Assert.Null(fictional.Reference);
        Assert.Null(fictional.Editorial);
        SavePriorities(original,"port");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandReading_keeps_the_source_and_shows_the_actual_successor_or_gap_after_five_years(bool invite)
    {
        var world=OldProgramme();
        var sim=CampaignSimulator.ForLivePilot(world);
        var first=sim.ReadStand(KemerTable)!;
        sim.AdvanceTo(new DateOnly(2031,7,10));
        if(invite) sim.ChangeMembershipStatus(KemerTable,AtKemer(world,2),MembershipStatus.RegularMember);
        var note=sim.ReadStand(KemerTable)!;
        Assert.Equal(2,note.Meetings);
        Assert.NotNull(note.Origin);
        Assert.Equal(first.Origin!.Id,note.Origin.Id);
        Assert.Equal(first.Reference,note.Reference);
        var checkpoint=(world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        var plan=Assert.IsType<EveningDraft>(sim.NextStoryEvening(KemerTable));
        Assert.Null(sim.NextStoryEvening(KemerTable,CommunityEventScale.Open));
        Assert.Equal(checkpoint,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        Assert.Equal(invite?StoryStage.HandedOn:StoryStage.Dormant,plan.Preview.Lineage!.Stage);
        SavePriorities(world,invite?"handoff":"gap");
        var done=sim.ScheduleCommunityEvent(KemerTable,CommunityEventKind.Culture,plan.Scale,
            plan.Preview.Date,plan.Funding.FundId);
        Assert.Null(sim.NextStoryEvening(KemerTable));
        sim.AdvanceTo(done.EventDate);
        var loaded=CampaignSimulator.ForLivePilot(CivicSave(world)).ReadStand(KemerTable)!;
        Assert.Equal(first.Origin.Id,loaded.Origin?.Id);
        Assert.Equal(3,loaded.Meetings);
        Assert.Equal(plan.Preview.Lineage,loaded.Last!.Outcome!.Lineage);
        Assert.Equal(invite?8:4,loaded.Last.Outcome.Impact);
    }

    [Theory]
    [InlineData(CommunityEventScale.Local)]
    [InlineData(CommunityEventScale.Open)]
    public void StandReading_two_quotes_only_charge_the_chosen_valid_evening(CommunityEventScale scale)
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,99,KemerTable);
        var sim=CampaignSimulator.ForLivePilot(world);
        var cash=world.Organizations[KemerTable].Cash;
        var small=Assert.IsType<EveningDraft>(sim.NextStoryEvening(KemerTable));
        var large=Assert.IsType<EveningDraft>(sim.NextStoryEvening(KemerTable,CommunityEventScale.Open));
        Assert.Equal(35m,small.Preview.Cost);
        Assert.Equal(52.5m,large.Preview.Cost);
        Assert.True(large.Preview.EstimatedImpact>small.Preview.EstimatedImpact);
        Assert.Equal(cash,world.Organizations[KemerTable].Cash);
        if(scale==CommunityEventScale.Open) SavePriorities(world,"open");
        var chosen=scale==CommunityEventScale.Open?large:small;
        var booked=sim.ScheduleCommunityEvent(KemerTable,CommunityEventKind.Culture,scale,chosen.Preview.Date,chosen.Funding.FundId);
        Assert.Equal(cash-chosen.Preview.Cost,world.Organizations[KemerTable].Cash);
        sim.AdvanceTo(booked.EventDate);
        var after=CampaignSimulator.ForLivePilot(CivicSave(world)).ReadStand(KemerTable)!;
        Assert.Equal(chosen.Preview.EstimatedImpact,after.Last!.Outcome!.Impact);
        Assert.Equal(1,after.Meetings);
    }
}
