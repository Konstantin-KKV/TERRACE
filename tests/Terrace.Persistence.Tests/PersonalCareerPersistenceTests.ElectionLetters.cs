using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("trusted",2,true)]
    [InlineData("no-trust",2,false)]
    [InlineData("short",1,false)]
    [InlineData("private",1,false)]
    [InlineData("margin",2,false)]
    [InlineData("both",2,false)]
    [InlineData("other",2,false)]
    public void Election_letters_persuade_a_close_undecided_voter_only_after_two_shared_shifts(string route,int count,bool changes)
    {
        var (world,group,sofia)=TwoCrews(99,route!="short");
        var sim=CampaignSimulator.ForLivePilot(world);
        var aida=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var vera=CampaignFactory.PilotVeraId;
        sim.RecruitMember(group,vera);
        foreach (var member in new[]{Mikhail,aida}) CampaignPosition(world,member,-70);
        CampaignPosition(world,Nikita,70);
        CampaignPosition(world,sofia,70,route!="private");
        CampaignPosition(world,vera,route=="other"?-70:0,false);
        sim.SetRelationship(new(aida,Mikhail,30,0,true));
        sim.SetRelationship(new(sofia,Nikita,35,0,true));
        sim.SetRelationship(new(vera,sofia,route=="no-trust"?19:20,0,true));
        sim.SetRelationship(new(vera,aida,route=="both"?20:0,0,true));
        sim.SetRelationship(new(vera,Mikhail,0,0,true));
        sim.SetRelationship(new(vera,Nikita,0,0,true));
        var authority=sim.AuthorityOf(group).ToDictionary(a=>a.CharacterId,a=>a.Total);
        int lead=authority[Mikhail]-authority[Nikita]+(world.Organizations[group].LeadershipConfidence-50)/5;
        int margin=route=="margin"?9:3;
        sim.SetRelationship(new(vera,Nikita,0,4*(lead-margin),true));
        var question=sim.RaisePolicyQuestion(group,TerraceMandate.Id);
        var review=sim.CallLeadershipReview(group);
        var before=CoastsLoad(world);
        var run=CampaignSimulator.ForLivePilot(before);
        CharacterId[] names=[Mikhail,Nikita];
        var preview=run.PreviewLeadershipVote(group,names);
        Assert.Null(preview.UnavailableReason);
        Assert.Equal(count,preview.Letters.Count);
        Assert.Contains(preview.Letters,l=>l.Speaker==aida && l.Nominee==Mikhail && l.Question==question.Id);
        Assert.Equal(count==2,preview.Letters.Any(l=>l.Speaker==sofia && l.Nominee==Nikita && l.Question==question.Id));
        Assert.DoesNotContain(preview.Letters,l=>l.Speaker==vera);
        Assert.Equal(1,run.PreviewLeadershipVote(group,[Mikhail,Nikita,sofia]).Letters.Count);
        MotionSlot(before,"letter-"+route);
        var result=run.HoldLeadershipVote(group,names).Outcome!;
        Assert.Equal(preview.Letters.ToArray(),result.Election!.Letters);
        Assert.Equal(changes?Nikita:Mikhail,result.Ballots.Single(b=>b.VoterId==vera).ChoiceId);
        Assert.Equal(changes?Nikita:Mikhail,result.LeaderId);
        Assert.Equal(3,result.Election.Rank(result.Ballots)[0].Votes);
        Assert.Null(run.PublishedNewsItem(group,result.HistoryId));
        Assert.Null(run.HistoryTextFor(result.HistoryId,world.Organizations.Keys.First(id=>id!=group)));
        var copy=CoastsLoad(before);
        var old=copy.LeadershipDecisions.Single(d=>d.Id==review.Id).Outcome!.Election!;
        Assert.Equal(result.Election.Letters,old.Letters);
        if (!changes) return;
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["FormatVersion"]=295,296));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["LeadershipDecisions"]![0]!["Outcome"]!["Election"]!["Letters"]![0]!["Standing"]=111,296));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["LeadershipDecisions"]![0]!["Outcome"]!["Election"]!["Letters"]![0]!["First"]!["Value"]=result.HistoryId.Value,296));
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(new DateOnly(2031,12,30));
        var again=CoastsLoad(copy);
        var final=again.LeadershipDecisions.Single(d=>d.Id==review.Id).Outcome!;
        Assert.Equal(old.Letters,final.Election!.Letters);
        Assert.Equal(Nikita,final.LeaderId);
        MotionSlot(again,"letter-past");
    }
}
