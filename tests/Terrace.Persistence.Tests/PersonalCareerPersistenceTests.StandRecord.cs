using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("opposed",0,-2)]
    [InlineData("trusted",20,1)]
    [InlineData("low",0,1)]
    [InlineData("compromise",0,2)]
    [InlineData("neutral",0,0)]
    public void Stand_record_requires_delivery_and_reconciles_real_carriers_without_revealing_hidden_votes(
        string outcome,int trust,int change)
    {
        var (world,game,design,home)=Hearing();
        var neutral=outcome=="neutral";
        var compromise=outcome=="compromise";
        var first=MandateSigner(world,false);
        var second=MandateSigner(world,true);
        Assert.Equal(StandPractice.Unsettled,game.StandRecordOf(PrintGroup).Practice);
        ResolveMandate(world,game,neutral);
        var rule=neutral ? StandPractice.Neutral : StandPractice.IndividualHearing;
        if(!neutral)
        {
            game.SetPersonalMode(true);
            game.ReflectOn(new(CivicTopic.PoliticalActivism,-1,outcome=="low" ? Importance.Low : Importance.High,
                Importance.High,Disclosure.Open));
            game.ReflectOn(new(CivicTopic.Equality,1,Importance.Low,Importance.Low,Disclosure.Open));
            game.ReflectOn(new(CivicTopic.Boycotts,-2,Importance.High,Importance.High,Disclosure.Private));
            game.SetPersonalMode(false);
            Assert.Equal(new CampaignSimulator.PublicBalance(0,1,0,3),game.MemberViews(PrintGroup,CivicTopic.Equality));
            Assert.Equal(new CampaignSimulator.PublicBalance(0,0,0,4),game.MemberViews(PrintGroup,CivicTopic.Boycotts));
        }
        if(compromise)
        {
            var index=world.CharacterBeliefs.FindIndex(b=>b.CharacterId==HesitantCarrier(world) &&
                b.Dimension==BeliefDimension.PoliticalActivism);
            world.CharacterBeliefs[index]=world.CharacterBeliefs[index] with {Value=-65};
        }
        world.Relationships.RemoveAll(r=>r.From==first && r.To==second);
        world.Relationships.Add(new(first,second,trust,0,true));
        var before=game.StandRecordOf(PrintGroup);
        Assert.Equal(new StandRecord(rule,true,0,0,null),before);
        int Trust(WorldState w)=>w.Relationships.Single(r=>r.From==first && r.To==second).Trust;
        void Vote(MotifMotion motion)=>game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,motion)!);
        Vote(MotifMotion.Submit);
        if(!neutral)
        {
            Vote(MotifMotion.Civic);
            Assert.Equal(compromise ? MotifVerdict.Rejected : MotifVerdict.Accepted,world.MotifReviews.Last().Verdict);
        }
        if(neutral || compromise) Vote(MotifMotion.Programme);
        game.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        Assert.Equal(before,game.StandRecordOf(PrintGroup));
        Assert.Equal(trust,Trust(world));
        var paid=CivicSave(world);
        var live=CampaignSimulator.ForLivePilot(paid);
        live.AdvanceTo(home.Date);
        var carried=Assert.Single(paid.Choreographies).Outcome!;
        Assert.Contains(first,carried.OrganizerParticipants);
        Assert.Contains(second,carried.OrganizerParticipants);
        var report=live.StandRecordOf(PrintGroup);
        Assert.Equal(neutral || compromise ? rule : StandPractice.Campaigning,report.Practice);
        Assert.True(report.Divided);
        Assert.Equal(neutral || compromise ? 0 : 1,report.Appeals);
        Assert.Equal(compromise ? 1 : 0,report.Compromises);
        if(neutral) Assert.Null(report.Latest);
        else Assert.Equal(carried.HistoryId,report.Latest!.Record);
        Assert.Equal(trust+change,Trust(paid));
        Assert.Equal(4,paid.Organizations[PrintGroup].Members.Count);
        Assert.Equal(2,live.StandOpinionOf(PrintGroup).Undisclosed);
        var restored=CivicSave(paid);
        var loaded=CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(report,loaded.StandRecordOf(PrintGroup));
        Assert.Equal(trust+change,Trust(restored));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_PRACTICE_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,outcome+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(restored,path,compress:false);
        }
        if(outcome!="opposed") return;
        loaded.AdvanceTo(home.Date.AddDays(365));
        var lapsed=loaded.StandRecordOf(PrintGroup);
        Assert.Null(lapsed.Latest);
        Assert.Equal(StandPractice.IndividualHearing,lapsed.Practice);
        Assert.Contains(restored.History,h=>h.Id==carried.HistoryId);
    }
}
