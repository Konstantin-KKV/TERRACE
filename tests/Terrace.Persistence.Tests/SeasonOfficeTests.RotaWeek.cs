using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class SeasonOfficeTests
{
    private static (WorldState World, Fixture Away, CharacterId Contact) FirstTravelWeek()
    {
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        foreach (var game in sim.UpcomingMatchdays(id).ToArray()) Visit(world, sim, game);
        sim.AdvanceTo(new DateOnly(2028,7,1));
        var lead = sim.AvailableDelegates(id).First();
        var away = sim.UpcomingMatchdays(id).First(f => f.AwayClubId == world.Organizations[id].ClubId);
        sim.SetTravelDelegate(id,lead);
        return (world,away,lead);
    }

    [Theory]
    [InlineData(CrewTask.Dispatch, 3, 0, SeasonOffice.OnShift)]
    [InlineData(CrewTask.Table, 3, 2, SeasonOffice.Delivered)]
    [InlineData(CrewTask.Dispatch, 6, 0, SeasonOffice.OnShift)]
    [InlineData(CrewTask.Dispatch, 7, 4, SeasonOffice.Delivered)]
    public void RotaWeek_for_a_working_coordinator(CrewTask task,int lead,int contacts,string result)
    {
        var (world,away,person) = FirstTravelWeek();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var prior = sim.TravelWorkload(id,away.Id);
        Assert.Equal(4,prior.LeadExtra);
        var day = away.Date.AddDays(-lead);
        var meeting = sim.ScheduleCommunityEvent(id,CommunityEventKind.Charity,CommunityEventScale.Local,day,null);
        var jobs = sim.CrewOffers(meeting.Id);
        var selected = jobs.Single(c => c.Job.Worker == person && c.Job.Task == task);
        var before = (world.History.Count,world.Transactions.Count,world.Organizations[id].Cash);
        var quote = sim.TravelEffect(selected);
        if (lead==7) Assert.Null(quote);
        else
        {
            Assert.NotNull(quote);
            Assert.Equal(contacts,quote.NewContacts);
            Assert.Equal(4,quote.PreviousContacts);
            Assert.Equal(quote.Before,quote.After); // The committee can accommodate all nine.
        }
        Assert.Equal(before,(world.History.Count,world.Transactions.Count,world.Organizations[id].Cash));
        sim.AssignCrew(selected);
        var booked = sim.TravelWorkload(id,away.Id);
        Assert.Equal(result,booked.Result);
        Assert.Equal(contacts,booked.LeadExtra);
        Assert.Equal(prior.Council,booked.Council);
        sim.SetTravelDelegate(id,null);
        sim.SetTravelDelegate(id,person);
        Assert.Equal(booked,sim.TravelWorkload(id,away.Id));
        var copy = Reload(world);
        var play = CampaignSimulator.ForLivePilot(copy);
        Assert.Equal(booked,play.TravelWorkload(id,away.Id));
        var price = play.PreviewMatchdayOptions(id,away.Id).Single(q=>q.Option.Id==MatchdayPlanCatalog.AwayFleet);
        var paid = play.ConfirmMatchdayPlan(id,away.Id,price.Option.Id);
        play.AdvanceTo(away.Date);
        Assert.Contains(person,copy.CommunityEvents.Single(e => e.Id == meeting.Id).Outcome!.Participants);
        var final = Reload(copy);
        var trip = final.MatchdayPlans.Single(p=>p.Id==paid.Id);
        Assert.Equal(price.ProjectedAttendance,trip.Outcome!.Attendance);
        Assert.Contains(person,trip.Outcome.Attendees);
        Assert.Contains(final.History,h=>h.Type==result && h.RelatedEntityIds.Contains(trip.Outcome.HistoryId.Value)
            && h.RelatedEntityIds.Contains(person.Value) && h.RestrictedTo!.Single()==id);
        Assert.Equal(-paid.Cost,final.Transactions.Single(t=>t.Id==paid.TransactionId).Amount);
        if (lead==7)
        {
            // Moving the old shift into the outcome label cannot manufacture a busy week.
            var note = final.History.FindIndex(h=>h.Type==result && h.RelatedEntityIds.Contains(trip.Outcome.HistoryId.Value));
            final.History[note] = final.History[note] with { Type = SeasonOffice.OnShift };
            Assert.Throws<InvalidDataException>(()=>Reload(final));
        }
    }
}
