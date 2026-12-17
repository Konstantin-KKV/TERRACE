using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState TwoLanguageTable(int slot)
    {
        var g=EditorialRegister.Group(slot);
        var key=slot switch{105=>CircuitStarts.Serbia,801=>CircuitStarts.Kosovo,901=>CircuitStarts.Albania,
            1001 or 1002 or 1015=>CircuitStarts.Cyprus,
            _=>throw new ArgumentOutOfRangeException(nameof(slot))};
        var world=CircuitStarts.CreateCountry(key,99,g);
        var sim=CampaignSimulator.ForLivePilot(world);
        var editor=world.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        Assert.NotEmpty(sim.IntroductionOf(editor).Cultures);
        sim.BeginPersonalCareer(editor);
        Assert.Null(NeighbourhoodVoices.Public(world,editor));
        Assert.Empty(sim.IntroductionOf(editor).Cultures);
        sim.AttendCitySession(sim.PreviewCitySession(g,CityActivity.PrintTable,world.CurrentDate));
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(1001,"Ελληνικά","Türkçe",true)]
    [InlineData(1001,"Ελληνικά","Türkçe",false)]
    [InlineData(1002,"Türkçe","Ελληνικά",true)]
    [InlineData(1002,"Türkçe","Ελληνικά",false)]
    [InlineData(1015,"Türkçe","Ελληνικά",true)]
    [InlineData(1015,"Türkçe","Ελληνικά",false)]
    [InlineData(105,"Srpski","Magyar",true)]
    [InlineData(105,"Srpski","Magyar",false)]
    [InlineData(801,"Shqip","Srpski",true)]
    [InlineData(801,"Shqip","Srpski",false)]
    [InlineData(901,"Shqip","Italiano",true)]
    [InlineData(901,"Shqip","Italiano",false)]
    public void Two_language_editor_pays_for_press_proofs_or_supplies_time_without_a_citizenship_gate(
        int slot,string first,string second,bool together)
    {
        var w=TwoLanguageTable(slot);
        var c=w.Career!;
        var g=EditorialRegister.Group(slot);
        var day=w.CurrentDate;
        var sim=CampaignSimulator.ForLivePilot(w);
        var original=sim.InterviewOffer(OralEdition.Shared)!;
        Assert.NotNull(original);
        var a=original.Work.Visit.Host;
        var b=original.Partner!.Value;
        var texts=NeighbourhoodVoices.Pair(w,a,b)!;
        Assert.Equal(first,texts.EditorText);
        Assert.Equal(second,texts.ReaderText);
        Assert.Equal(b,texts.Reader);
        Assert.Equal(texts,NeighbourhoodVoices.Pair(w,b,a));
        Assert.Null(NeighbourhoodVoices.Pair(w,b,b));
        Assert.Null(NeighbourhoodVoices.Pair(w,c.CharacterId,b));
        Assert.Null(sim.InterviewOffer(OralEdition.CoEdited));
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        sim.SetSupporterIdentity(new(["Serbia","Albania"],[first],[second],""));
        Assert.Null(sim.InterviewOffer(OralEdition.CoEdited));
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        Assert.Equal(original,sim.InterviewOffer(OralEdition.Shared));
        sim.SetSupporterIdentity(new([],[],[first],""));
        var paid=sim.InterviewOffer(OralEdition.CoEdited)!;
        Assert.NotNull(paid);
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        sim.SetSupporterIdentity(new([],[],[first,second],""));
        var self=sim.InterviewOffer(OralEdition.Parallel)!;
        Assert.NotNull(self);
        Assert.Equal(paid,sim.InterviewOffer(OralEdition.CoEdited));
        sim.SetSupporterIdentity(null);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(paid));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(self));
        Assert.Null(sim.CityReply(original.Work.Visit));
        sim.SetSupporterIdentity(new([],[],together?[first]:[first,second],""));
        var before=sim.PersonalFreeHours(day);
        var money=w.PersonalBalance(c.CharacterId);
        var treasury=w.Organizations[g].Cash;
        var leaf=sim.RecordInterview(together?paid:self);
        Assert.True(leaf.Bilingual(w));
        Assert.Equal(before-original.Work.Hours-(together?0:1),sim.PersonalFreeHours(day));
        Assert.Equal(money-original.Work.Cost-(together?5m:2m),w.PersonalBalance(c.CharacterId));
        Assert.Equal(treasury,w.Organizations[g].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(paid));
        Assert.Equal(0,leaf.Contribution(w,CommunityEventKind.Culture,day.AddDays(1),g,[a]));
        sim.SetSupporterIdentity(null);
        w=CoastsLoad(w);
        Assert.Equal(leaf,Assert.Single(w.Career!.OralHistory!));
        sim=CampaignSimulator.ForLivePilot(w);
        sim.SetPersonalMode(false);
        var reading=day.AddDays(4);
        var forecast=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,reading);
        Assert.Equal(2,forecast.StoriesFromInterviews);
        var id=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,reading,null).Id;
        sim.AdvanceTo(reading);
        Assert.Equal(id,leaf.FirstReading(w)!.Id);
        Assert.Equal(0,leaf.Contribution(w,CommunityEventKind.Culture,reading.AddDays(5),g,[a,b]));
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(leaf,Assert.Single(w.Career!.OralHistory!));
        Assert.Equal(texts,NeighbourhoodVoices.Pair(w,a,b));
        Assert.Equal(id,leaf.FirstReading(w)!.Id);
        Assert.Single(w.Transactions,t=>t.Id==leaf.Payment);
        Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence);
        Assert.Empty(CampaignSimulator.ForLivePilot(w).IntroductionOf(c.CharacterId).Cultures);
    }

    [Fact]
    public void Nicosia_voters_speak_for_themselves_and_keep_the_same_derby_opponents()
    {
        var g=EditorialRegister.Group(1001);
        var h=EditorialRegister.Group(1002);
        var p=EditorialRegister.Group(1015);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Cyprus,99,g);
        CharacterId Speaker(OrganizationId group,int i)=>w.Organizations[group].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var sim=CampaignSimulator.ForLivePilot(w);
        foreach(var group in new[]{g,h})
        {
            var position=sim.StandOpinionOf(group);
            Assert.Equal((1,1,0,2),(position.OpposeCampaigning,position.FavourCampaigning,position.Undecided,position.Undisclosed));
        }
        var a=Speaker(g,0);
        var b=Speaker(h,1);
        foreach(var person in new[]{a,b}) Assert.Contains("Greek Cypriot",sim.IntroductionOf(person).Cultures);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(a).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(b).Views);
        Assert.Contains("Armenian Cypriot",sim.IntroductionOf(Speaker(g,3)).Cultures);
        Assert.Contains("Maronite Cypriot",sim.IntroductionOf(Speaker(p,3)).Cultures);
        Assert.True(NeighbourhoodVoices.VolunteeredAt(w,p,Speaker(p,0)));
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,Speaker(p,0)));
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,p,Speaker(p,3)));
        var village=sim.StandOpinionOf(p);
        Assert.Equal((0,0,1,3),(village.OpposeCampaigning,village.FavourCampaigning,village.Undecided,village.Undisclosed));
        var derby=w.Fixtures.Where(f=>f.HomeClubId==w.Organizations[g].ClubId && f.AwayClubId==w.Organizations[h].ClubId);
        Assert.Single(derby);
        sim.BeginPersonalCareer(a);
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,a));
        Assert.Empty(sim.IntroductionOf(a).Cultures);
        Assert.Empty(sim.IntroductionOf(a).Views);
        Assert.Equal(0,sim.StandOpinionOf(g).FavourCampaigning);
        sim.SetSupporterIdentity(new([],["Greek Cypriot"],["Türkçe"],""));
        var opinion=new Conviction(CivicTopic.PoliticalActivism,-2,Importance.High,Importance.High,Disclosure.Private);
        sim.ReflectOn(opinion);
        Assert.Equal(3,sim.StandOpinionOf(g).Undisclosed);
        Assert.Empty(sim.IntroductionOf(a).Views);
        sim.ReflectOn(opinion with { Audience=Disclosure.Open });
        var restored=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(2,sim.StandOpinionOf(g).OpposeCampaigning);
        Assert.Equal(1,sim.StandOpinionOf(h).FavourCampaigning);
        Assert.Empty(sim.IntroductionOf(a).Cultures);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(a).Views);
    }

    [Fact]
    public void Two_language_last_three_hours_only_allow_delegated_proofs()
    {
        var w=TwoLanguageTable(801);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["Shqip","Srpski"],""));
        var previous=sim.InterviewOffer(OralEdition.Parallel)!;
        sim.DoPersonalActivity(PersonalActionKind.Rest);
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(previous));
        var page=sim.RecordInterview(sim.InterviewOffer(OralEdition.CoEdited)!);
        Assert.Equal(0,sim.PersonalFreeHours(w.CurrentDate));
        Assert.Equal(page,Assert.Single(CoastsLoad(w).Career!.OralHistory!));
    }

    [Theory]
    [InlineData(OralEdition.CoEdited)]
    [InlineData(OralEdition.Parallel)]
    public void Two_language_save_rejects_an_earlier_format_wrong_category_and_uncredited_text(OralEdition kind)
    {
        var w=TwoLanguageTable(901);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["Shqip","Italiano"],""));
        var p=sim.RecordInterview(sim.InterviewOffer(kind)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(134,j["FormatVersion"]!.GetValue<int>());
                change(j,j["PersonalCareer"]!["OralHistory"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=132);
            Reject((j,_)=>j["FormatVersion"]=133);
            Reject((_,note)=>note["Edition"]=1);
            Reject((_,note)=>note["Partner"]=null);
            Reject((j,_)=>j["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==p.Payment)!["Category"]="Personal: City session");
        });
    }
}
