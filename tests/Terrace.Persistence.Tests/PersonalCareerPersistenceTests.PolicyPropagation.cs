using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(0,1,true)]
    [InlineData(0,2,false)]
    [InlineData(3,1,false)]
    [InlineData(3,2,true)]
    [InlineData(21,1,true)]
    [InlineData(21,2,false)]
    public void PolicyPropagation_ThreeIndependentDatesSurviveOldTicketsAndLaterNews(int seed,int lead,bool register)
    {
        var world=CivicPilot.Create(seed,coast:CoastStart.Application);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var home=sim.UpcomingMatchdays(owner).First();
        var trip=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.VisitAbroad);
        var partner=trip.PartnerId!.Value;
        var game=world.Fixtures.Single(f=>f.Id==trip.FixtureId);
        var rail=sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.InternationalRail);
        var banner=sim.ConfirmMatchdayPlan(owner,home.Id,MatchdayPlanCatalog.HomeBanner);
        var flags=sim.ConfirmChoreography(owner,home.Id,ChoreographyCatalog.CoordinatedFlags);
        var transfer=sim.FollowClubTransition(owner);
        sim.AdvanceTo(transfer.TransferOn);
        var balance=world.Organizations[owner].Cash;
        if(register) sim.RequestSupporterCredentials(owner);
        Assert.Equal(balance-(register?16:0),world.Organizations[owner].Cash);
        sim.AdvanceTo(game.Date.AddDays(-lead));
        var fees=world.Organizations[owner].Cash;
        sim.RequestFederationReview(owner);
        Assert.Equal(fees-35,world.Organizations[owner].Cash);
        world=CoastsLoad(world);
        var pending=world.ClubTransitions.Single().Federation!;
        Assert.Null(pending.ClearanceId);
        var due=game.Date.AddDays(2-lead);
        Assert.Equal(due,pending.DecisionOn);
        Assert.True(world.ClubCompetitionSuspended(transfer.ClubId,due.AddDays(-1)));
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,10,7));
        var terms=world.CoastAgreements.Last();
        Assert.Equal(terms.Previous,world.CoastOn(world.CurrentDate)!.Record);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(terms.Effective);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var policy=world.ClubTransitions.Single();
        var clearance=policy.Federation!;
        var decision=policy.AccessReviews!.First().Decision!;
        Assert.Equal(due,clearance.DecisionOn);
        Assert.False(world.ClubCompetitionSuspended(transfer.ClubId,due));
        Assert.Equal(lead==1,world.ClubCompetitionSuspended(transfer.ClubId,game.Date));
        Assert.Null(WorldState.AdoptedAccessOn(policy,decision.EffectiveOn.AddDays(-1)));
        Assert.Equal(decision.After,world.AccessOn(policy,decision.EffectiveOn));
        Assert.Equal(terms.Record,world.CoastOn(world.CurrentDate)!.Record);
        Assert.Equal(terms.Previous,world.CoastOn(terms.Effective,terms.Issued.AddDays(-1))!.Record);
        Assert.Equal(lead-1,terms.CompletedExchanges);
        Assert.Equal(seed==0 || (seed==3 && lead==2),sim.PreviewInternationalProgram(owner,
            InternationalProgramKind.HostExchange).UnavailableReason==null);
        Assert.Equal(seed==0 && lead==2,sim.PrintStayOffer(owner)!=null);

        var order=world.InternationalPrograms.Single(p=>p.Id==trip.Id);
        var plan=world.MatchdayPlans.Single(p=>p.Id==rail.Id);
        var local=world.MatchdayPlans.Single(p=>p.Id==banner.Id);
        var project=world.Choreographies.Single(c=>c.TransactionId==flags.TransactionId);
        Assert.Equal(register?2:0,local.Outcome!.Attendance);
        Assert.Equal(local.Outcome.Attendees,project.Outcome!.OrganizerParticipants);
        Assert.Equal(home.Date,project.Outcome.ResolvedOn);
        Assert.Equal(lead==2?2:0,plan.Outcome!.Attendance);
        Assert.Equal(plan.Outcome.Attendees,order.Outcome!.Participants);
        Assert.Equal(game.Date,order.Outcome.On);
        var ties=world.OrganizationRelationships.Where(t=>
            t.From==owner && t.To==partner || t.To==owner && t.From==partner).ToArray();
        if(lead==1) Assert.Empty(ties);
        else
        {
            Assert.Contains(new OrganizationRelationship(owner,partner,5,6,3)
                {LastChangedOn=game.Date,LastHistoryId=order.Outcome.HistoryId},ties);
            Assert.Contains(new OrganizationRelationship(partner,owner,6,4,4)
                {LastChangedOn=game.Date,LastHistoryId=order.Outcome.HistoryId},ties);
        }
        foreach(var (id,price) in new[]{(order.TransactionId,78m),(plan.TransactionId,200m),
            (clearance.TransactionId,35m),(local.TransactionId,banner.Cost),(project.TransactionId,flags.Cost)})
            Assert.Equal(-price,Assert.Single(world.Transactions,t=>t.Id==id).Amount);
        foreach(var (record,date) in new[]{(policy.TransferId!.Value,policy.TransferOn),
            (clearance.ClearanceId!.Value,due),(decision.Record,decision.AdoptedOn),
            (decision.Implemented!.Value,decision.EffectiveOn),(terms.Record,terms.Issued),
            (order.AgreementHistoryId,trip.AgreedOn),(order.Outcome.HistoryId,game.Date),
            (project.Outcome.HistoryId,home.Date)})
        {
            var article=sim.PublishedNewsItem(owner,record)!;
            Assert.NotNull(article);
            Assert.Equal(date,article.Date);
            Assert.Equal(article.Type,Assert.Single(world.History,h=>h.Id==record && h.Date==date).Type);
            Assert.NotNull(sim.HistoryTextFor(record,owner));
        }
    }
}
