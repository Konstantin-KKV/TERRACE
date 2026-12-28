using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("press")]
    [InlineData("worked")]
    [InlineData("short")]
    [InlineData("one")]
    [InlineData("other")]
    [InlineData("exact")]
    [InlineData("penny")]
    [InlineData("two")]
    [InlineData("late")]
    public void Reconsider_charter_only_the_same_unanswered_concerns_cost_confidence(string route)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        var aida=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var sofia=world.Characters.Values.Single(c=>c.Name=="Sofia Volkov").Id;
        foreach (var (member,sponsor) in new[]{ (Nikita,aida),(sofia,Mikhail) })
        {
            sim.Execute(new NominateCandidateCommand(group,member));
            Assert.True(sim.SeekRecommendation(group,member,sponsor));
            sim.Execute(new AdmitCandidateCommand(group,member));
        }
        CampaignPosition(world,Mikhail,-65);
        CampaignPosition(world,aida,65);
        sim.AdvanceTo(new DateOnly(2026,7,2));
        var match=sim.UpcomingMatchdays(group).First();
        sim.ConfirmMatchdayPlan(group,match.Id,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(group,match.Id,ChoreographyCatalog.CoordinatedFlags);
        sim.SetLeadershipConfidence(group,72);
        foreach (var person in new[]{aida,Nikita,sofia}) sim.Execute(new SetRelationshipCommand(person,Mikhail,5,0,true));
        var first=sim.SubmitCharter(sim.CharterProposal(group,GovernanceKind.SingleLeader)!);
        Assert.Equal(1,first.Support());
        Assert.Null(first.Reply);
        Assert.Equal(72,world.Organizations[group].LeadershipConfidence);
        Assert.All(world.Relationships.Where(e=>e.To==Mikhail && first.Seats.Any(s=>s.Member==e.From.Value)),
            e=>Assert.Equal(5,e.Trust));
        var fresh=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(fresh);
        var day=route switch
        {
            "late"=>first.Submitted.AddDays(91),
            "worked" or "short" or "exact" or "penny"=>match.Date.AddDays(1),
            _=>first.Due()
        };
        play.AdvanceTo(day);
        if (route is "one" or "two")
        {
            play.Execute(new SetRelationshipCommand(aida,Mikhail,-12,0,true));
            if (route=="one") play.Execute(new SetRelationshipCommand(sofia,Mikhail,-12,0,true));
        }
        if (route=="short") play.Spend(group,fresh.Organizations[group].Cash,"Other approved expenditure");
        if (route is "exact" or "penny")
        {
            var keep=route=="exact"?280m:279.99m;
            play.Spend(group,fresh.Organizations[group].Cash-keep,"Other approved expenditure");
        }
        Assert.True(CharterReply.Returns(first,group,Mikhail,GovernanceKind.SingleLeader,first.Submitted.AddDays(90)));
        Assert.False(CharterReply.Returns(first,group,Mikhail,GovernanceKind.SingleLeader,first.Submitted.AddDays(91)));
        var target=route=="other"?GovernanceKind.CollectiveCouncil:GovernanceKind.SingleLeader;
        var expected=play.CharterProposal(group,target)!;
        Assert.NotNull(expected);
        if (route!="late") MotionSlot(fresh,"repeat-"+route);
        var prior=fresh.Organizations[group].LeadershipConfidence;
        var before=fresh.Relationships.Where(e=>e.To==Mikhail).ToDictionary(e=>e.From,e=>e.Trust);
        var tally=play.SubmitCharter(expected);
        var repeat=tally.Reply;
        var affected=route is "press" or "short" or "penny" or "two";
        Assert.Equal(route is "late" or "other",repeat==null);
        Console.WriteLine($"HEARING {route} yes={tally.Support()} repeated={repeat?.Unanswered} display={repeat?.Display!=null} ordinary={repeat?.Balance} reserve={repeat?.Reserve} confidence={prior}/{fresh.Organizations[group].LeadershipConfidence}");
        if (repeat!=null)
        {
            Assert.Equal(first.Paper().Id,repeat.Previous);
            Assert.Equal(route is "worked" or "exact",repeat.Covered());
            if (route is "exact" or "penny")
            {
                Assert.Equal(280m,repeat.Reserve);
                Assert.Equal(route=="exact",tally.Approved());
            }
            Assert.Equal(route=="two"?2:affected?3:route=="one"?1:0,repeat.Unanswered);
        }
        Assert.Equal(prior-(affected?5:0),fresh.Organizations[group].LeadershipConfidence);
        foreach (var member in new[]{aida,Nikita,sofia})
            Assert.Equal(before[member]+(affected && (route!="two" || member!=aida)?GovernancePolicy.DissentTrustShift:0),fresh.Relationships.Single(e=>e.From==member && e.To==Mikhail).Trust);
        var copy=CoastsLoad(fresh);
        var actual=copy.CharterMotions[1];
        Assert.Equal(tally.Paper().Id,actual.Paper().Id);
        Assert.Equal(repeat,actual.Reply);
        if (route!="worked") return;
        Assert.True(actual.Approved());
        Assert.Contains(actual.Seats,s=>s.Member==aida.Value && s.Ground==CharterVoice.Stand);
        foreach (var voter in new[]{Mikhail,aida})
        {
            var belief=copy.CharacterBeliefs.Single(b=>b.Dimension==BeliefDimension.PoliticalActivism && b.CharacterId==voter);
            Assert.True(belief.IsDeclared);
            Assert.Equal(voter==Mikhail?-65:65,belief.Value);
        }
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(tally.Due());
        Assert.Equal(GovernanceKind.SingleLeader,copy.Organizations[group].Governance);
        Assert.Equal(4,copy.Organizations[group].Members.Count(m=>WorldState.IsCurrentMember(m.Value)));
        var end=CampaignSimulator.ForLivePilot(copy);
        end.AdvanceTo(new DateOnly(2031,12,30));
        var old=CoastsLoad(copy);
        Assert.Equal(repeat,old.CharterMotions[1].Reply);
        MotionSlot(old,"record");
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["CharterMotions"]![1]!["Reply"]!["Display"]=null,294));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["CharterMotions"]![1]!["Reply"]!["Unanswered"]=3,294));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["FormatVersion"]=293,294));
    }
}
