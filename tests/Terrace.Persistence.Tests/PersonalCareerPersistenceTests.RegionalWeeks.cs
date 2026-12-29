using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CircuitStarts.Germany,201)]
    [InlineData(CircuitStarts.Brazil,1521)]
    [InlineData(CircuitStarts.Serbia,101)]
    [InlineData(CircuitStarts.Belarus,301)]
    public void RegionalWeeks_personal_calendar_across_seasons(string country, int slot)
    {
        var group = EditorialRegister.Group(slot);
        var w = CircuitStarts.CreateCountry(country,99,group);
        var club = w.Organizations[group].ClubId;
        var actor = w.Organizations[group].Members.Keys.First(c=>c!=w.Organizations[group].LeaderId);
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(actor);
        void Restore(string stage)
        {
            w = ReopenMotion(w);
            sim = CampaignSimulator.ForLivePilot(w);
            Assert.True(w.Career!.IsPersonalMode);
            Assert.NotEqual(actor,w.Organizations[group].LeaderId);
            Assert.Equal(7,sim.PreviewPersonalWeek().Dates.Count);
            Console.WriteLine($"WEEK {slot} {stage} {w.CurrentDate:yyyy-MM-dd} money={w.PersonalBalance(actor)} stamps={w.PassportStamps.Count(s=>s.CharacterId==actor)}");
            SavePriorities(w,$"{stage}-{slot}");
        }
        var first = sim.UpcomingPersonalFixtures().First(f=>f.HomeClubId==club);
        var away = sim.UpcomingPersonalFixtures().First(f=>f.AwayClubId==club && f.Date>first.Date);
        var workshop = sim.CityCalendar(group,14).FirstOrDefault(s=>s.Activity==CityActivity.PrintTable && s.Block==null);
        Console.WriteLine($"WEEK {slot} open {w.CurrentDate:yyyy-MM-dd} table={workshop?.Day} upcoming={first.Date},{away.Date}");
        Assert.Equal(slot is 101 or 201,workshop != null);
        if (workshop != null)
        {
            sim.AdvanceTo(workshop.Day);
            Restore("print");
            var live = sim.PreviewCitySession(group,CityActivity.PrintTable,w.CurrentDate);
            Assert.Null(live.Block);
            var hours = sim.PersonalFreeHours(w.CurrentDate);
            var money = w.PersonalBalance(actor);
            var visit = sim.AttendCitySession(live);
            var extra = sim.CurrentCityInvitation();
            Assert.NotNull(extra);
            Assert.Null(extra.Blocked);
            sim.AnswerCityInvitation(extra,true);
            Assert.Equal(5,hours - sim.PersonalFreeHours(w.CurrentDate));
            Assert.Equal(live.Cost,money - w.PersonalBalance(actor));
            Assert.Equal(CityVisit.FollowUp,sim.CityReply(visit)!.Type);
        }
        sim.AdvanceTo(first.Date.AddDays(-1));
        Restore("home");
        sim.AdvanceTo(first.Date);
        var firstStamp = StandReunion.Opening(w,w.Career!);
        Assert.Equal(slot!=301,firstStamp!=null);
        Console.WriteLine($"WEEK {slot} home stage {firstStamp?.Date} actor {actor.Value} paid={w.MatchdayPlans.Count(p=>p.FixtureId==first.Id && p.OrganizationId==group)}");
        sim.AdvanceTo(first.Date.AddDays(1));
        Restore("road");
        var offers = sim.PersonalTripOffers(away.Id);
        Console.WriteLine($"WEEK {slot} away stage " + string.Join(" / ",offers.Select(o=>$"{o.Travel} {o.Cost} {o.UnavailableReason}")));
        if (slot==1521)
        {
            Assert.Equal(new[]{PersonalTravel.AwayBus,PersonalTravel.AwayExpress},offers.Select(o=>o.Travel));
            Assert.All(offers, o => Assert.NotNull(o.UnavailableReason));
            var ledger = w.Transactions.Count;
            Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(away.Id,PersonalTravel.AwayBus));
            Assert.Equal(ledger,w.Transactions.Count);
        }
        else
        {
            var fare = offers.First(o=>o.UnavailableReason==null);
            var money = w.PersonalBalance(actor);
            sim.BookPersonalTrip(away.Id,fare.Travel);
            Assert.False(sim.HasAttended(actor,away.Id));
            Assert.Equal(fare.Cost,money-w.PersonalBalance(actor));
        }
        sim.AdvanceTo(away.Date.AddDays(1));
        Restore("after");
        Assert.Equal(slot!=1521,sim.HasAttended(actor,away.Id));
        sim.AdvanceTo(new DateOnly(2026,12,24));
        Restore("quiet");
        Assert.DoesNotContain(sim.UpcomingPersonalFixtures(),f=>f.Date<=w.CurrentDate.AddDays(6));
        var free = sim.PersonalFreeHours(w.CurrentDate);
        sim.DoPersonalActivity(PersonalActionKind.Rest);
        Assert.Equal(free-2,sim.PersonalFreeHours(w.CurrentDate));
        var opening = StandReunion.Opening(w,w.Career!);
        Assert.NotNull(opening);
        var mark = opening.Date.AddYears(5);
        var companion = w.PassportStamps.FirstOrDefault(s=>s.HistoryId==opening.HistoryId && s.CharacterId!=actor);
        Assert.NotNull(companion);
        sim.AdvanceTo(w.CurrentDate.AddDays(3));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,companion.CharacterId);
        sim.AdvanceTo(mark.AddDays(-1));
        Restore("anniversary");
        for (int i=0;i<7;i++)
        {
            sim.AdvanceTo(mark.AddDays(i));
            if (sim.StandReunions().FirstOrDefault() is not { } pair) continue;
            Restore("pair");
            sim.CompareStandVisits(pair);
            Restore("met");
            Assert.Equal(opening.HistoryId,w.Career!.Commitments.Last().Reunion!.First);
            Assert.Empty(sim.StandReunions());
            break;
        }
        Assert.Single(w.Career!.Commitments,c=>c.Reunion!=null);
    }
}
