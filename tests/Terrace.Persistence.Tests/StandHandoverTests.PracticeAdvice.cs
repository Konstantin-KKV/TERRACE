using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class StandHandoverTests
{
    [Theory]
    [InlineData(true,false,false)]
    [InlineData(true,true,false)]
    [InlineData(false,false,false)]
    [InlineData(false,true,false)]
    [InlineData(true,false,true)]
    [InlineData(false,true,true)]
    public void IndependentRole_advice_changes_trust_but_cannot_replace_the_second_real_match(bool gathering,bool floor,bool absent=false)
    {
        var (world,role)=NewMember(gathering);
        var games=BookPractice(world,role);
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.PracticeAdvice(role.Group,role.Learner));
        if (absent) sim.ChangeMembershipStatus(role.Group,role.Mentor,MembershipStatus.InactiveMember);
        sim.AdvanceTo(games[0].Date);
        Assert.Null(sim.PracticeAdvice(role.Group,role.Learner));
        sim.AdvanceTo(games[1].Date.AddDays(-7));
        if (absent)
        {
            Assert.Null(sim.PracticeAdvice(role.Group,role.Learner));
            sim.ChangeMembershipStatus(role.Group,role.Mentor,MembershipStatus.RegularMember);
        }
        var advice=sim.PracticeAdvice(role.Group,role.Learner);
        var group=world.Organizations[role.Group];
        var ties=world.Relationships.Where(r=>r.From==role.Learner && r.To==role.Mentor ||
            r.From==role.Mentor && r.To==role.Learner).ToArray();
        Console.WriteLine($"ADVICE cultural={gathering} parties={group.Members[role.Mentor]}/{group.Members[role.Learner]} days={role.Practice(world).Length} ties={string.Join(",",ties.Select(r=>r.Trust))} both={advice?.Both} on={world.CurrentDate}");
        Assert.NotNull(advice);
        Assert.Equal(!absent,advice.Both);
        Assert.Equal(2,ties.Length);
        if (!floor) Replay(world,export:absent?"absent":gathering?"home":"away");
        var cash=group.Cash;
        var transactions=world.Transactions.Count;
        var history=world.History.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.DiscussPractice(advice with {Both=!advice.Both},floor));
        Assert.Equal(history,world.History.Count);
        var reply=sim.DiscussPractice(advice,floor);
        Assert.Equal(floor?nameof(PracticeReply.LearnerLeads):advice.Both?nameof(PracticeReply.Compare):
            nameof(PracticeReply.Independent),reply.Description);
        Assert.Equal(role.Group,Assert.Single(reply.RestrictedTo!));
        Assert.Throws<InvalidOperationException>(()=>sim.DiscussPractice(advice,!floor));
        Assert.Equal(transactions,world.Transactions.Count);
        Assert.Equal(cash,group.Cash);
        Assert.DoesNotContain(role.Interest,world.Characters[role.Learner].Skills);
        foreach (var old in ties)
        {
            int change=!floor && !advice.Both ? 0 : (old.From==role.Mentor)==floor ? 3 : 1;
            var edge=world.Relationships.Single(e=>e.From==old.From && e.To==old.To);
            Assert.Equal(Math.Min(100,old.Trust+change),edge.Trust);
        }
        var copy=Replay(world);
        var resumed=CampaignSimulator.ForLivePilot(copy);
        Assert.Null(resumed.PracticeAdvice(role.Group,role.Learner));
        resumed.AdvanceTo(games[1].Date);
        var completed=Replay(copy);
        Assert.Equal(reply.Id,PracticeConversation.Filed(completed,role)!.Id);
        Assert.Contains(role.Interest,completed.Characters[role.Learner].Skills);
        Assert.Equal(2,role.Practice(completed).Length);
        var index=world.History.IndexOf(reply);
        foreach (var altered in new[]{reply with {RestrictedTo=null},reply with {Date=games[0].Date},
            reply with {Description="Fabricated"},reply with {RelatedEntityIds=reply.RelatedEntityIds.Reverse().ToArray()}})
        {
            world.History[index]=altered;
            Replay(world,broken:true);
        }
    }
}
