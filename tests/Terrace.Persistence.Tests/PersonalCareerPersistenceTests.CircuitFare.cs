using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void CircuitFare_first_away_decision_changes_real_payment_deadline_and_turnout_across_registers()
    {
        string[] registers = [CircuitStarts.Germany,CircuitStarts.Serbia,CircuitStarts.Scotland,
            CircuitStarts.NorthernIreland,CircuitStarts.Belarus,CircuitStarts.Bosnia,CircuitStarts.Spain,
            CircuitStarts.Kosovo,CircuitStarts.Albania,CircuitStarts.Cyprus,CircuitStarts.Turkiye,
            CircuitStarts.Ukraine,CircuitStarts.Italy,CircuitStarts.Israel,CircuitStarts.Brazil,CircuitStarts.Morocco];
        var fares = new HashSet<decimal>();
        var deadlines = new HashSet<int>();
        var turnouts = new HashSet<int>();
        var decisions = new HashSet<string>();
        foreach (var key in registers)
        {
            var w=CircuitStarts.CreateCountry(key,99,null);
            var id=w.SelectedOrganizationId!.Value;
            var group=w.Organizations[id];
            var sim=CampaignSimulator.ForLivePilot(w);
            var away=sim.UpcomingMatchdays(id).First(f=>f.AwayClubId==group.ClubId);
            var route=sim.RegionalJourneyFor(id,away.Id)!;
            var options=sim.PreviewMatchdayOptions(id,away.Id);
            var legal=options.Where(p=>p.UnavailableReason==null)
                .OrderBy(p=>p.Option.Cost).ThenBy(p=>p.Option.Id,StringComparer.Ordinal).ToList();
            var prior=w.Organizations[id].Cash;
            if (key==CircuitStarts.Belarus)
            {
                var lowest=options.MinBy(p=>p.Option.Cost)!;
                Assert.True(prior >= lowest.Option.Cost);
                Assert.Empty(legal);
                Assert.All(options,offer=>Assert.Equal(StandCompact.Blocked,offer.UnavailableReason));
                var count=w.Transactions.Count;
                Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(id,away.Id,lowest.Option.Id));
                Assert.Equal(count,w.Transactions.Count);
                Assert.Equal(prior,w.Organizations[id].Cash);
                sim.AdvanceTo(away.Date);
                var missed=ReopenMotion(w);
                Assert.Null(CampaignSimulator.ForLivePilot(missed).MatchdayPlanFor(id,away.Id));
                Console.WriteLine(FormattableString.Invariant(
                    $"DECLINE {key} {away.Date:yyyy-MM-dd} {route.Kilometres} {lowest.BookingDays} 0 {lowest.Option.Id} {prior:G29} {lowest.Option.Cost:G29} {prior:G29} 0 {lowest.UnavailableReason}"));
                continue;
            }
            Assert.NotEmpty(legal);
            var quote=legal[0];
            var paid=sim.ConfirmMatchdayPlan(id,away.Id,quote.Option.Id);
            Assert.Equal(quote.Option.Cost,paid.Cost);
            Assert.Equal(prior-paid.Cost,w.Organizations[id].Cash);
            var booked=ReopenMotion(w);
            Assert.Equal(w.Organizations[id].Cash,booked.Organizations[id].Cash);
            var later=CampaignSimulator.ForLivePilot(booked);
            Assert.Equal(route,later.RegionalJourneyFor(id,away.Id));
            Assert.Equal(paid.TransactionId,later.MatchdayPlanFor(id,away.Id)!.TransactionId);
            later.AdvanceTo(away.Date);
            var restored=ReopenMotion(booked);
            var proof=Assert.Single(restored.MatchdayPlans,p=>p.Id==paid.Id);
            Assert.NotNull(proof.Outcome);
            var actual=proof.Outcome;
            Assert.NotEmpty(actual.Attendees);
            Assert.Equal(away.Date,actual.ResolvedOn);
            Assert.Equal(quote.Option.Id,proof.OptionId);
            Assert.Equal(paid.Cost,proof.Cost);
            Assert.Equal(paid.TransactionId,proof.TransactionId);
            Assert.Equal(w.CircuitOrigin,restored.CircuitOrigin);
            fares.Add(paid.Cost);
            turnouts.Add(actual.Attendees.Count);
            deadlines.Add(quote.BookingDays);
            decisions.Add(string.Join(",",legal.Select(p=>p.Option.Id)));
            Console.WriteLine(FormattableString.Invariant(
                $"FARE {key} {away.Date:yyyy-MM-dd} {route.Kilometres} {quote.BookingDays} {legal.Count} {quote.Option.Id} {prior:G29} {paid.Cost:G29} {w.Organizations[id].Cash:G29} {actual.Attendees.Count}"));
        }
        Assert.True(fares.Count>=12);
        Assert.True(turnouts.Count>=2);
        Assert.True(deadlines.Count>=2);
        Assert.True(decisions.Count>=2);
    }
}
