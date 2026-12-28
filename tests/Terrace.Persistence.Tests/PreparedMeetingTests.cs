using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void PreparedMeeting_trades_an_understaffed_open_room_for_two_real_shifts(int seed)
    {
        var w=CampaignFactory.CreateNewCampaign(seed);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.SelectedOrganizationId!.Value;
        var day=w.CurrentDate.AddDays(4);
        var before=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        var original=s.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Open,day);
        Assert.True(original.ExpectedParticipants<original.Required);
        Assert.Equal(52.5m,original.Cost);
        Assert.Null(s.PreparedFor(owner,CommunityEventKind.Culture,CommunityEventScale.Open,day,null));
        var option=s.FindPreparedMeeting(owner,CommunityEventKind.Culture,CommunityEventScale.Open,day,null)!;
        Assert.Equal((day,CommunityEventScale.Local,35m,9m),(option.Day,option.Scale,option.Fee,option.Supplies));
        Assert.NotEqual(option.First.Worker,option.Second.Worker);
        Assert.Throws<InvalidOperationException>(()=>s.BookPreparedMeeting(option with {Second=option.First}));
        Assert.Equal(before,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
        if(seed==99) EndSlot(w,"smaller");
        var selected=s.BookPreparedMeeting(option);
        Assert.Equal(option.OrdinaryAfter,w.Organizations[owner].Cash);
        Assert.Equal(2,selected.Team!.Jobs.Length);
        Assert.Empty(s.CrewOffers(selected.Id));
        Assert.Throws<InvalidOperationException>(()=>s.BookPreparedMeeting(option));
        Assert.Equal(before.Item3+3,w.Transactions.Count);
        s.AdvanceTo(day);
        Assert.Equal(2,EventTeam.Credits(w,owner,day).Count());
        var control=CampaignFactory.CreateNewCampaign(seed);
        var live=CampaignSimulator.ForLivePilot(control);
        var failed=live.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Open,day,null);
        live.AdvanceTo(day);
        Assert.NotEqual(CommunityEventResult.Completed,control.CommunityEvents.Single(e=>e.Id==failed.Id).Outcome!.Result);
        Assert.True(s.CommunityStanding(owner)>live.CommunityStanding(owner));
        Saved(w,(p,store)=>Assert.Equal(2,EventTeam.Credits(store.Load(p),owner,day).Count()));
    }

    [Fact]
    public void PreparedMeeting_waits_for_a_free_week_and_never_undoes_a_prior_commitment()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.SelectedOrganizationId!.Value;
        s.RecruitMember(owner,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005")));
        s.RecruitMember(owner,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        var reading=w.CurrentDate.AddDays(3);
        var first=s.FindPreparedMeeting(owner,CommunityEventKind.Culture,CommunityEventScale.Local,reading,null)!;
        var initial=s.BookPreparedMeeting(first);
        var sorting=s.BookPreparedMeeting(s.FindPreparedMeeting(owner,CommunityEventKind.Charity,
            CommunityEventScale.Local,reading.AddDays(1),null)!);
        Assert.Equal(4,initial.Team!.Jobs.Concat(sorting.Team!.Jobs).Select(j=>j.Worker).Distinct().Count());
        var request=reading.AddDays(2);
        var eligible=s.FindPreparedMeeting(owner,CommunityEventKind.Tournament,CommunityEventScale.Local,request,null)!;
        Assert.True(eligible.Day>request);
        Assert.True(eligible.Day>=reading.AddDays(7));
        Assert.Null(s.PreparedFor(owner,CommunityEventKind.Tournament,CommunityEventScale.Local,request,null));
        Assert.Null(s.FindPreparedMeeting(owner,CommunityEventKind.Tournament,CommunityEventScale.Local,w.CurrentDate.AddDays(31),null));
        Assert.Null(s.FindPreparedMeeting(owner,CommunityEventKind.Charity,CommunityEventScale.Open,request,null));
        EndSlot(w,"later");
        var second=s.BookPreparedMeeting(eligible);
        Assert.Equal(initial,w.CommunityEvents.First(e=>e.Id==initial.Id));
        s.AdvanceTo(second.EventDate);
        Assert.Equal(6,EventTeam.Credits(w,owner,second.EventDate).Count());
        Saved(w,(p,store)=>Assert.Equal(3,store.Load(p).CommunityEvents.Count(e=>e.Team!=null)));
    }

    [Fact]
    public void PreparedMeeting_never_charges_extra_shifts_to_donors_or_accepts_a_stale_quote()
    {
        var w=CampaignStories.Create(99,OpeningKind.Tidegate);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.Opening!.Group;
        var day=w.CurrentDate.AddDays(4);
        var offer=s.PreparedFor(owner,CommunityEventKind.Charity,CommunityEventScale.Local,day,null)!;
        var fund=s.HoldFundraiser(owner,DepotPantry.Appeal);
        Assert.Null(s.FindPreparedMeeting(owner,CommunityEventKind.Culture,CommunityEventScale.Open,day,fund.Id));
        var quote=s.FindPreparedMeeting(owner,CommunityEventKind.Charity,CommunityEventScale.Local,day,fund.Id)!;
        Assert.Equal(offer.OrdinaryAfter+quote.Fee,quote.OrdinaryAfter);
        Assert.Equal(300,quote.RestrictedBefore);
        EndSlot(w,"donors");
        Saved(w,(p,store)=>
        {
            var copy=store.Load(p);
            var active=CampaignSimulator.ForLivePilot(copy);
            var scheduled=active.BookPreparedMeeting(quote);
            Assert.Equal(240,copy.RestrictedFunds.Single().Balance);
            Assert.Equal(751,copy.Organizations[owner].Cash);
            active.AdvanceTo(day);
            Assert.Equal(2,EventTeam.Credits(copy,owner,day).Count());
            store.Save(copy,p);
            Assert.Equal(scheduled.Team!.Lead,store.Load(p).CommunityEvents.Single(e=>e.Id==scheduled.Id).Team!.Lead);
        });
        s.AdvanceTo(w.CurrentDate.AddDays(1));
        var before=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>s.BookPreparedMeeting(quote));
        Assert.Equal(before,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
    }
}
