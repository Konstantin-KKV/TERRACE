using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCoasts_permit_notice_prices_the_invitation_today_and_times_rail_for_the_actual_crossing(bool onTime)
    {
        const int seed=34;
        var w=CivicPilot.Create(seed,coast:CoastStart.Partnership);
        var id=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var issued=new DateOnly(2026,10,1);
        sim.AdvanceTo(issued.AddDays(-1));
        var before=sim.PreviewInternationalProgram(id,InternationalProgramKind.VisitAbroad);
        Assert.Equal(2,before.TravelDays);
        sim.AdvanceTo(issued);
        var later=w.CoastAgreements.Last();
        Assert.Equal(VisitorRule.Permit,later.Entry);
        Assert.True(later.ClubAccord);
        var today=w.CoastOn(issued)!;
        var offer=sim.PreviewInternationalProgram(id,InternationalProgramKind.VisitAbroad);
        Assert.Null(offer.UnavailableReason);
        Assert.Equal(VisitorRule.Facilitated,today.Entry);
        Assert.Equal(60,offer.Cost);
        Assert.Equal(10,offer.BookingLeadDays);
        Assert.True(offer.Date>=later.Effective);
        Console.WriteLine($"PERMIT seed={seed} {today.Entry} to {later.Entry} published={issued} active={later.Effective} match={offer.Date} quote={offer.TravelDays}");
        if(onTime) SavePriorities(w,"permit");
        Assert.Equal(5,offer.TravelDays);
        Assert.Equal(later,offer.TravelPermit);
        Assert.Equal(new DateOnly(2026,10,6),offer.Date.AddDays(-offer.TravelDays));
        Assert.Null(before.TravelPermit);
        var approved=sim.ArrangeInternationalProgram(id,InternationalProgramKind.VisitAbroad);
        Assert.Equal(60,approved.Cost);
        var key=approved.FixtureId;
        Assert.Equal(offer.TravelDays,sim.InternationalVisitBookingDays(key,id));
        var record=w.History.Single(e=>e.Id==approved.AgreementHistoryId);
        Assert.Contains(today.Record.Value,record.RelatedEntityIds);
        sim.AdvanceTo(offer.Date.AddDays(onTime ? -5 : -4));
        var treasury=w.Organizations[id].Cash;
        if(onTime)
        {
            sim.ConfirmMatchdayPlan(id,key,MatchdayPlanCatalog.InternationalRail);
            Assert.Equal(treasury-200,w.Organizations[id].Cash);
        }
        else
        {
            Assert.Equal(CoastAgreement.TooLate,sim.MatchdayPlanUnavailableReason(id,key,MatchdayPlanCatalog.InternationalRail));
            Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(id,key,MatchdayPlanCatalog.InternationalRail));
            Assert.Equal(treasury,w.Organizations[id].Cash);
        }
        var restored=CoastsLoad(w);
        CampaignSimulator.ForLivePilot(restored).AdvanceTo(offer.Date);
        var copy=CoastsLoad(restored);
        Assert.Equal(onTime ? 2 : 0,copy.InternationalPrograms.Single(p=>p.Id==approved.Id).Outcome!.Participants.Count);
        Assert.Equal(1,copy.Transactions.Count(t=>t.Id==approved.TransactionId && t.Amount==-60));
    }
}
