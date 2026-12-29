using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("keep", StandReply.NoMandate)]
    [InlineData("move", StandReply.Reconciled)]
    [InlineData("withdraw", StandReply.Withdraw)]
    [InlineData("leave", StandReply.NoMandate)]
    [InlineData("later", StandReply.Reconciled)]
    [InlineData("conflict", StandReply.NoMandate)]
    public void ReviewDate_same_delegates_can_move_one_paid_clash_without_buying_consent(string path, StandReply final)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var home = world.SelectedOrganizationId!.Value;
        var away = world.Organizations.Keys.Single(k => k != home);
        var sim = CampaignSimulator.ForLivePilot(world);
        DebateEntry Choose(StandReply action) => sim.ReplyToProgramme(
            Assert.Single(sim.ProgrammeReplies(home,away), o => o.Reply == action)).Latest();

        sim.HoldOpenMeeting(home,away);
        Choose(StandReply.Invite);
        if (path == "later")
        {
            Choose(StandReply.Postpone);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        var original = Choose(StandReply.Mediate);
        var day = original.Due!.Value;
        Assert.DoesNotContain(sim.ProgrammeReplies(home,away), o => o.Reply == StandReply.MoveReview);
        if (path == "move") MotionSlot(world, "before-reserve");
        var booked = sim.ScheduleCommunityEvent(home,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        var otherCash = world.Organizations[away].Cash;
        var paid = world.Transactions.Count;
        var cash = world.Organizations[home].Cash;
        world = ReopenMotion(world);
        sim = CampaignSimulator.ForLivePilot(world);
        var alternate = Assert.Single(sim.ProgrammeReplies(home,away), o => o.Reply == StandReply.MoveReview);
        Assert.Equal(booked.Id,alternate.ClashesWith);
        Assert.Equal(day.AddDays(7),alternate.Due);
        Assert.Empty(sim.ProgrammeReplies(away,home));
        Assert.Throws<InvalidOperationException>(() => sim.ReplyToProgramme(alternate with { ClashesWith=null }));
        Assert.Throws<InvalidOperationException>(() => sim.ReplyToProgramme(alternate with { Due=day }));
        if (path == "move") MotionSlot(world, "overlap");
        if (path != "keep")
        {
            var revised = sim.ReplyToProgramme(alternate).Latest();
            Assert.Equal(original.People,revised.People);
            Assert.Equal(paid,world.Transactions.Count);
            Assert.Equal(cash,world.Organizations[home].Cash);
            Assert.Equal(otherCash,world.Organizations[away].Cash);
            Assert.Throws<InvalidOperationException>(() => sim.ReplyToProgramme(alternate));
            Assert.DoesNotContain(sim.ProgrammeReplies(home,away), o => o.Reply == StandReply.MoveReview);
            var paper = world.History.Single(h => h.Id == revised.Record);
            Assert.Equal(new[]{home,away},paper.RestrictedTo);
            Assert.DoesNotContain(booked.Id.Value,paper.RelatedEntityIds);
            var moved = world.StandDebates.Single().Entries.Count - 1;
            Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j=>j["FormatVersion"]=315,316));
            Assert.Throws<InvalidDataException>(() => ReopenMotion(world,
                j=>j["StandDebates"]![0]!["Entries"]![moved]!["Due"]="2026-07-14",316));
            world = ReopenMotion(world);
            sim = CampaignSimulator.ForLivePilot(world);
            if (path == "withdraw") Choose(StandReply.Withdraw);
            if (path == "leave") world.Organizations[away].Members[original.People[1]]=MembershipStatus.InactiveMember;
        }
        sim.AdvanceTo(day);
        world = ReopenMotion(world);
        Assert.NotNull(world.CommunityEvents.Single(e => e.Id==booked.Id).Outcome);
        if (path is "move" or "leave" or "later" or "conflict")
            Assert.Equal(StandReply.MoveReview,world.StandDebates.Single().Latest().Reply);
        sim = CampaignSimulator.ForLivePilot(world);
        if (path=="conflict")
        {
            MotionSlot(world,"second-date");
            sim.ScheduleCommunityEvent(home,CommunityEventKind.Culture,CommunityEventScale.Local,day.AddDays(7),null);
            Assert.DoesNotContain(sim.ProgrammeReplies(home,away), o => o.Reply==StandReply.MoveReview);
        }
        sim.AdvanceTo(day.AddDays(7));
        world = ReopenMotion(world);
        var debate = world.StandDebates.Single();
        Assert.Equal(final,debate.Latest().Reply);
        if (final == StandReply.Reconciled)
        {
            Assert.Equal(original.People,debate.Latest().People);
            foreach (var side in new[] { home, away })
            {
                var tie = world.OrganizationRelationships.Single(t=>t.From==side);
                Assert.Equal(debate.Latest().Record,tie.LastHistoryId);
            }
        }
        if (final == StandReply.NoMandate) Assert.Single(debate.Latest().People);
        Assert.Single(world.Transactions,t => t.Id==booked.TransactionId);
        Assert.Equal(path=="later"?5:path=="keep"?3:4,debate.Entries.Count);
        Assert.Empty(CampaignSimulator.ForLivePilot(world).ProgrammeReplies(home,away));
        if (path == "move")
        {
            MotionSlot(world,"after-review");
            CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2031,7,1));
            Assert.Equal(debate.Latest().Record,ReopenMotion(world).StandDebates[0].Latest().Record);
        }
    }
}
