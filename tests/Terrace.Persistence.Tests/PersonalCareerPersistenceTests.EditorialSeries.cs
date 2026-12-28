using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void Editorial_series_public_print_and_real_personal_contacts_can_change_the_reply(bool trust,bool single)
    {
        var (world,game,design,home)=Hearing();
        var original=world.Organizations.Values.Single(g=>g.Name=="The Lockkeepers");
        if (!single)
        {
            world.SelectOrganization(original.Id);
            game.DecideGovernance(original.Id,GovernanceKind.Democratic);
            Assert.Equal(GovernanceKind.Democratic,world.Organizations[original.Id].Governance);
            world.SelectOrganization(PrintGroup);
        }
        ResolveMandate(world,game,false);
        foreach (var step in new[]{MotifMotion.Submit,MotifMotion.Civic})
            game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,step)!);
        game.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        game.AdvanceTo(home.Date.AddDays(1));
        var display=world.Choreographies.Single(c=>c.OrganizationId==PrintGroup).Outcome!.HistoryId;
        var peer=world.Organizations.Values.Single(g=>g.Name=="The Lockkeepers");
        foreach(var member in peer.Members.Keys)
        {
            CampaignPosition(world,member,-65);
            foreach (var colleague in world.Organizations[PrintGroup].Members.Keys)
                game.SetRelationship(new(member,colleague,0,0,true));
        }
        var offer=game.EditionOffer(PrintGroup,peer.Id)!;
        Assert.NotNull(offer);
        Assert.Equal(display,offer.Guest.Concern!.Display);
        Assert.False(offer.SharedAllowed);
        var issue=game.PublishTogether(offer,PressCredit.Separate);
        game.AdvanceTo(issue.On.AddDays(1));
        Assert.Equal(ReadingResult.Exchanged,world.TwinEditions.Last().Result);
        Assert.Null(game.PreviewLetterVote(PrintGroup,peer.Id));
        world.SelectOrganization(peer.Id);
        if (trust)
            foreach (var member in peer.Members.Keys)
                game.SetRelationship(new(member,issue.Home.Editor,15,0,true));
        var w=CoastsLoad(world);
        var live=CampaignSimulator.ForLivePilot(w);
        var review=live.PreviewLetterVote(peer.Id,PrintGroup);
        Assert.NotNull(review);
        Assert.Equal(LetterQuestion.PublicAppeal,review.Agenda.Question);
        Assert.Equal(display,review.Agenda.Source);
        Assert.True(live.EditionInPaper(peer.Id,display)!.Appeal);
        Assert.NotNull(live.PublishedNewsItem(peer.Id,display));
        Assert.Equal(single?1:4,review.Seats);
        Assert.Equal(!trust && !single,review.Passed());
        Assert.Equal(review.Seats,review.Concerns);
        Assert.Equal(trust?review.Seats:1,review.Contacts);
        Assert.Equal(review.Seats-review.Contacts,review.For);
        MotionSlot(w,single?"link-chair":trust?"link-keep":"link-end");
        var cash=w.Organizations[peer.Id].Cash;
        var old=live.DecideLetters(review);
        Assert.Equal(cash,w.Organizations[peer.Id].Cash);
        Assert.Equal(!trust && !single,w.SeriesClosedBy(PrintGroup,peer.Id)!=null);
        var saved=CoastsLoad(w);
        Assert.Equal(old,Assert.Single(saved.LetterVotes));
        Assert.Equal(ReadingResult.Exchanged,saved.TwinEditions.Last().Result);
        Assert.Equal(offer.Guest.Concern,saved.TwinEditions.Last().Guest.Concern);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(saved,j=>j["LetterVotes"]![0]!["Concerns"]=0,297));
    }

    [Theory]
    [InlineData("close")]
    [InlineData("keep")]
    [InlineData("lapse")]
    [InlineData("miss")]
    [InlineData("restore")]
    public void Editorial_series_dormancy_differs_from_an_actual_termination_and_renewal(string route)
    {
        var world=CivicPilot.Create(56,coast:CoastStart.Suspended);
        var group=world.SelectedOrganizationId!.Value;
        var outsider=world.Organizations.Keys.Single(id=>id!=group);
        var play=CampaignSimulator.ForLivePilot(world);
        var first=play.PublishTogether(play.EditionOffer(group,NorthLetter)!,PressCredit.Separate);
        Assert.Null(play.PreviewLetterVote(group,NorthLetter));
        play.AdvanceTo(first.On.AddDays(28));
        var last=play.PublishTogether(play.EditionOffer(group,NorthLetter)!,PressCredit.Shared);
        if (route=="miss") world.Organizations[NorthLetter].Members[last.Guest.Editor]=MembershipStatus.InactiveMember;
        Assert.Null(play.PreviewLetterVote(group,NorthLetter));
        play.AdvanceTo(last.On);
        Assert.Null(play.PreviewLetterVote(group,NorthLetter));
        if (route=="miss")
        {
            Assert.Equal(ReadingResult.GuestMissed,world.TwinEditions.Last().Result);
            play.AdvanceTo(last.On.AddDays(1));
        }
        else
        {
            Assert.Equal(ReadingResult.Exchanged,world.TwinEditions.Last().Result);
            Assert.True(PressLink.From(world.TwinEditions,last.On).Friends);
            play.AdvanceTo(last.On.AddDays(180));
            Assert.Equal(PressRhythm.Irregular,PressLink.From(world.TwinEditions,world.CurrentDate).Rhythm);
            play.AdvanceTo(last.On.AddDays(364));
            Assert.Null(play.PreviewLetterVote(group,NorthLetter));
            play.AdvanceTo(last.On.AddDays(365));
            Assert.Equal(PressRhythm.Dormant,PressLink.From(world.TwinEditions,world.CurrentDate).Rhythm);
            Assert.Null(world.SeriesClosedBy(group,NorthLetter));
        }
        var editor=last.Guest.Editor;
        foreach (var voter in world.Organizations[group].Members.Keys)
            play.SetRelationship(new(voter,editor,route=="keep" && voter==last.Home.Editor?8:0,0,true));
        var w=CoastsLoad(world);
        var run=CampaignSimulator.ForLivePilot(w);
        var review=run.PreviewLetterVote(group,NorthLetter);
        Assert.NotNull(review);
        Assert.Equal(route=="miss"?LetterQuestion.Missed:LetterQuestion.LongSilence,review.Agenda.Question);
        Assert.Equal(w.TwinEditions.Last().Receipt,review.Agenda.Source);
        Assert.Equal(route!="keep",review.Passed());
        Assert.Null(w.SeriesClosedBy(group,NorthLetter));
        var money=w.Organizations[group].Cash;
        var partner=w.Organizations[NorthLetter].Cash;
        var relationship=run.OrganizationRelationshipBetween(group,NorthLetter);
        if (route=="lapse")
        {
            run.AdvanceTo(review.Agenda.Until);
            Assert.NotNull(run.PreviewLetterVote(group,NorthLetter));
            run.AdvanceTo(w.CurrentDate.AddDays(1));
            Assert.Null(run.PreviewLetterVote(group,NorthLetter));
            Assert.Throws<InvalidOperationException>(()=>run.DecideLetters(review));
            Assert.Null(w.SeriesClosedBy(group,NorthLetter));
            Assert.Empty(w.LetterVotes);
            MotionSlot(w,"series-lapse");
            return;
        }
        var oldOffer=run.EditionOffer(group,NorthLetter);
        MotionSlot(w,"series-"+route);
        Assert.Throws<InvalidOperationException>(()=>run.DecideLetters(review with {For=0}));
        var vote=run.DecideLetters(review);
        Assert.Throws<InvalidOperationException>(()=>run.DecideLetters(review));
        Assert.Equal(money,w.Organizations[group].Cash);
        Assert.Equal(partner,w.Organizations[NorthLetter].Cash);
        Assert.Equal(relationship,run.OrganizationRelationshipBetween(group,NorthLetter));
        Assert.Null(run.HistoryTextFor(vote.Paper().Id,outsider));
        Assert.Equal(vote.Passed(),run.HistoryTextFor(vote.Paper().Id,NorthLetter)!=null);
        var copy=CoastsLoad(w);
        var next=CampaignSimulator.ForLivePilot(copy);
        var journal=next.ViewIceberg(group,NorthLetter);
        Assert.Contains(journal.BelowSurface,e=>e.Record==vote.Paper().Id);
        Assert.Contains(journal.BelowSurface,e=>e.Record==copy.TwinEditions[0].Receipt);
        Assert.Equal(vote.Passed(),copy.SeriesClosedBy(NorthLetter,group)!=null);
        if (!vote.Passed())
        {
            Assert.Equal(oldOffer,next.EditionOffer(group,NorthLetter));
            return;
        }
        Assert.Null(next.EditionOffer(group,NorthLetter));
        if (oldOffer!=null) Assert.Throws<InvalidOperationException>(()=>next.PublishTogether(oldOffer,PressCredit.Separate));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["FormatVersion"]=296,297));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["LetterVotes"]![0]!["For"]=0,297));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["LetterVotes"]![0]!["Agenda"]!["Until"]="2026-07-01",297));
        if (route!="restore") return;
        var plan=next.NextStoryEvening(group)!;
        Assert.NotNull(plan);
        var meeting=next.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,plan.Preview.Date,null);
        Assert.Null(next.PreviewLetterVote(group,NorthLetter));
        next.AdvanceTo(meeting.EventDate);
        Assert.Null(next.PreviewLetterVote(group,NorthLetter));
        next.AdvanceTo(meeting.EventDate.AddDays(1));
        var restore=next.PreviewLetterVote(group,NorthLetter);
        Assert.NotNull(restore);
        Assert.Equal(LetterQuestion.Resume,restore.Agenda.Question);
        Assert.True(restore.Passed());
        MotionSlot(copy,"series-ready");
        var before=copy.Organizations[group].Cash;
        next.DecideLetters(restore);
        Assert.Equal(before,copy.Organizations[group].Cash);
        Assert.Null(copy.SeriesClosedBy(group,NorthLetter));
        Assert.Null(next.PreviewLetterVote(group,NorthLetter));
        for (int i=0;i<30 && next.EditionOffer(group,NorthLetter)==null;i++)
            next.AdvanceTo(copy.CurrentDate.AddDays(7));
        var resumed=next.EditionOffer(group,NorthLetter);
        Assert.NotNull(resumed);
        var third=next.PublishTogether(resumed,PressCredit.Separate);
        Assert.Equal(copy.TwinEditions[1].Receipt,third.Previous);
        next.AdvanceTo(third.On);
        Assert.Equal(ReadingResult.Exchanged,copy.TwinEditions.Last().Result);
        next.AdvanceTo(new DateOnly(2031,12,30));
        var past=CoastsLoad(copy);
        Assert.Equal(3,PressLink.From(past.EditionsOf(group,NorthLetter),past.CurrentDate).Exchanges);
        Assert.Equal(copy.LetterVotes,past.LetterVotes);
        Assert.Null(past.SeriesClosedBy(group,NorthLetter));
        MotionSlot(past,"series-past");
    }
}
