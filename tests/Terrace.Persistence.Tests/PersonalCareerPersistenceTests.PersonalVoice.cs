using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,OrganizationId Owner,Fixture First) TwoSingers(string id)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var game=sim.UpcomingMatchdays(owner).First();
        sim.AdvanceTo(game.Date.AddDays(-5));
        sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.PrepareChant(owner,game.Id,id,id==ChantTerms.Echo);
        sim.BeginPersonalCareer(Mikhail);
        Assert.Null(sim.VoiceAt(game.Id));
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        return (ReopenMotion(world),owner,game);
    }

    [Theory]
    [InlineData(ChantTerms.Pulse,false)]
    [InlineData(ChantTerms.Pulse,true)]
    [InlineData(ChantTerms.Echo,false)]
    [InlineData(ChantTerms.Echo,true)]
    public void Personal_voice_is_separate_from_admission_and_resolves_against_actual_attendees(string motif,bool join)
    {
        var (world,owner,game)=TwoSingers(motif);
        if(!join) MotionSlot(world,motif);
        var sim=CampaignSimulator.ForLivePilot(world);
        var original=ReopenMotion(world);
        var baseline=CampaignSimulator.ForLivePilot(original);
        baseline.AdvanceTo(game.Date);
        var ticket=world.Career!.Trips.Single();
        var offer=Assert.IsType<VoiceOffer>(sim.VoiceAt(game.Id));
        Assert.False(offer.Rejoin);
        Assert.Equal(1,offer.Others);
        Assert.Equal(2,offer.Required);
        var cash=world.Organizations[owner].Cash;
        var hours=sim.PersonalHoursBalance(game.Date);
        var books=world.Transactions.ToArray();
        Assert.Throws<InvalidOperationException>(()=>sim.ChooseVoice(offer with {Others=2}));
        sim.ChooseVoice(offer);
        Assert.Throws<InvalidOperationException>(()=>sim.ChooseVoice(offer));
        var page=Assert.Single(sim.PersonalHistory(Mikhail),h=>h.Type==VoiceChoice.Listening);
        Assert.Empty(page.RestrictedTo!);
        Assert.Null(sim.HistoryTextFor(page.Id,owner));
        var w=ReopenMotion(world);
        var live=CampaignSimulator.ForLivePilot(w);
        var again=Assert.IsType<VoiceOffer>(live.VoiceAt(game.Id));
        Assert.True(again.Rejoin);
        if(join)
        {
            live.ChooseVoice(again);
            Assert.Null(live.VoiceAt(game.Id));
            Assert.Throws<InvalidOperationException>(()=>live.ChooseVoice(again));
            var paths=live.PersonalHistory(Mikhail).Where(h=>h.Type is VoiceChoice.Listening or VoiceChoice.Joining);
            Assert.Equal(new[]{VoiceChoice.Joining,VoiceChoice.Listening},paths.Select(p=>p.Type));
        }
        Assert.Equal(cash,w.Organizations[owner].Cash);
        Assert.Equal(hours,live.PersonalHoursBalance(game.Date));
        Assert.Equal(books,w.Transactions);
        live.AdvanceTo(game.Date);
        Assert.Null(live.VoiceAt(game.Id));
        Assert.Throws<InvalidOperationException>(()=>live.ChooseVoice(again));
        var end=ReopenMotion(w);
        var played=end.ChantPlans.Single().Outcome!;
        var group=end.MatchdayPlans.Single(p=>p.OrganizationId==owner && p.FixtureId==game.Id).Outcome!;
        Assert.Contains(Mikhail,group.Attendees);
        Assert.Equal(ticket.Id,end.Career!.Trips.Single().Id);
        Assert.Equal(original.Career!.Trips.Single().Result,end.Career.Trips.Single().Result);
        Assert.Equal(original.Fixtures.Single(f=>f.Id==game.Id).Result,end.Fixtures.Single(f=>f.Id==game.Id).Result);
        Assert.Equal(original.MatchdayPlans.Single(p=>p.OrganizationId==owner && p.FixtureId==game.Id).Outcome!.Attendees,group.Attendees);
        Assert.Equal(join,played.Voices.Contains(Mikhail));
        Assert.Equal(join?2:1,played.Voices.Count);
        Assert.Equal(join?ChantPerformance.Coordinated:ChantPerformance.Fragmented,played.Performance);
        Assert.Equal(join,original.ChantPlans.Single().Outcome!.CrowdIntensity==played.CrowdIntensity);
        Assert.DoesNotContain(end.History.Single(h=>h.Id==played.HistoryId).RelatedEntityIds,v=>v==Mikhail.Value);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(end,j=>j["FormatVersion"]=288,289));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(end,j=>j["PersonalCareer"]!["Trips"]![0]!["Voice"]!["Chosen"]="2026-07-11",289));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(end,j=>j["PersonalCareer"]!["Trips"]![0]!["Voice"]=null,289));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(end,j=>j["ChantPlans"]![0]!["Outcome"]!["Voices"]![0]=Guid.Empty,289));
        live.AdvanceTo(game.Date.AddYears(5));
        var past=ReopenMotion(w);
        Assert.Equal(played.Voices,past.ChantPlans.Single(c=>c.FixtureId==game.Id).Outcome!.Voices);
    }

    [Fact]
    public void Personal_voice_cannot_add_a_seat_or_create_a_chorus()
    {
        var (w,sim,game,owner)=HomeDesk();
        Assert.Null(sim.VoiceAt(game.Id));
        Assert.Empty(w.ChantPlans);
    }
}
