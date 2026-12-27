using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Recognition_sources_match_paid_publication_and_attended_game_without_office_or_duplicate_credit()
    {
        var (world,sim,game)=ReportStart(false);
        var career=world.Career!;
        Assert.Empty(career.RecognitionSources(world));
        sim.AdvanceTo(game.Date.AddDays(1));
        var visit=career.Trips.Single().OutcomeId!.Value;
        var home=Assert.Single(career.RecognitionSources(world));
        Assert.Equal(RecognitionField.Home,home.Field);
        Assert.Equal(visit,home.Source);
        Assert.Equal(game.Date,home.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"The stand stayed behind to listen.");
        Assert.Single(career.RecognitionSources(world));
        sim.PublishDispatch(game.Id);
        var pub=career.Press!.Reports.Single().Published!;
        var saved=CivicSave(world);
        var actor=saved.Career!;
        var events=actor.RecognitionSources(saved);
        var source=Assert.Single(events,e=>e.Field==RecognitionField.Press);
        Assert.Equal(pub.Id,source.Source);
        Assert.Equal(3,source.BaseValue);
        Assert.Equal(3,actor.Recognition(saved).Press);
        Assert.Equal(6,actor.Reputation);
        var play=CampaignSimulator.ForLivePilot(saved);
        var visible=play.PersonalHistory(Nikita);
        Assert.All(events,e=>Assert.Contains(visible,h=>h.Id==e.Source && h.Date==e.Date));
        Assert.DoesNotContain(saved.Organizations.Values,g=>g.LeaderId==Nikita);
        Assert.DoesNotContain(play.PersonalHistory(Mikhail),h=>h.Id==source.Source);
    }

    [Fact]
    public void Recognition_sources_keep_each_shift_through_the_cap_and_later_loss_of_recent_memory()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var c=world.Career!;
        var year=world.CurrentDate.Year;
        foreach (var _ in Enumerable.Range(0,4))
        {
            sim.DoPersonalActivity(PersonalActionKind.Volunteer);
            sim.AdvanceTo(world.CurrentDate.AddDays(7));
        }
        var entries=c.RecognitionSources(world);
        Assert.Equal(4,entries.Count);
        Assert.Equal(10,c.Recognition(world).Workshop);
        Assert.Equal(20,entries.Sum(row=>row.BaseValue));
        Assert.Equal(c.Activities.Select(a=>a.RecordId).Reverse(),entries.Select(e=>e.Source));
        Assert.DoesNotContain(world.Organizations.Values,g=>g.LeaderId==Nikita);
        var history=world.History.Count;
        var cash=world.PersonalBalance(Nikita);
        Assert.Equal(entries,c.RecognitionSources(world));
        Assert.Equal(history,world.History.Count);
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        foreach (var (elapsed,credit) in new[]{(1,5),(2,2),(3,0)})
        {
            sim.AdvanceTo(new DateOnly(year+elapsed,1,1));
            Assert.Equal(credit,c.Recognition(world).Workshop);
            Assert.Equal(1,c.Recognition(world).Legacy);
            Assert.Equal(credit+1,c.Reputation);
        }
        var restored=CivicSave(world);
        Assert.Equal(entries,restored.Career!.RecognitionSources(restored));
    }
}
