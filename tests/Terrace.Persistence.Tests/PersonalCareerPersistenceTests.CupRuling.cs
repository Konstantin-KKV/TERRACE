using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState CupClash(bool conflicting=true,bool nextDay=false,bool overseas=true,bool save=false)
    {
        var (w,a,b,_)=ColumnsWorld(overseas);
        var game=CampaignSimulator.ForLivePilot(w);
        game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b)));
        var signed=game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b),o=>o.Reply==StandReply.Sport)).Latest();
        var due=signed.Due!.Value;
        w.SelectOrganization(b);
        if (nextDay) game.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.NotNull(w.DueAsVisitor(b,due));
        if (save) SavePriorities(w,"conflict");
        if (conflicting)
        {
            var paid=game.ScheduleCommunityEvent(b,CommunityEventKind.Culture,CommunityEventScale.Local,due,null);
            Assert.Equal(35m,paid.Cost);
        }
        else w.Organizations[b].Members[signed.People.Last()]=MembershipStatus.InactiveMember;
        var copy=CivicSave(w);
        var sim=CampaignSimulator.ForLivePilot(copy);
        sim.AdvanceTo(due);
        Assert.Equal(StandReply.ShortSide,Assert.Single(copy.StandDebates).Latest().Reply);
        return CivicSave(copy);
    }

    private static DateOnly FreeCupDate(WorldState w,OrganizationId group,int lead=6)
    {
        return Enumerable.Range(lead,30-lead).Select(n=>w.CurrentDate.AddDays(n)).First(date=>
            !w.Fixtures.Any(f=>f.Date==date && (f.HomeClubId==w.Organizations[group].ClubId || f.AwayClubId==w.Organizations[group].ClubId)));
    }

    private static WorldState ShiftAfterClash(WorldState w,bool serve,bool meet)
    {
        var d=w.StandDebates.Single();
        var date=d.Latest().On;
        var sim=CampaignSimulator.ForLivePilot(w);
        if (serve)
        {
            var shift=sim.ScheduleCommunityEvent(d.Other,CommunityEventKind.Culture,CommunityEventScale.Local,FreeCupDate(w,d.Other,3),null);
            sim.AdvanceTo(shift.EventDate);
            var outcome=w.CommunityEvents.Single(e=>e.Id==shift.Id).Outcome!;
            Assert.Equal(CommunityEventResult.Completed,outcome.Result);
            Assert.Contains(d.Entries[^2].People.Skip(2),id=>outcome.Participants.Contains(id));
        }
        sim.AdvanceTo(date.AddDays(13));
        if (meet) sim.HoldOpenMeeting(d.Other,d.Owner);
        Assert.Null(sim.CupReview(d.Other,d.Ruling!.Notice));
        sim.AdvanceTo(date.AddDays(14));
        return CivicSave(w);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void Cup_hold_needs_two_receipts_for_review_or_lapses_after_28_days(bool serve,bool meet)
    {
        var w=CupClash(nextDay:serve,save:serve && meet);
        var d=Assert.Single(w.StandDebates);
        var guest=d.Other;
        var hold=Assert.IsType<CupRuling>(d.Ruling);
        Assert.Null(w.CupHold(d.Owner));
        Assert.Equal(hold,w.CupHold(guest)!.Ruling);
        Assert.Equal(2,d.Latest().People.Count);
        Assert.Equal(w.CurrentDate,hold.On);
        var sim=CampaignSimulator.ForLivePilot(w);
        var funds=w.Organizations[guest].Cash;
        var day=FreeCupDate(w,guest);
        const CommunityEventKind cup=CommunityEventKind.Tournament;
        const CommunityEventScale scale=CommunityEventScale.Local;
        Assert.Equal(CupRuling.CalendarReason,sim.PreviewCommunityEvent(guest,cup,scale,day).Funding.First().UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(guest,cup,scale,day,null));
        Assert.Empty(sim.ProgrammeOffers(guest,cup,scale,day));
        Assert.Equal(funds,w.Organizations[guest].Cash);
        Assert.Null(sim.PreviewCommunityEvent(guest,CommunityEventKind.Charity,scale,day).Funding.First().UnavailableReason);
        var copy=ShiftAfterClash(w,serve,meet);
        var live=CampaignSimulator.ForLivePilot(copy);
        var proof=live.CupReview(guest,hold.Notice);
        var cash=copy.Organizations[guest].Cash;
        if (serve && meet)
        {
            SavePriorities(copy,"review");
            Assert.NotNull(proof);
            Assert.Throws<InvalidOperationException>(()=>live.RequestCupReview(guest,hold.Notice,proof with {Meeting=d.Meeting}));
            Assert.Throws<InvalidOperationException>(()=>live.RequestCupReview(d.Owner,hold.Notice,proof));
            Assert.Equal(proof,live.RequestCupReview(guest,hold.Notice,proof).Evidence);
            Assert.Throws<InvalidOperationException>(()=>live.RequestCupReview(guest,hold.Notice,proof));
            Assert.Equal(cash,copy.Organizations[guest].Cash);
        }
        else
        {
            Assert.Null(proof);
            live.AdvanceTo(hold.Ends().AddDays(-1));
            Assert.NotNull(CivicSave(copy).CupHold(guest));
            if (meet) SavePriorities(copy,"lapse");
            live.AdvanceTo(hold.Ends());
        }
        Assert.Null(copy.CupHold(guest));
        var back=CivicSave(copy);
        Assert.Equal(serve && meet ? hold.ReviewOn() : hold.Ends(),back.StandDebates.Single().Ruling!.Return!.On);
        var next=CampaignSimulator.ForLivePilot(back);
        var payment=next.ScheduleCommunityEvent(guest,cup,scale,FreeCupDate(back,guest),null);
        Assert.Equal(65m,payment.Cost);
        next.AdvanceTo(back.CurrentDate.AddYears(5));
        Assert.Equal(hold.Notice,CivicSave(back).StandDebates[0].Ruling!.Notice);
    }

    [Fact]
    public void Cup_hold_does_not_subsidize_recovery_when_the_local_group_cannot_pay()
    {
        var w=CupClash(overseas:false);
        var d=Assert.Single(w.StandDebates);
        var hold=d.Ruling!;
        var sim=CampaignSimulator.ForLivePilot(w);
        var before=w.Organizations[d.Other].Cash;
        Assert.True(before<35m);
        Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(d.Other,CommunityEventKind.Culture,
            CommunityEventScale.Local,FreeCupDate(w,d.Other),null));
        Assert.Equal(before,w.Organizations[d.Other].Cash);
        sim.AdvanceTo(hold.Ends());
        Assert.Null(CivicSave(w).CupHold(d.Other));
    }

    [Fact]
    public void Cup_hold_never_follows_individual_absence_alone()
    {
        var w=CupClash(false);
        var d=w.StandDebates.Single();
        Assert.Equal(3,d.Latest().People.Count);
        Assert.Null(d.Ruling);
        Assert.Null(w.CupHold(d.Other));
        Assert.DoesNotContain(w.History,h=>h.Type==CupRuling.Issued);
    }

    [Fact]
    public void Cup_hold_history_is_bilateral_and_only_the_hosts_one_reliability_point_returns()
    {
        var w=ShiftAfterClash(CupClash(),true,true);
        var live=CampaignSimulator.ForLivePilot(w);
        var d=Assert.Single(w.StandDebates);
        var third=w.Organizations.Keys.First(id=>id!=d.Owner && id!=d.Other);
        var hold=d.Ruling!;
        var prior=w.OrganizationRelationships.Single(r=>r.From==d.Owner && r.To==d.Other);
        var guest=w.OrganizationRelationships.Single(r=>r.From==d.Other && r.To==d.Owner);
        var proof=live.CupReview(d.Other,hold.Notice)!;
        var i=w.OrganizationRelationships.IndexOf(prior);
        w.OrganizationRelationships[i]=prior with {Trust=-1};
        Assert.Null(live.CupReview(d.Other,hold.Notice));
        Assert.Throws<InvalidOperationException>(()=>live.RequestCupReview(d.Other,hold.Notice,proof));
        w.OrganizationRelationships[i]=prior;
        var receipt=live.RequestCupReview(d.Other,hold.Notice,proof);
        var copy=CivicSave(w);
        var reader=CampaignSimulator.ForLivePilot(copy);
        var expected=prior.WithDelta(0,0,1,w.CurrentDate,receipt.Record);
        Assert.Contains(expected,copy.OrganizationRelationships);
        Assert.Contains(guest,copy.OrganizationRelationships);
        foreach (var id in new[]{hold.Notice,receipt.Record})
        {
            var paper=copy.History.Single(h=>h.Id==id);
            Assert.True(reader.IsHistoryVisibleTo(paper,d.Owner));
            Assert.True(reader.IsHistoryVisibleTo(paper,d.Other));
            Assert.False(reader.IsHistoryVisibleTo(paper,third));
        }
        foreach (var viewer in new[]{d.Owner,d.Other,third})
        {
            var view=reader.ViewIceberg(viewer,viewer==d.Other ? d.Owner : d.Other);
            Assert.DoesNotContain(view.AboveSurface,line=>line.Basis=="Cup register");
            var lines=view.BelowSurface.Where(line=>line.Basis=="Cup register").ToArray();
            Assert.Equal(viewer==third ? 0 : 2,lines.Length);
            Assert.All(lines,line=>Assert.Single(line.WordingValues));
        }
    }

    [Fact]
    public void Cup_hold_rejects_replaced_shift_notice_meeting_audience_or_date()
    {
        var w=ShiftAfterClash(CupClash(),true,true);
        var live=CampaignSimulator.ForLivePilot(w);
        var d=w.StandDebates.Single();
        var hold=d.Ruling!;
        var end=live.RequestCupReview(d.Other,hold.Notice,live.CupReview(d.Other,hold.Notice)!);
        var good=CivicSave(w);
        var returned=good.StandDebates.Single().Ruling!;
        foreach(var bad in new CupRuling?[]{null,hold,returned with {Conflict=d.Latest().Cup!.Value},
            returned with {On=hold.On.AddDays(1)},returned with {Return=end with {On=hold.On}},
            returned with {Return=end with {Evidence=end.Evidence! with {Meeting=d.Meeting}}}})
        {
            w.StandDebates[0]=d with {Ruling=bad};
            Assert.Throws<InvalidDataException>(()=>CivicSave(w));
        }
        var i=good.History.FindIndex(h=>h.Id==hold.Notice);
        good.History[i]=good.History[i] with {RestrictedTo=null};
        Assert.Throws<InvalidDataException>(()=>CivicSave(good));
    }
}
