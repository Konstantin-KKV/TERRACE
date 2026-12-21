using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Welcome_changed_access_closes_against_the_credit_or_the_gate_but_never_both(bool refund)
    {
        var (world,play,game,group)=HomeDesk();
        play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        play.SetPersonalMode(false);
        play.FollowClubTransition(group);
        play.SetPersonalMode(true);
        var quote=play.PreviewTicketReturn(game.Id)!;
        var item=Assert.Single(quote.Tickets);
        var balance=world.PersonalBalance(Mikhail);
        if(refund)
        {
            play.ReturnPersonalTicket(game.Id,quote);
            Assert.Throws<InvalidOperationException>(()=>play.ReturnPersonalTicket(game.Id,quote));
            Assert.Equal(balance+item.Ticket.Cost,world.PersonalBalance(Mikhail));
            Assert.Null(play.WelcomeDesk(game.Id));
        }
        var resumed=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(game.Date);
        var final=CoastsLoad(resumed);
        var ticket=Assert.Single(final.Career!.Trips);
        Assert.Equal(refund ? PersonalTripResult.Cancelled : PersonalTripResult.AccessDenied,ticket.Result);
        var end=ticket.Welcome!.End!;
        Assert.Equal(refund ? WelcomeResult.Returned : WelcomeResult.Missed,end.Result);
        Assert.Equal(refund ? item.Day : game.Date,end.Day);
        Assert.Equal(ticket.OutcomeId,end.Source);
        Assert.Single(final.History,h=>h.Type==WelcomeShift.Settlement);
        Assert.Equal(refund ? 1 : 0,final.Transactions.Count(t=>t.Id==item.Credit));
        Assert.DoesNotContain(final.PassportStamps,s=>s.FixtureId==game.Id && s.CharacterId==Mikhail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Welcome_existing_commitment_follows_the_personal_reply_to_a_later_ballot(bool alone)
    {
        var (world,play,game,group)=HomeDesk();
        play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        play.SetPersonalMode(false);
        var transfer=play.FollowClubTransition(group);
        play.AdvanceTo(transfer.TransferOn);
        play.RequestSupporterCredentials(group);
        Assert.True(play.ProposeBoycott(group).Approved);
        play.SetPersonalMode(true);
        var hours=play.PersonalHoursBalance(game.Date);
        var reply=play.ReplyToBoycott(play.PreviewBoycottReply(game.Id)!,alone);
        var original=Assert.Single(world.Career!.Trips);
        Assert.Equal(hours+(alone ? 0 : original.Hours+WelcomeShift.Hours),play.PersonalHoursBalance(game.Date));
        Assert.Equal(alone,original.Welcome!.End==null);
        var resumed=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(game.Date);
        var final=CoastsLoad(resumed);
        var ticket=Assert.Single(final.Career!.Trips);
        var end=ticket.Welcome!.End!;
        Assert.Equal(alone ? PersonalTripResult.Attended : PersonalTripResult.StayedAway,ticket.Result);
        Assert.Equal(alone ? WelcomeResult.Served : WelcomeResult.StayedAway,end.Result);
        Assert.Equal(alone ? ticket.OutcomeId : reply.Evidence(Mikhail,ticket).Id,end.Source);
        Assert.Equal(alone ? game.Date : reply.On,end.Day);
        Assert.Single(final.History,h=>h.Type==WelcomeShift.Settlement);
        Assert.Equal(!alone,final.ClubTransitions.Single().Boycotts.Single().Result!.Participation.Contains(Mikhail));
        Assert.DoesNotContain(final.Transactions,t=>t.Category==PersonalRefund.Category);
    }

    [Theory]
    [InlineData(1,PersonalTripResult.HealthConflict,WelcomeResult.Missed)]
    [InlineData(34,PersonalTripResult.Attended,WelcomeResult.Rested)]
    [InlineData(35,PersonalTripResult.Attended,WelcomeResult.Served)]
    public void Welcome_low_energy_protects_the_ticket_before_the_optional_shift(int health,
        PersonalTripResult result,WelcomeResult work)
    {
        var (world,play,game,_)=HomeDesk();
        play.AdvanceTo(game.Date.AddDays(-1));
        var person=world.Career!;
        person.Health=34;
        var blocked=play.WelcomeDesk(game.Id)!;
        Assert.Equal(WelcomeBlock.Health,blocked.Block);
        Assert.Throws<InvalidOperationException>(()=>play.ChooseWelcome(blocked));
        person.Health=35;
        play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        person.Health=health;
        play.AdvanceTo(game.Date);
        var final=CoastsLoad(world);
        var ticket=Assert.Single(final.Career!.Trips);
        Assert.Equal(result,ticket.Result);
        Assert.Equal(work,ticket.Welcome!.End!.Result);
        Assert.Equal(health-(result==PersonalTripResult.Attended ? 5 : 0)
            -(work==WelcomeResult.Served ? WelcomeShift.Fatigue : 0),final.Career.Health);
        Assert.Equal(result==PersonalTripResult.Attended,final.PassportStamps.Any(s=>s.PersonalTripId==ticket.Id));
    }

    [Fact]
    public void Welcome_paid_ticket_alone_does_not_authorize_signup_without_admission()
    {
        var (world,play,game,_)=AtHomeAccess(0);
        var offer=play.WelcomeDesk(game.Id)!;
        Assert.Equal(WelcomeBlock.Admission,offer.Block);
        Assert.Throws<InvalidOperationException>(()=>play.ChooseWelcome(offer));
        Assert.Null(Assert.Single(world.Career!.Trips).Welcome);
        Assert.DoesNotContain(world.History,h=>h.Type==WelcomeShift.Signup);
    }

    [Fact]
    public void Welcome_commuter_can_afford_the_three_hour_ticket_but_not_the_extra_shift()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(world);
        play.BeginPersonalCareer(Mikhail,CareerOpening.Carer);
        play.AdvanceTo(new DateOnly(2026,8,11));
        play.SignLease(LivingArrangement.SharedRoom);
        var lease=Assert.Single(world.Career!.Leases!);
        var game=play.UpcomingPersonalFixtures().First(f=>lease.Covers(f.Date) && f.Date.DayOfWeek==DayOfWeek.Friday &&
            play.PersonalTripOffers(f.Id).Any(t=>t.Travel==PersonalTravel.HomeTicket && t.UnavailableReason==null));
        play.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        var offer=play.WelcomeDesk(game.Id)!;
        Assert.Equal(0,offer.AvailableHours);
        Assert.Equal(WelcomeBlock.Hours,offer.Block);
        Assert.Throws<InvalidOperationException>(()=>play.ChooseWelcome(offer));
        Assert.Null(Assert.Single(CoastsLoad(world).Career!.Trips).Welcome);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Welcome_gallery_and_service_are_exclusive_in_both_booking_orders(bool galleryFirst)
    {
        var (world,play,game,_)=HomeDesk();
        var gallery=Section(play,game,HomeSection.Gallery).Option!;
        if(galleryFirst)
        {
            play.ExchangeHome(gallery);
            var blocked=play.WelcomeDesk(game.Id)!;
            Assert.Equal(WelcomeBlock.Gallery,blocked.Block);
            Assert.Throws<InvalidOperationException>(()=>play.ChooseWelcome(blocked));
            play.ExchangeHome(Section(play,game,HomeSection.Gallery).Option!);
        }
        play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        Assert.Null(Section(play,game,HomeSection.Gallery).Option);
        if(!galleryFirst)
        {
            Assert.Throws<InvalidOperationException>(()=>play.ExchangeHome(gallery));
            play.ExchangeHome(Section(play,game,HomeSection.Level).Option!);
        }
        var resumed=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(game.Date);
        var ticket=Assert.Single(CoastsLoad(resumed).Career!.Trips);
        Assert.Equal(WelcomeResult.Served,ticket.Welcome!.End!.Result);
        Assert.Equal(!galleryFirst,SectionSwap.Active(ticket));
    }
}
