using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(Disclosure.Private)]
    [InlineData(Disclosure.OnRequest)]
    [InlineData(Disclosure.Open)]
    public void Civic_profile_supersedes_one_signatory_objection_without_rewriting_an_earlier_vote(Disclosure audience)
    {
        var (world,game,design,home)=Hearing();
        var voter=world.Organizations[PrintGroup].Members.Keys.Single(id=>
            world.Characters[id].Skills.Contains(CharacterSkill.Strategy));
        var legacy=new CharacterBelief(voter,BeliefDimension.SupporterIndependence,80,true);
        world.CharacterBeliefs.Add(legacy);
        var art=design.Latest.Layers[0];
        var mark=SymbolRegistry.Resolve("symbol/arches-01")!.Layer(Guid.NewGuid()) with {Column=6};
        game.SaveStandDesign(PrintGroup,design.Id,design.Name,StandSurface.LowerId,[art,mark]);
        game.HoldMotifVote(game.ProposeMotif(design.Id,2,home.Id,MotifMotion.Submit)!);
        MotifReview Offer()=>game.ProposeMotif(design.Id,2,home.Id,MotifMotion.Programme)!;
        MotifPosition Response(MotifReview review)=>review.Voices.Single(v=>v.Voter==voter).Position;
        var old=Offer();
        Assert.Equal(MotifPosition.Remove,Response(old));
        game.BeginPersonalCareer(voter);
        game.ReflectOn(new(CivicTopic.SupporterIndependence,2,Importance.High,Importance.High,audience));
        game.SetPersonalMode(false);
        var proposed=Offer();
        var declared=audience==Disclosure.Open;
        Assert.Equal(declared ? MotifPosition.Remove : MotifPosition.Back,Response(proposed));
        Assert.Equal(declared ? MotifVerdict.Rejected : MotifVerdict.Accepted,proposed.Verdict);
        Assert.Equal(declared,game.IntroductionOf(voter).Statements.Any(s=>s.Topic==CivicTopic.SupporterIndependence));
        if(!declared) Assert.Throws<InvalidOperationException>(()=>game.HoldMotifVote(old));
        Assert.Contains(legacy,world.CharacterBeliefs);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_CIVIC_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,audience+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:false);
        }
        game.HoldMotifVote(proposed);
        game.SetPersonalMode(true);
        game.ReflectOn(new(CivicTopic.SupporterIndependence,-2,Importance.High,Importance.High,Disclosure.Open));
        var saved=CivicSave(world);
        Assert.Equal(Response(proposed),Response(saved.MotifReviews.Last()));
        Assert.Equal(-1,OpenStatement.Read(saved,voter,CivicTopic.SupporterIndependence)!.Direction);
    }
    [Fact]
    public void Civic_profile_keeps_missing_unknown_withheld_uncommitted_and_explicitly_neutral_distinct()
    {
        var world=RegionalCircuitCampaign.Create(99,true);
        var game=CampaignSimulator.ForLivePilot(world);
        foreach(var id in world.Characters.Keys)
        {
            var profile=new CivicProfile(world,id);
            foreach(var topic in Enum.GetValues<CivicTopic>())
            {
                var opinion=profile.Opinion(topic);
                Assert.Equal(topic,opinion.Topic);
                Assert.Null(opinion.Salience);
                Assert.Null(opinion.Confidence);
                Assert.Equal(opinion.Weight.HasValue,opinion.Source.HasValue);
                Assert.Equal(opinion.Direction.HasValue,opinion.Weight.HasValue);
                if (opinion.Audience==null) Assert.Null(profile.Introduction(topic));
            }
        }
        var voter=MandateSigner(world,false);
        var live=new CivicProfile(world,voter);
        var legacy=live.Council(BeliefDimension.PoliticalActivism);
        Assert.Equal(StatementSource.Stand,legacy.Source);
        Assert.NotNull(live.Introduction(legacy.Topic));
        game.BeginPersonalCareer(voter);
        Assert.Null(live.Introduction(legacy.Topic));
        Assert.Equal(legacy,live.Council(BeliefDimension.PoliticalActivism));
        var absent=live.Opinion(CivicTopic.Equality);
        Assert.Null(absent.Audience);
        Assert.Null(absent.Weight);
        game.SetSupporterIdentity(new(["A","B"],["West"],["English"],""));
        game.DescribeSelf(SelfDescription.Blank with {Cultures=["Canal"],Region="Quays"});
        Assert.Equal(absent,live.Opinion(CivicTopic.Equality));
        Assert.Equal("Quays",live.Description!.Region);
        Assert.Equal(["A","B"],live.Particulars!.Citizenships);
        Assert.Empty(game.IntroductionOf(voter).Citizenships);
        foreach(var disclosure in new[]{Disclosure.Private,Disclosure.OnRequest,Disclosure.Open})
        {
            game.ReflectOn(new(legacy.Topic,0,Importance.High,Importance.Low,disclosure));
            var now=live.Council(BeliefDimension.PoliticalActivism);
            Assert.Equal(0,now.Direction);
            Assert.Equal(0,now.Weight);
            Assert.Equal(Importance.High,now.Salience);
            Assert.Equal(Importance.Low,now.Confidence);
            Assert.Equal(disclosure,now.Audience);
            Assert.Equal(world.CurrentDate,now.On);
            Assert.Equal(disclosure==Disclosure.Open,live.Introduction(legacy.Topic)!=null);
        }
        var read=CivicSave(world);
        Assert.Equal(live.Opinion(legacy.Topic),new CivicProfile(read,voter).Opinion(legacy.Topic));
        Assert.Null(OpenStatement.Read(read,default,CivicTopic.Equality));
        Assert.Throws<KeyNotFoundException>(()=>new CivicProfile(read,default));
    }
}
