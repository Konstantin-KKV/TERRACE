using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Member_statements_keep_council_history_separate_from_private_current_positions(bool neutral)
    {
        var (world,game,_,_)=Hearing();
        ResolveMandate(world,game,neutral);
        var decision=world.Decision(PrintGroup)!;
        var actor=world.Career!.CharacterId;
        var publicPeer=MandateSigner(world,!neutral);
        var others=world.Organizations[PrintGroup].Members.Keys.Where(id=>id!=actor && id!=publicPeer).ToArray();
        Assert.Equal(2,others.Length);
        Assert.Equal(world.Characters[actor].ClubAffinity,world.Characters[publicPeer].ClubAffinity);
        var original=Assert.Single(game.DeclarationsOf(PrintGroup,actor));
        Assert.NotEqual(original.Said,original.Decision);
        Assert.Equal(decision.SettledHistoryId,original.Minutes);
        var witness=Assert.Single(game.DeclarationsOf(PrintGroup,publicPeer));
        Assert.Equal(witness.Said,witness.Decision);
        Assert.Equal(-Math.Sign(world.CharacterBeliefs.Single(b=>b.CharacterId==actor).Value),
            Assert.Single(game.IntroductionOf(publicPeer).Statements).Direction);
        Assert.Empty(game.IntroductionOf(actor).Statements);
        foreach (var other in others)
        {
            Assert.Empty(game.DeclarationsOf(PrintGroup,other));
            Assert.Empty(game.IntroductionOf(other).Statements);
        }
        game.SetPersonalMode(true);
        Assert.Empty(game.DeclarationsOf(PrintGroup,actor));
        game.ReflectOn(new(CivicTopic.PoliticalActivism,neutral?-2:2,Importance.High,Importance.High,Disclosure.Private));
        game.SetPersonalMode(false);
        var saved=CoastsLoad(world);
        var next=CampaignSimulator.ForLivePilot(saved);
        Assert.Empty(next.IntroductionOf(actor).Views);
        Assert.Equal(original,Assert.Single(next.DeclarationsOf(PrintGroup,actor)));
        Assert.Equal(witness,Assert.Single(next.DeclarationsOf(PrintGroup,publicPeer)));
        var foreign=world.Organizations.Keys.First(id=>id!=PrintGroup);
        Assert.Empty(next.DeclarationsOf(foreign,actor));
        Assert.Empty(next.DeclarationsOf(PrintGroup,world.Organizations[foreign].Members.Keys.First()));
        if (Environment.GetEnvironmentVariable("TERRACE_QA_DECLARATIONS_OUT") is {Length:>0} folder)
        {
            string path=Path.Combine(folder,neutral ? "neutral.json":"hear.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(saved,path,compress:false);
        }
    }

    [Fact]
    public void Member_statements_only_project_public_words_across_all_persistent_people()
    {
        var world=RegionalCircuitCampaign.Create(99,true);
        var sim=CampaignSimulator.ForLivePilot(world);
        int known=0,unknown=0;
        foreach(var id in world.Characters.Keys)
        {
            var profile=sim.IntroductionOf(id);
            if(profile.Statements.Count==0) unknown++;
            else known++;
            Assert.Equal(profile.Statements.Count,profile.Statements.DistinctBy(x=>x.Topic).Count());
            Assert.All(profile.Statements,spoken=>Assert.Contains(world.CharacterBeliefs,
                b=>b.IsDeclared && b.CharacterId==id && b.Dimension.ToString()==spoken.Topic.ToString()));
        }
        Assert.Equal(world.CharacterBeliefs.Where(b=>b.IsDeclared).Select(b=>b.CharacterId).Distinct().Count(),known);
        Assert.Equal(2,world.CharacterBeliefs.Count(b=>b.Dimension==BeliefDimension.PoliticalActivism && b.IsDeclared));
        Assert.True(unknown>20);
        var group=world.Organizations[PrintGroup];
        var opponents=group.Members.Keys.SelectMany(id=>sim.IntroductionOf(id).Statements).ToArray();
        Assert.Equal([-1,1],opponents.Select(v=>v.Direction).Order());
        Console.WriteLine($"DECLARATIONS total={known+unknown} known={known} unspecified={unknown}");
    }
}
