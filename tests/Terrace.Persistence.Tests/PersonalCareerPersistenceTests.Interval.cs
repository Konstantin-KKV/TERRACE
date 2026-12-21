using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Interval_requires_two_actual_entries_and_leaves_one_private_directed_contact(bool volunteer)
    {
        var (world,play,game,group)=HomeDesk();
        if(volunteer) play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        var offer=play.IntervalOffers(game.Id).First();
        var peer=offer.Peer;
        var control=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(control).AdvanceTo(game.Date);
        play.ArrangeInterval(offer);
        Assert.Empty(play.IntervalOffers(game.Id));
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(offer));
        Assert.Null(play.ReadContactBook(Mikhail,peer));
        var resumed=CoastsLoad(world);
        var pending=Assert.Single(resumed.Career!.Trips).Interval!;
        Assert.Equal(offer.Today,pending.Invited);
        Assert.Equal(group,pending.Group);
        Assert.Equal(offer.Plan,pending.Plan);
        Assert.Equal(peer,pending.Peer);
        Assert.Null(pending.End);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(game.Date);
        var final=CoastsLoad(resumed);
        var live=CampaignSimulator.ForLivePilot(final);
        var ticket=Assert.Single(final.Career!.Trips);
        var end=ticket.Interval!.End!;
        Assert.Equal(IntervalResult.Met,end.Result);
        Assert.Equal(game.Date,end.Day);
        PassportStamp Stamp(CharacterId who)=>Assert.Single(final.PassportStamps,s=>s.CharacterId==who && s.FixtureId==game.Id);
        Assert.Equal(Stamp(Mikhail).HistoryId,end.HolderStamp);
        Assert.Equal(Stamp(peer).HistoryId,end.PeerStamp);
        Assert.Equal(offer.Plan,Stamp(peer).PlanId);
        Assert.Equal(volunteer ? PersonalTripResult.Attended : PersonalTripResult.AttendedWithGroup,ticket.Result);
        if(volunteer)
        {
            Assert.Equal(WelcomeResult.Served,ticket.Welcome!.End!.Result);
            Assert.Equal(ticket.Id,Stamp(Mikhail).PersonalTripId);
            Assert.NotEqual(end.PeerStamp,end.HolderStamp);
        }
        else Assert.Equal(offer.Plan,Stamp(Mikhail).PlanId);
        Assert.Equal(control.Career!.Health-2,final.Career.Health);
        Assert.Equal(control.PersonalBalance(Mikhail),final.PersonalBalance(Mikhail));
        Assert.Equal(control.Organizations[group].Cash,final.Organizations[group].Cash);
        Relationship? Edge(WorldState w,CharacterId from,CharacterId to)=>
            w.Relationships.LastOrDefault(r=>r.From==from && r.To==to);
        var original=Edge(control,Mikhail,peer);
        var actual=Edge(final,Mikhail,peer)!;
        Assert.Equal((original?.Affinity ?? 0)+2,actual.Affinity);
        Assert.Equal(original?.Trust ?? 0,actual.Trust);
        Assert.Equal(Edge(control,peer,Mikhail),Edge(final,peer,Mikhail));
        var records=live.PersonalHistory(Mikhail);
        Assert.Single(records,h=>h.Type==IntervalMeeting.Invitation);
        var proof=Assert.Single(records,h=>h.Type==IntervalMeeting.Settlement);
        Assert.Empty(proof.RestrictedTo!);
        Assert.DoesNotContain(live.PersonalHistory(peer),h=>h.Id==proof.Id);
        var book=live.ReadContactBook(Mikhail,peer)!;
        Assert.Equal(1,book.Familiarity);
        Assert.Equal(actual.Affinity,book.Friendship);
        Assert.Single(book.Sources,s=>s.Met && s.On==game.Date && s.Source==proof.Id);
        Assert.Null(live.ReadContactBook(peer,Mikhail));
        Assert.Empty(live.IntervalOffers(game.Id));
        Assert.Throws<InvalidOperationException>(()=>live.ArrangeInterval(offer));
        live.AdvanceTo(game.Date.AddDays(8));
        var again=CoastsLoad(final);
        Assert.Equal(end,again.Career!.Trips.Single().Interval!.End);
        Assert.Single(again.History,h=>h.Type==IntervalMeeting.Settlement);
        Assert.Equal(1,CampaignSimulator.ForLivePilot(again).ReadContactBook(Mikhail,peer)!.Familiarity);
    }

    [Fact]
    public void Interval_only_offers_current_projected_peers_and_rejects_stale_terms()
    {
        var (world,play,game,group)=HomeDesk();
        var offers=play.IntervalOffers(game.Id);
        var plan=play.MatchdayPlanFor(group,game.Id)!;
        var projected=play.ProjectedMatchdayMembers(group,game.Id);
        Assert.Equal(2,offers.Select(x=>x.Peer).Distinct().Count());
        Assert.All(offers,x=>
        {
            Assert.Contains(x.Peer,projected);
            Assert.NotEqual(Mikhail,x.Peer);
            Assert.True(world.Characters[x.Peer].Age(game.Date)>=18);
            Assert.Equal(group,x.Group);
            Assert.Equal(plan.Id,x.Plan);
            Assert.Equal(game.Date,x.MatchDay);
            Assert.Equal(world.Career!.Trips.Single().Id,x.Ticket);
        });
        var old=offers.First();
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(old with {Peer=Mikhail}));
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(old with {Group=default}));
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(old with {Plan=default}));
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(old with {Health=old.Health-1}));
        play.SetPersonalMode(false);
        Assert.Empty(play.IntervalOffers(game.Id));
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(old));
        play.SetPersonalMode(true);
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInterval(old));
        Assert.Null(world.Career!.Trips.Single().Interval);
        Assert.DoesNotContain(world.History,h=>h.Type==IntervalMeeting.Invitation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Interval_return_or_boycott_closes_immediately_and_never_earns_a_contact(bool refund)
    {
        var (world,play,game,group)=HomeDesk();
        var offer=play.IntervalOffers(game.Id).First();
        play.ArrangeInterval(offer);
        play.SetPersonalMode(false);
        var notice=play.FollowClubTransition(group);
        if(!refund)
        {
            play.AdvanceTo(notice.TransferOn);
            play.RequestSupporterCredentials(group);
            Assert.True(play.ProposeBoycott(group).Approved);
        }
        play.SetPersonalMode(true);
        if(refund) play.ReturnPersonalTicket(game.Id,play.PreviewTicketReturn(game.Id)!);
        else play.ReplyToBoycott(play.PreviewBoycottReply(game.Id)!,false);
        var resumed=CoastsLoad(world);
        var end=resumed.Career!.Trips.Single().Interval!.End!;
        Assert.Equal(IntervalResult.Cancelled,end.Result);
        Assert.Equal(world.CurrentDate,end.Day);
        Assert.Null(end.HolderStamp);
        Assert.Null(end.PeerStamp);
        var live=CampaignSimulator.ForLivePilot(resumed);
        Assert.Empty(live.IntervalOffers(game.Id));
        live.AdvanceTo(game.Date);
        var final=CoastsLoad(resumed);
        var ticket=Assert.Single(final.Career!.Trips);
        Assert.Equal(refund ? PersonalTripResult.Cancelled : PersonalTripResult.StayedAway,ticket.Result);
        Assert.Equal(end,ticket.Interval!.End);
        Assert.Single(final.History,h=>h.Type==IntervalMeeting.Settlement);
        Assert.Null(CampaignSimulator.ForLivePilot(final).ReadContactBook(Mikhail,offer.Peer));
    }

    [Theory]
    [InlineData(IntervalResult.Separated)]
    [InlineData(IntervalResult.Away)]
    [InlineData(IntervalResult.Absent)]
    public void Interval_deployment_cannot_substitute_for_presence_in_a_shared_end(IntervalResult expected)
    {
        var (world,play,game,group)=HomeDesk();
        var offer=play.IntervalOffers(game.Id).First();
        play.ArrangeInterval(offer);
        if(expected==IntervalResult.Separated)
            play.ExchangeHome(Section(play,game,HomeSection.Gallery).Option!);
        else if(expected==IntervalResult.Away)
        {
            play.SetPersonalMode(false);
            var change=play.FollowClubTransition(group);
            play.AdvanceTo(change.TransferOn);
            play.SetPersonalMode(true);
            play.RegisterPersonalCredential();
            Assert.True(world.RequiresIdentification(game,offer.Peer));
        }
        else
        {
            play.AdvanceTo(game.Date.AddDays(-1));
            world.Career!.Health=1;
        }
        play.AdvanceTo(game.Date);
        var final=CoastsLoad(world);
        var end=final.Career!.Trips.Single().Interval!.End!;
        Assert.Equal(expected,end.Result);
        bool Admitted(CharacterId id)=>final.PassportStamps.Any(s=>s.FixtureId==game.Id && s.CharacterId==id);
        Assert.Equal(expected!=IntervalResult.Absent,Admitted(Mikhail));
        Assert.Equal(expected!=IntervalResult.Away,Admitted(offer.Peer));
        Assert.Null(CampaignSimulator.ForLivePilot(final).ReadContactBook(Mikhail,offer.Peer));
    }
}
