using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Personal_stand_follows_only_the_active_ticket_holder_through_a_reload(bool volunteer)
    {
        var (w,sim,f,g)=HomeDesk();
        if (volunteer) sim.ChooseWelcome(sim.WelcomeDesk(f.Id)!);
        var terms=sim.IntervalOffers(f.Id).First();
        sim.ArrangeInterval(terms);
        var id=terms.Ticket;
        Assert.Null(sim.ReadPersonalStand(Mikhail,id));
        Assert.Null(sim.RememberedBeat(Mikhail,id,StandMoment.Arrival));
        sim.AdvanceTo(f.Date.AddDays(28));
        var state=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(state);
        var events=state.History.ToArray();
        var expenses=state.Transactions.ToArray();
        var ties=state.Relationships.ToArray();
        var stamps=state.PassportStamps.ToArray();
        var fitness=state.Career!.Health;
        var source=play.StandSequence(g,f.Id);
        Assert.NotNull(source.ResultRecord);
        Assert.Null(play.ReadPersonalStand(terms.Peer,id));
        Assert.Null(play.ReadPersonalStand(Mikhail,default));
        play.SetPersonalMode(false);
        Assert.Null(play.ReadPersonalStand(Mikhail,id));
        Assert.Null(play.RememberedBeat(Mikhail,id,StandMoment.Interval));
        play.SetPersonalMode(true);
        Assert.Null(play.RememberedBeat(terms.Peer,id,StandMoment.Interval));
        Assert.Null(play.RememberedBeat(Mikhail,id,StandMoment.OurGoals));
        var encounter = Assert.IsType<MatchMemorySource>(play.RememberedBeat(Mikhail,id,StandMoment.Interval));
        Assert.Equal(MatchMemoryKind.Interval,encounter.Kind);
        Assert.Equal(f.Id,encounter.Fixture);
        Assert.Equal(volunteer ? MatchMemoryKind.Welcome : (MatchMemoryKind?)null,
            play.RememberedBeat(Mikhail,id,StandMoment.Arrival)?.Kind);
        for (int i=0;i<3;i++)
        {
            var review=Assert.IsType<PersonalStand>(play.ReadPersonalStand(Mikhail,id));
            Assert.Equal(g,review.Stand);
            Assert.Equal(terms.Peer,review.Ticket.Interval!.Peer);
            Assert.Equal(IntervalResult.Met,review.Ticket.Interval.End!.Result);
            Assert.Equal(volunteer ? WelcomeResult.Served : (WelcomeResult?)null,review.Ticket.Welcome?.End?.Result);
            Assert.Equal(review.Stamp.HistoryId,review.Ticket.Interval.End.HolderStamp);
            Assert.Equal(source.Beats,review.Sequence.Beats);
            Assert.Equal(source.Conditions,review.Sequence.Conditions);
            Assert.Equal(source.ResultRecord,review.Sequence.ResultRecord);
            Assert.Single(review.Sequence.Beats,b=>b.Moment==StandMoment.Interval);
        }
        Assert.Equal(fitness,state.Career.Health);
        Assert.Equal(events,state.History);
        Assert.Equal(expenses,state.Transactions);
        Assert.Equal(ties,state.Relationships);
        Assert.Equal(stamps,state.PassportStamps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Personal_stand_respects_an_away_ticket_and_a_missed_journey(bool miss)
    {
        var (w,sim,game,_) = AwayStart();
        sim.BookPersonalTrip(game.Id,PersonalTravel.AwayRail);
        if (miss) sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.AdvanceTo(game.Date);
        var restored=CoastsLoad(w);
        var id=restored.Career!.Trips[0].Id;
        var view=CampaignSimulator.ForLivePilot(restored).ReadPersonalStand(Mikhail,id);
        if (miss) Assert.Null(view);
        else
        {
            Assert.NotNull(view);
            Assert.True(view.Sequence.Away);
            Assert.Equal(MatchdayVenue.Away,view.Stamp.Venue);
            Assert.Equal(game.Id,view.Stamp.FixtureId);
            Assert.Equal(restored.Fixtures.Single(f=>f.Id==game.Id).Result!.Value.AwayGoals,view.Sequence.OurGoals);
        }
    }
}
