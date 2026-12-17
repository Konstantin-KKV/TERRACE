using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class StandDebateTests
{
    private static readonly OrganizationId Host=new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Peer=new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    private static WorldState Load(WorldState state,bool reject=false)
    {
        var path=Path.Combine(Path.GetTempPath(),$"terrace-debate-{Guid.NewGuid():N}.json");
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

    private static StandDebate Apply(CampaignSimulator sim,StandReply reply)
    {
        var option=Assert.Single(sim.ProgrammeReplies(Host,Peer),o=>o.Reply==reply);
        return sim.ReplyToProgramme(option);
    }

    [Theory]
    [InlineData(0,20)]
    [InlineData(1,16)]
    [InlineData(2,0)]
    public void Depot_shift_changes_reliability_without_rewriting_the_rivalry(int missing,int parcels)
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=new CampaignSimulator(w);
        sim.HoldOpenMeeting(Host,Peer);
        sim.Execute(new ResolveEventCommand(sim.PendingPlayerEvents().Single().Id,"advance-funds"));
        sim.AdvanceTo(w.CurrentDate.AddDays(40));
        var debt=Assert.Single(w.RelationshipFacts,g=>g.IsOpen && g.Kind==RelationshipFactKind.Obligation &&
            g.DefaultedOn!=null && g.From==Peer && g.To==Host);
        var complaint=Assert.Single(w.RelationshipFacts,g=>g.IsOpen && g.Kind==RelationshipFactKind.Grievance &&
            g.From==Host && g.To==Peer);
        sim.HoldOpenMeeting(Host,Peer);
        Apply(sim,StandReply.Invite);
        decimal paidBy=w.Organizations[Host].Cash,guest=w.Organizations[Peer].Cash;
        var before=w.OrganizationRelationships.Where(t=>t.From==Host && t.To==Peer || t.From==Peer && t.To==Host).ToList();
        Assert.Equal(2,before.Count);
        var entry=Apply(sim,StandReply.Drive).Latest();
        Assert.Equal(4,entry.People.Distinct().Count());
        Assert.Equal(paidBy-60,w.Organizations[Host].Cash);
        Assert.Equal(guest,w.Organizations[Peer].Cash);
        w=Load(w);
        foreach (var id in entry.People.TakeLast(missing)) w.Organizations[Peer].Members[id]=MembershipStatus.InactiveMember;
        new CampaignSimulator(w).AdvanceTo(entry.Due!.Value);
        w=Load(w);
        var outcome=w.StandDebates.Single().Latest();
        var drive=w.CommunityEvents.Single(e=>e.Id==entry.Cup);
        Assert.Equal(CommunityEventKind.Charity,drive.Kind);
        Assert.Null(drive.FundId);
        Assert.Equal(missing<2 ? StandReply.Distributed : StandReply.Unstaffed,outcome.Reply);
        Assert.Equal(drive.Outcome!.Participants,outcome.People);
        Assert.Equal(entry.People.Take(4-missing),outcome.People);
        Assert.Equal(parcels,drive.Outcome.Impact);
        Assert.Equal(parcels>0,drive.Outcome.CollectibleId!=null);
        Assert.Single(w.Transactions,t=>t.Id==drive.TransactionId && t.Amount==-60);
        Assert.Contains(debt,w.RelationshipFacts);
        Assert.Contains(complaint,w.RelationshipFacts);
        Assert.Equal(new[]{Host,Peer},w.History.Single(h=>h.Id==outcome.Record).RestrictedTo);
        foreach(var edge in before)
            Assert.Contains(edge.WithDelta(0,0,parcels>0 ? 2 : -1,outcome.On,outcome.Record),w.OrganizationRelationships);
        Assert.Empty(new CampaignSimulator(w).ProgrammeReplies(Host,Peer));
    }

    [Fact]
    public void Depot_rejects_changed_names_and_insufficient_help_before_payment()
    {
        var w=Opening();
        var sim=new CampaignSimulator(w);
        var pending=sim.ProgrammeReplies(Host,Peer).Single(f=>f.Reply==StandReply.Drive);
        var crew=pending.Shift!;
        var cash=w.Organizations[Host].Cash;
        var sequence=w.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.ReplyToProgramme(pending with {Shift=crew with {Local=crew.Visitor}}));
        w.Organizations[Peer].Members[crew.VisitingLead]=MembershipStatus.InactiveMember;
        Assert.Throws<InvalidOperationException>(()=>sim.ReplyToProgramme(pending));
        Assert.DoesNotContain(sim.ProgrammeReplies(Host,Peer),f=>f.Reply==StandReply.Drive);
        Assert.Equal(sequence,w.IdentifierSequence);
        Assert.Equal(cash,w.Organizations[Host].Cash);
        Assert.Empty(w.CommunityEvents);
        Assert.Equal(StandReply.Invite,w.StandDebates.Single().Latest().Reply);
    }

    [Fact]
    public void Depot_cannot_be_loaded_as_a_tournament_or_a_pre_drive_format()
    {
        var w=Opening();
        var entry=Apply(new CampaignSimulator(w),StandReply.Drive).Latest();
        var item=w.CommunityEvents.Single(e=>e.Id==entry.Cup);
        var path=Path.Combine(Path.GetTempPath(),$"terrace-depot-{Guid.NewGuid():N}.json");
        try
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var j=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(137,j["FormatVersion"]!.GetValue<int>());
            j["FormatVersion"]=136;
            File.WriteAllText(path,j.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        }
        finally { File.Delete(path); }
        w.CommunityEvents[w.CommunityEvents.IndexOf(item)]=item with {Kind=CommunityEventKind.Tournament};
        Load(w,true);
    }

    private static WorldState Opening()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.Empty(sim.ProgrammeReplies(Host,Peer));
        sim.HoldOpenMeeting(Host,Peer);
        var offer=Assert.Single(sim.ProgrammeReplies(Host,Peer));
        var cash=w.Organizations[Host].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.ReplyToProgramme(offer with {Previous=default}));
        sim.ReplyToProgramme(offer);
        Assert.Throws<InvalidOperationException>(()=>sim.ReplyToProgramme(offer));
        Assert.Equal(cash,w.Organizations[Host].Cash);
        return Load(w);
    }

    [Theory]
    [InlineData(StandReply.Decline,StandReply.Decline)]
    [InlineData(StandReply.Discuss,StandReply.Discuss)]
    [InlineData(StandReply.Mediate,StandReply.Reconciled)]
    [InlineData(StandReply.Sport,StandReply.Played)]
    [InlineData(StandReply.Accept,StandReply.JointReport)]
    public void The_two_sides_keep_their_actual_evidence_after_a_paid_meeting(StandReply choice,StandReply expected)
    {
        var w=Opening();
        var sim=CampaignSimulator.ForLivePilot(w);
        var starting=w.Organizations[Host].Cash;
        var ask=Apply(sim,choice);
        Assert.Equal(choice,ask.Latest().Reply);
        Assert.Equal(starting-(choice==StandReply.Sport ? 65m : 0m),w.Organizations[Host].Cash);
        if (ask.Latest().Match is { } game)
            sim.ConfirmMatchdayPlan(Host,game,MatchdayPlanCatalog.HomeBanner);
        w=Load(w);
        sim=CampaignSimulator.ForLivePilot(w);
        if (ask.Latest().Due is { } due) sim.AdvanceTo(due);
        w=Load(w);
        var item=Assert.Single(w.StandDebates).Latest();
        Assert.Equal(expected,item.Reply);
        Assert.Null(item.Due);
        if (item.Reply==StandReply.JointReport)
        {
            var plans=w.MatchdayPlans.Where(p=>p.FixtureId==item.Match && p.Outcome?.Attendance>0).ToArray();
            Assert.Equal(2,plans.Length);
            Assert.Equal(plans.SelectMany(p=>p.Outcome!.Attendees).OrderBy(id=>id.Value),item.People.OrderBy(id=>id.Value));
        }
        else if (choice!=StandReply.Sport) Assert.Equal(2,item.People.Count);
        if (choice==StandReply.Sport)
        {
            var cup=w.CommunityEvents.Single(e=>e.Id==item.Cup);
            Assert.Equal(4,item.People.Count);
            Assert.Equal(item.People,cup.Outcome!.Participants);
            Assert.Equal(CommunityEventResult.Completed,cup.Outcome.Result);
            Assert.Single(w.Transactions,t=>t.Id==cup.TransactionId && t.Amount==-65);
            Assert.Equal(2,item.People.Count(id=>w.Organizations[Peer].Members.ContainsKey(id)));
        }
        if (choice!=StandReply.Decline)
        {
            var tie=w.OrganizationRelationships.Single(t=>t.From==Peer && t.To==Host);
            Assert.Equal(item.Record,tie.LastHistoryId);
        }
        var final=w.History.Single(h=>h.Id==item.Record);
        Assert.Equal(new[]{Host,Peer},final.RestrictedTo);
        Assert.Empty(CampaignSimulator.ForLivePilot(w).ProgrammeReplies(Host,Peer));
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2031,9,1));
        var late=Load(w);
        Assert.Contains(late.History,h=>h.Id==item.Record && h.RelatedEntityIds.SequenceEqual(final.RelatedEntityIds));
        Assert.Empty(CampaignSimulator.ForLivePilot(late).ProgrammeReplies(Host,Peer));
    }

    [Fact]
    public void Extension_and_cancellation_give_no_points_and_do_not_erase_a_paid_home_plan()
    {
        var w=Opening();
        var sim=CampaignSimulator.ForLivePilot(w);
        var until=Apply(sim,StandReply.Postpone).Latest().Due!.Value;
        Assert.Equal(14,until.DayNumber-w.CurrentDate.DayNumber);
        Assert.Single(sim.ProgrammeReplies(Host,Peer));
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.DoesNotContain(sim.ProgrammeReplies(Host,Peer),o=>o.Reply==StandReply.Postpone);
        var match=Apply(sim,StandReply.Accept).Latest().Match!.Value;
        sim.ConfirmMatchdayPlan(Host,match,MatchdayPlanCatalog.HomeBanner);
        var before=w.Organizations[Host].Cash;
        Apply(sim,StandReply.Withdraw);
        Assert.Equal(before,w.Organizations[Host].Cash);
        sim.AdvanceTo(until);
        w=Load(w);
        Assert.Equal(StandReply.Withdraw,w.StandDebates.Single().Latest().Reply);
        Assert.NotEmpty(w.MatchdayPlans.Single(p=>p.OrganizationId==Host && p.FixtureId==match).Outcome!.Attendees);
    }

    [Fact]
    public void Silence_expires_once_with_a_directed_reliability_cost()
    {
        var w=Opening();
        var until=w.StandDebates.Single().Latest().Due!.Value;
        CampaignSimulator.ForLivePilot(w).AdvanceTo(until.AddDays(30));
        w=Load(w);
        var closed=w.StandDebates.Single().Latest();
        Assert.Equal(StandReply.Expired,closed.Reply);
        Assert.Equal(until,closed.On);
        Assert.Equal(-1,w.OrganizationRelationships.Single(r=>r.From==Peer && r.To==Host).Reliability);
        Assert.Equal(0,w.OrganizationRelationships.Single(r=>r.From==Host && r.To==Peer).Reliability);
    }

    [Fact]
    public void A_missing_guest_cannot_be_substituted_and_the_organizer_is_charged_once()
    {
        var w=Opening();
        var sim=CampaignSimulator.ForLivePilot(w);
        var booking=Apply(sim,StandReply.Sport).Latest();
        var guest=booking.People.Last();
        w.Organizations[Peer].Members[guest]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(booking.Due!.Value);
        w=Load(w);
        var result=w.StandDebates.Single().Latest();
        Assert.Equal(StandReply.ShortSide,result.Reply);
        Assert.DoesNotContain(guest,result.People);
        var cup=w.CommunityEvents.Single(e=>e.Id==booking.Cup);
        Assert.Null(cup.Outcome!.CollectibleId);
        Assert.Equal(0,cup.Outcome.Impact);
        Assert.Single(w.Transactions,t=>t.Id==cup.TransactionId);
    }

    [Fact]
    public void A_peer_can_refuse_a_tournament_before_the_fee_and_a_record_cannot_be_reassigned()
    {
        var w=Opening();
        var sim=CampaignSimulator.ForLivePilot(w);
        var edge=w.OrganizationRelationships.Single(t=>t.From==Peer && t.To==Host);
        w.OrganizationRelationships[w.OrganizationRelationships.IndexOf(edge)]=edge with {Trust=-10};
        var before=w.Organizations[Host].Cash;
        var declined=Apply(sim,StandReply.Sport);
        Assert.Equal(StandReply.Refused,declined.Latest().Reply);
        Assert.Equal(before,w.Organizations[Host].Cash);
        Assert.Empty(w.CommunityEvents);
        Load(w);
        foreach (var fake in new[]{declined with {Meeting=default},declined with {Other=Host},
            declined with {Entries=[declined.Entries[0],declined.Latest() with {Reply=StandReply.Played}]},
            declined with {Entries=[declined.Entries[0],declined.Latest() with {People=[]}]}})
        {
            w.StandDebates[0]=fake;
            Load(w,true);
        }
        w.StandDebates.Clear();
        Load(w,true);
    }

    [Theory]
    [InlineData(true, StandReply.SingleReport)]
    [InlineData(false, StandReply.EmptyReport)]
    public void A_report_requires_real_matchday_attendance(bool live,StandReply expected)
    {
        var w=Opening();
        var sim=live ? CampaignSimulator.ForLivePilot(w) : new CampaignSimulator(w);
        var booking=Apply(sim,StandReply.Accept).Latest();
        sim.AdvanceTo(booking.Due!.Value);
        w=Load(w);
        var result=w.StandDebates.Single().Latest();
        Assert.Equal(expected,result.Reply);
        Assert.DoesNotContain(result.People,w.Organizations[Host].Members.ContainsKey);
        if (!live) Assert.Empty(result.People);
    }

    [Fact]
    public void A_delegate_who_left_cannot_approve_a_joint_credit()
    {
        var w=Opening();
        var sim=CampaignSimulator.ForLivePilot(w);
        var review=Apply(sim,StandReply.Mediate).Latest();
        var guest=review.People.Last();
        w.Organizations[Peer].Members[guest]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(review.Due!.Value);
        var result=Load(w).StandDebates.Single().Latest();
        Assert.Equal(StandReply.NoMandate,result.Reply);
        Assert.Equal(review.People.First(),Assert.Single(result.People));
    }

    [Fact]
    public void A_missed_advance_is_not_wiped_by_a_fresh_meeting()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=new CampaignSimulator(w);
        sim.HoldOpenMeeting(Host,Peer);
        sim.Execute(new ResolveEventCommand(sim.PendingPlayerEvents().Single().Id,"advance-funds"));
        sim.AdvanceTo(w.CurrentDate.AddDays(40));
        Assert.Contains(w.History,h=>h.Type=="ObligationMissed");
        sim.HoldOpenMeeting(Host,Peer);
        Apply(sim,StandReply.Invite);
        var before=w.Organizations[Host].Cash;
        Assert.Equal(StandReply.Refused,Apply(sim,StandReply.Sport).Latest().Reply);
        w=Load(w);
        Assert.Contains(w.RelationshipFacts,g=>g.IsOpen && g.Kind==RelationshipFactKind.Grievance);
        Assert.Equal(before,w.Organizations[Host].Cash);
        Assert.Empty(w.CommunityEvents);
    }
}
