using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class StandReliefTests
{
    private static readonly OrganizationId Host=new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Peer=new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    private static WorldState Load(WorldState state,bool reject=false)
    {
        var path=Path.Combine(Path.GetTempPath(),$"terrace-stand-break-{Guid.NewGuid():N}.json");
        try
        {
            var store=new JsonCampaignStore();
            store.Save(state,path,compress:true);
            if (!reject) return store.Load(path);
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
            return state;
        }
        finally { File.Delete(path); }
    }

    internal static WorldState Start(int width=6,bool schedule=true)
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        var leader=w.Organizations[Host].LeaderId!.Value;
        var home=sim.UpcomingMatchdays(Host).First();
        var away=sim.UpcomingMatchdays(Host).Skip(1).First();
        sim.ConfirmMatchdayPlan(Host,home.Id,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmMatchdayPlan(Host,away.Id,MatchdayPlanCatalog.AwayRail);
        var cloth=sim.CreateBanner(Host,new("Wharf gate","WHARF",BannerMaterial.PaintedCloth,DesignColour.Blue,
            DesignColour.White,width,1,leader));
        if (schedule) sim.BookBanner(Host,cloth.Id,home.Id);
        sim.HoldOpenMeeting(Host,Peer);
        foreach (var reply in new[]{StandReply.Invite,StandReply.Sport})
            sim.ReplyToProgramme(sim.ProgrammeReplies(Host,Peer).Single(o=>o.Reply==reply));
        sim.AdvanceTo(new DateOnly(2026,7,8));
        Assert.Equal(StandReply.Played,w.StandDebates.Single().Latest().Reply);
        return Load(w);
    }

    [Fact]
    public void Moving_a_rolled_banner_rechecks_prior_reservations_before_releasing_its_booking()
    {
        var world=Start();
        var sim=CampaignSimulator.ForLivePilot(world);
        var duty=Assert.Single(world.StandBreaks);
        var away=world.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.Venue==MatchdayVenue.Away).FixtureId;
        var mate=world.StandDebates.Single().Latest().People[0];
        sim.BeginPersonalCareer(mate);
        sim.TakeWorkshopCover(duty.Notice);
        sim.CommitPersonalAwayDay(away,AwayDayChoice.WithGroup,Host);
        sim.SetPersonalMode(false);
        Assert.Equal(away,Assert.Single(sim.LaterBannerDates(duty.Notice)).Id);
        var early=sim.CreateBanner(Host,new("First call","FIRST",BannerMaterial.PaintedCloth,DesignColour.Blue,
            DesignColour.White,3,1,mate));
        sim.BookBanner(Host,early.Id,away);
        var ready=Load(world);
        var again=CampaignSimulator.ForLivePilot(ready);
        Assert.Equal(1,again.AvailableCarriers(Host,away,duty.Cloth));
        Assert.Empty(again.LaterBannerDates(duty.Notice));
        var paid=ready.Transactions.Count;
        var count=ready.History.Count;
        Assert.Throws<InvalidOperationException>(()=>again.DeferStandBanner(duty.Notice,away));
        Assert.Equal(duty.Booking,Assert.Single(again.GetBanner(duty.Cloth).Bookings).HistoryId);
        Assert.Equal(paid,ready.Transactions.Count);
        Assert.Equal(count,ready.History.Count);
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(true,false)]
    [InlineData(false,false)]
    public void A_paid_home_order_can_be_left_rolled_or_moved_after_cover(bool help,bool defer)
    {
        var w=Start();
        var sim=CampaignSimulator.ForLivePilot(w);
        var duty=Assert.Single(w.StandBreaks);
        var next=w.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.Venue==MatchdayVenue.Away);
        Assert.Equal(new DateOnly(2026,7,5),duty.Started);
        var mate=w.StandDebates.Single().Latest().People[0];
        Assert.Equal(mate,Assert.Single(sim.ProjectedMatchdayMembers(Host,duty.First)));
        Assert.DoesNotContain(duty.Member,sim.ProjectedMatchdayMembers(Host,next.FixtureId));
        Assert.Empty(sim.LaterBannerDates(duty.Notice));
        sim.BeginPersonalCareer(mate);
        int hours=sim.PersonalFreeHours(w.CurrentDate);
        int health=w.Career!.Health;
        var cash=w.Organizations[Host].Cash;
        var balance=w.PersonalBalance(mate);
        if (help)
        {
            Assert.Equal(duty,sim.WorkshopCover());
            sim.TakeWorkshopCover(duty.Notice);
            Assert.Equal(hours-3,sim.PersonalFreeHours(w.CurrentDate));
            Assert.Equal(health-6,w.Career!.Health);
            Assert.Throws<InvalidOperationException>(()=>sim.TakeWorkshopCover(duty.Notice));
            Assert.Throws<InvalidOperationException>(()=>sim.DoPersonalActivity(PersonalActionKind.Volunteer));
            var proof=w.StandBreaks.Single().Cover!.Proof;
            Assert.Contains(sim.PersonalHistory(mate),h=>h.Id==proof);
            Assert.DoesNotContain(sim.VisibleHistory(Host),h=>h.Id==proof);
            Assert.DoesNotContain(sim.VisibleHistory(Peer),h=>h.Id==duty.Notice || h.Id==proof);
        }
        Assert.DoesNotContain(mate,sim.ProjectedMatchdayMembers(Host,next.FixtureId));
        sim.CommitPersonalAwayDay(next.FixtureId,AwayDayChoice.WithGroup,Host);
        sim.SetPersonalMode(false);
        if (defer)
        {
            Assert.Equal(next.FixtureId,Assert.Single(sim.LaterBannerDates(duty.Notice)).Id);
            sim.DeferStandBanner(duty.Notice,next.FixtureId);
            Assert.Throws<InvalidOperationException>(()=>sim.DeferStandBanner(duty.Notice,next.FixtureId));
            Assert.Throws<InvalidOperationException>(()=>sim.BookBanner(Host,duty.Cloth,duty.First));
        }
        Assert.Equal(cash,w.Organizations[Host].Cash);
        Assert.Equal(balance,w.PersonalBalance(mate));
        w=Load(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(new DateOnly(2026,7,10));
        var home=w.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.FixtureId==duty.First);
        Assert.Equal(mate,Assert.Single(home.Outcome!.Attendees));
        Assert.Equal(100,w.Banners.Single().Condition);
        Assert.Equal(!defer,w.History.Any(h=>h.Type=="BannerNotDisplayed" && h.RelatedEntityIds.Contains(duty.Cloth.Value)));
        w=Load(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(new DateOnly(2026,7,19));
        Assert.NotNull(w.StandBreaks.Single().Review);
        Assert.Equal(help,w.StandBreaks.Single().Closed.HasValue);
        w=Load(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(new DateOnly(2026,7,24));
        var trip=w.MatchdayPlans.Single(p=>p.Id==next.Id).Outcome!;
        Assert.Equal(help,trip.Attendees.Contains(duty.Member));
        Assert.Equal(defer,w.Banners.Single().Appearances.Any(a=>a.FixtureId==next.FixtureId));
        Assert.Single(w.Transactions,t=>t.Id==home.TransactionId);
        Assert.Single(w.Transactions,t=>t.Id==next.TransactionId);
        Assert.Single(w.Transactions,t=>t.Id==w.Banners.Single().TransactionId);
        sim.AdvanceTo(new DateOnly(2026,8,2));
        w=Load(w);
        Assert.NotNull(w.StandBreaks.Single().Closed);
        Assert.Single(w.History,h=>h.Type==StandRelief.Ended);
        Assert.Single(w.History,h=>h.Type==StandRelief.Reviewed);
        sim=CampaignSimulator.ForLivePilot(w);
        var august=sim.UpcomingMatchdays(Host).First();
        Assert.Contains(duty.Member,sim.ProjectedMatchdayMembers(Host,august.Id));
        sim.ConfirmMatchdayPlan(Host,august.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(new DateOnly(2031,9,1));
        w=Load(w);
        Assert.Contains(duty.Member,w.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.FixtureId==august.Id).Outcome!.Attendees);
        Assert.Single(w.History,h=>h.Type==StandRelief.Ended);
    }

    [Theory]
    [InlineData(3,true)]
    [InlineData(6,false)]
    [InlineData(9,true)]
    public void No_pause_without_a_real_second_assignment(int width,bool planned)
    {
        var w=Start(width,planned);
        Assert.Empty(w.StandBreaks);
        Assert.DoesNotContain(w.History,h=>StandRelief.IsRecord(h.Type));
    }

    [Fact]
    public void Check_the_member_booking_shift_date_visibility_and_review()
    {
        var w=Start();
        var sim=CampaignSimulator.ForLivePilot(w);
        var duty=w.StandBreaks.Single();
        sim.BeginPersonalCareer(w.StandDebates.Single().Latest().People[0]);
        sim.TakeWorkshopCover(duty.Notice);
        var actual=w.StandBreaks.Single();
        var shift=actual.Cover!;
        foreach(var fake in new[]{duty,actual with {Member=shift.Helper},actual with {Booking=default},
            actual with {Review=duty.Notice},actual with {Cover=shift with {Day=actual.ReviewOn()}},
            actual with {Cover=shift with {Activity=actual.CupResult}}})
        {
            w.StandBreaks[0]=fake;
            Load(w,true);
        }
        w.StandBreaks[0]=actual;
        var i=w.History.FindIndex(h=>h.Id==shift.Proof);
        w.History[i]=w.History[i] with {RestrictedTo=[Host]};
        Load(w,true);
        w.StandBreaks.Clear();
        Load(w,true);
    }

    [Fact]
    public void A_personal_ticket_does_not_restore_group_eligibility()
    {
        var w=Start();
        var sim=CampaignSimulator.ForLivePilot(w);
        var duty=w.StandBreaks.Single();
        var trip=w.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.Venue==MatchdayVenue.Away);
        sim.BeginPersonalCareer(duty.Member);
        Assert.Null(sim.WorkshopCover());
        Assert.DoesNotContain(sim.PersonalAwayOffers(trip.FixtureId),offer=>offer.Choice==AwayDayChoice.WithGroup);
        Assert.Throws<InvalidOperationException>(()=>sim.CommitPersonalAwayDay(trip.FixtureId,AwayDayChoice.WithGroup,Host));
        sim.BookPersonalTrip(duty.First,PersonalTravel.HomeTicket);
        Assert.Single(sim.BannerCrew(Host,duty.First));
        sim.AdvanceTo(new DateOnly(2026,7,10));
        w=Load(w);
        Assert.Equal(PersonalTripResult.Attended,w.Career!.Trips.Single().Result);
        Assert.Contains(w.PassportStamps,s=>s.CharacterId==duty.Member && s.FixtureId==duty.First);
        Assert.DoesNotContain(duty.Member,CampaignSimulator.ForLivePilot(w).BannerCrew(Host,duty.First));
        Assert.Empty(w.Banners.Single().Appearances);
    }

    [Fact]
    public void Cancelling_the_new_train_does_not_restore_the_first_order_or_wear_the_cloth()
    {
        var w=Start();
        var sim=CampaignSimulator.ForLivePilot(w);
        var duty=w.StandBreaks.Single();
        var next=w.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.Venue==MatchdayVenue.Away);
        sim.BeginPersonalCareer(w.StandDebates.Single().Latest().People[0]);
        sim.TakeWorkshopCover(duty.Notice);
        sim.CommitPersonalAwayDay(next.FixtureId,AwayDayChoice.WithGroup,Host);
        sim.SetPersonalMode(false);
        sim.DeferStandBanner(duty.Notice,next.FixtureId);
        var before=w.Organizations[Host].Cash;
        var cancelled=sim.CancelAwayTravel(Host,next.FixtureId);
        Assert.Equal(before+cancelled.Cancellation!.Refund,w.Organizations[Host].Cash);
        Assert.Empty(sim.BannerCrew(Host,next.FixtureId));
        w=Load(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(new DateOnly(2026,8,2));
        w=Load(w);
        Assert.Empty(w.Banners.Single().Appearances);
        Assert.Empty(w.Banners.Single().Bookings);
        Assert.Equal(100,w.Banners.Single().Condition);
        Assert.Single(w.Banners.Single().Trail,e=>e.Kind==BannerProvenanceKind.Deferred);
        Assert.Single(w.Transactions,t=>t.Id==cancelled.Cancellation.RefundTransactionId);
        Assert.Single(w.Transactions,t=>t.Id==next.TransactionId);
    }

    [Fact]
    public void General_volunteering_does_not_cover_a_specific_shift_retroactively()
    {
        var w=Start();
        var sim=CampaignSimulator.ForLivePilot(w);
        var duty=w.StandBreaks.Single();
        sim.BeginPersonalCareer(w.StandDebates.Single().Latest().People[0]);
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Throws<InvalidOperationException>(()=>sim.TakeWorkshopCover(duty.Notice));
        sim.AdvanceTo(duty.ReviewOn());
        Assert.Null(sim.WorkshopCover());
        Assert.Throws<InvalidOperationException>(()=>sim.TakeWorkshopCover(duty.Notice));
        Assert.Null(Load(w).StandBreaks.Single().Cover);
    }
}
