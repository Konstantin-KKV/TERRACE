using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,CityVisit Visit) SharedDay(Importance confidence=Importance.Medium,
        Importance importance=Importance.Medium,bool stay=true,SupporterIdentity? profile=null)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(world);
        play.BeginPersonalCareer(Nikita);
        if (profile!=null) play.SetSupporterIdentity(profile);
        play.ReflectOn(new(CivicTopic.SupporterIndependence,-2,importance,confidence,Disclosure.Open));
        play.ReflectOn(new(CivicTopic.Nationalism,2,Importance.High,Importance.High,Disclosure.Private));
        var visit=play.AttendCitySession(play.CityCalendar(world.SelectedOrganizationId!.Value).First());
        Assert.Equal(Mikhail,visit.Host);
        Assert.Empty(play.AfterWorkingTogether());
        play.AnswerCityInvitation(play.CurrentCityInvitation()!,stay);
        return (world,play,visit);
    }

    [Theory]
    [InlineData(ReflectionChoice.Reconsider,-1,Importance.Medium)]
    [InlineData(ReflectionChoice.SetAside,-2,Importance.Low)]
    public void Shared_shift_allows_one_private_revision_and_keeps_different_views_and_work(ReflectionChoice choice,int next,Importance importance)
    {
        var (world,play,visit)=SharedDay();
        var offers=play.AfterWorkingTogether();
        Assert.Equal(2,offers.Count);
        var picked=offers.Single(o=>o.Evidence.Choice==choice);
        Assert.Equal(StatementSource.Stand,picked.Evidence.Statement.Source);
        Assert.Equal(1,picked.Evidence.Statement.Direction);
        Assert.Equal(CivicTopic.SupporterIndependence,picked.Previous.Topic);
        var original=world.Career!.Descriptions![0];
        var ties=world.Relationships.ToArray();
        var cost=world.Transactions.Count;
        var hours=play.PersonalFreeHours(world.CurrentDate);
        var copy=CivicSave(world);
        var later=CampaignSimulator.ForLivePilot(copy);
        Assert.Equal(offers,later.AfterWorkingTogether());
        Assert.Throws<InvalidOperationException>(()=>later.NoteDifference(picked with {Next=picked.Next with {Value=1}}));
        later.NoteDifference(picked);
        Assert.Throws<InvalidOperationException>(()=>later.NoteDifference(offers.Last()));
        Assert.Empty(later.AfterWorkingTogether());
        var saved=CivicSave(copy);
        var loaded=CampaignSimulator.ForLivePilot(saved);
        var diary=saved.Career!.Descriptions!;
        Assert.Equal(3,diary.Count);
        Assert.Equal(original,diary.First());
        var leaf=diary.Last();
        Assert.Equal(visit.Receipt,leaf.Reflection!.Visit);
        Assert.Equal(loaded.CityReply(visit)!.Id,leaf.Reflection.Shift);
        Assert.Equal(next,leaf.View!.Value);
        Assert.Equal(importance,leaf.View.Salience);
        Assert.Equal(Disclosure.Private,leaf.View.Audience);
        Assert.Empty(loaded.IntroductionOf(Nikita).Views);
        Assert.Equal(2,saved.Career.PersonalView(CivicTopic.Nationalism)!.Value);
        Assert.Single(saved.Career.Activities);
        Assert.Equal(ties,saved.Relationships);
        Assert.Equal(hours,loaded.PersonalFreeHours(saved.CurrentDate));
        Assert.Equal(cost,saved.Transactions.Count);
        Assert.Empty(loaded.AfterWorkingTogether());
        var old=loaded.BiographyOf(Nikita)[visit.Meeting];
        Assert.Equal(-2,Assert.Single(loaded.PrivateProfileAt(Nikita,old)!.PublicStatements).View!.Value);
        Assert.Null(loaded.PublishedNewsItem(world.SelectedOrganizationId!.Value,leaf.Entry(saved.Career).Id));
    }

    [Fact]
    public void Shared_shift_respects_confidence_privacy_and_low_interest()
    {
        var (_,firm,_)=SharedDay(Importance.High);
        Assert.Equal(ReflectionChoice.SetAside,Assert.Single(firm.AfterWorkingTogether()).Evidence.Choice);
        Assert.Empty(SharedDay(importance:Importance.Low).Play.AfterWorkingTogether());
        Assert.Empty(SharedDay(stay:false).Play.AfterWorkingTogether());
        var (world,play,_)=SharedDay();
        var before=play.AfterWorkingTogether()[0];
        play.ReflectOn(before.Previous with {Value=-1});
        Assert.Empty(play.AfterWorkingTogether());
        Assert.Throws<InvalidOperationException>(()=>play.NoteDifference(before));
        var (w,after,_)=SharedDay();
        after.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Empty(after.AfterWorkingTogether());
        var (privateHost,other,_)=SharedDay();
        var n=privateHost.CharacterBeliefs.FindIndex(b=>b.CharacterId==Mikhail && b.Dimension==BeliefDimension.SupporterIndependence);
        privateHost.CharacterBeliefs[n]=privateHost.CharacterBeliefs[n] with {IsDeclared=false};
        Assert.Empty(other.AfterWorkingTogether());
        Assert.DoesNotContain(other.IntroductionOf(Mikhail).Statements,b=>b.Topic==CivicTopic.SupporterIndependence);
        Assert.Equal(world.Characters[Nikita].ClubAffinity,world.Characters[Mikhail].ClubAffinity);
    }

    [Fact]
    public void Shared_shift_depends_on_actual_commitment_and_prior_contact_never_origin()
    {
        var same=new SupporterIdentity(["North","Юг"],["Hills"],["English"],"Scarf");
        var (w,first,visit)=SharedDay(profile:same);
        var (other,second,met)=SharedDay(profile:new(["Islands"],["Town","Coast"],["Polski"],"Jacket"));
        Assert.Equal(visit.Host,met.Host);
        Assert.Equal(first.AfterWorkingTogether(),second.AfterWorkingTogether());
        Assert.Equal(w.Relationships,other.Relationships);
        Assert.Equal(w.Transactions,other.Transactions);
        var (world,careful,earlier)=SharedDay(Importance.High,profile:same);
        Assert.Single(careful.AfterWorkingTogether());
        var copy=CivicSave(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        var next=earlier.On.AddDays(7);
        play.AdvanceTo(next);
        // The host picker only opens after two actual visits. The table
        // normally rotates away from the first host in the second week.
        var secondVisit=play.PreviewCitySession(earlier.Group,CityActivity.PrintTable,next);
        Assert.Null(secondVisit.Block);
        play.AttendCitySession(secondVisit);
        play.AnswerCityInvitation(play.CurrentCityInvitation()!,false);
        next=next.AddDays(7);
        play.AdvanceTo(next);
        var reunion=play.PreviewCitySession(earlier.Group,CityActivity.PrintTable,next,Mikhail);
        Assert.Null(reunion.Block);
        play.AttendCitySession(reunion);
        play.AnswerCityInvitation(play.CurrentCityInvitation()!,true);
        var revision=play.AfterWorkingTogether().Single(o=>o.Evidence.Choice==ReflectionChoice.Reconsider);
        play.NoteDifference(revision);
        var again=CivicSave(copy);
        Assert.Equal(-1,again.Career!.PersonalView(CivicTopic.SupporterIndependence)!.Value);
        Assert.Equal(3,again.Career.CityVisits!.Count);
        Assert.Equal(same.Citizenships,again.Career.Identity!.Citizenships);
    }

    [Fact]
    public void Shared_shift_rejects_receipt_swaps_and_an_edited_conclusion()
    {
        var (world,sim,_)=SharedDay();
        sim.NoteDifference(sim.AfterWorkingTogether()[0]);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var j=JsonNode.Parse(text)!;
                Assert.Equal(216,j["FormatVersion"]!.GetValue<int>());
                edit(j,j["PersonalCareer"]!["Descriptions"]![2]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=57);
            Reject((_,r)=>r["Reflection"]!["Visit"]=r["Reflection"]!["Shift"]!.DeepClone());
            Reject((_,r)=>r["Reflection"]!["Choice"]=5);
            Reject((_,r)=>r["Reflection"]!["Statement"]!["Direction"]=-1);
            Reject((_,r)=>r["View"]!["Audience"]=2);
            Reject((_,r)=>r["View"]!["Value"]=2);
        });
    }

    [Fact]
    public void Public_statements_cover_each_person_and_all_axes_without_treating_unknown_as_neutral()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(w);
        foreach (var actor in w.Characters.Keys)
        {
            var card=play.IntroductionOf(actor);
            var facts=w.CharacterBeliefs.Where(b=>b.CharacterId==actor && b.IsDeclared).ToArray();
            Assert.Equal(facts.Length,card.Statements.Count);
            foreach(var fact in facts)
            {
                var spoken=Assert.Single(card.Statements,p=>p.Topic.ToString()==fact.Dimension.ToString());
                Assert.Equal(StatementSource.Stand,spoken.Source);
                Assert.Equal(Math.Abs(fact.Value)>=25?Math.Sign(fact.Value):0,spoken.Direction);
            }
        }
        Assert.Contains((CivicTopic.SupporterIndependence,1),play.IntroductionOf(Mikhail).Views);
        Assert.Contains((CivicTopic.SupporterIndependence,-1),play.IntroductionOf(Nikita).Views);
        play.BeginPersonalCareer(Nikita);
        Assert.Empty(play.IntroductionOf(Nikita).Statements);
        foreach (var topic in Enum.GetValues<CivicTopic>())
            play.ReflectOn(new(topic,(int)topic%5-2,Importance.High,Importance.Medium,Disclosure.Open));
        var before=play.IntroductionOf(Nikita);
        Assert.Equal(13,before.Statements.Count);
        play.ReflectOn(new(CivicTopic.RegionalAutonomy,2,Importance.High,Importance.Medium,Disclosure.OnRequest));
        var restored=CampaignSimulator.ForLivePilot(CivicSave(w)).IntroductionOf(Nikita);
        Assert.Equal(before.Statements.Where(v=>v.Topic!=CivicTopic.RegionalAutonomy),restored.Statements);
        Assert.All(restored.Statements,t=>Assert.True(t.On==w.CurrentDate && t.Source==StatementSource.Personal));
    }
}
