using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState IbaiTable(int slot)
    {
        var g=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Spain,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var editor=w.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        Assert.NotEmpty(sim.IntroductionOf(editor).Cultures);
        sim.BeginPersonalCareer(editor);
        Assert.Empty(sim.IntroductionOf(editor).Cultures);
        Assert.Null(NeighbourhoodVoices.Public(w,editor));
        sim.AttendCitySession(sim.PreviewCitySession(g,CityActivity.PrintTable,w.CurrentDate));
        return CoastsLoad(w);
    }

    [Theory]
    [InlineData(501,"Català","Euskara")]
    [InlineData(507,"Euskara","Català")]
    public void Ibai_both_speakers_choose_their_own_views_and_the_editor_supplies_time_instead_of_money(
        int slot,string language,string other)
    {
        var w=IbaiTable(slot);
        var g=EditorialRegister.Group(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        var editor=w.Career!.CharacterId;
        var day=w.CurrentDate;
        var first=w.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(0);
        var second=w.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(1);
        Assert.Equal(sim.IntroductionOf(first).Cultures,sim.IntroductionOf(second).Cultures);
        int View(CharacterId id)=>sim.IntroductionOf(id).Views.Single(x=>x.Topic==CivicTopic.RegionalAutonomy).Direction;
        Assert.Equal(1,Math.Abs(View(first)));
        Assert.Equal(-View(first),View(second));
        Assert.NotEqual(NeighbourhoodVoices.Public(w,first)!.NationalIdentity,NeighbourhoodVoices.Public(w,second)!.NationalIdentity);
        Assert.Equal(language,NeighbourhoodVoices.JointLanguage(w,first,second));
        var paid=sim.InterviewOffer(OralEdition.Shared)!;
        Assert.NotNull(paid);
        Assert.Equal(4m,paid.Fee);
        var before=sim.PersonalFreeHours(day);
        var cash=w.PersonalBalance(editor);
        var treasury=w.Organizations[g].Cash;
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        sim.SetSupporterIdentity(new(["Spain"],[],[other,"Castellano"],""));
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        sim.SetSupporterIdentity(new([],[],[language],""));
        var quote=sim.InterviewOffer(OralEdition.Parallel)!;
        Assert.NotNull(quote);
        Assert.Null(quote.Work.Blocked);
        Assert.Equal(2m,quote.Fee);
        sim.SetSupporterIdentity(null);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(quote));
        Assert.Null(sim.CityReply(quote.Work.Visit));
        Assert.Null(w.Career.OralHistory);
        sim.SetSupporterIdentity(new([],[],[language.ToUpperInvariant()],""));
        var proof=sim.RecordInterview(quote);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(paid));
        Assert.Equal(cash-2m-paid.Work.Cost,w.PersonalBalance(editor));
        Assert.Equal(treasury,w.Organizations[g].Cash);
        Assert.Empty(proof.Entry().RestrictedTo!);
        Assert.DoesNotContain(language,proof.Entry().Description);
        sim.SetSupporterIdentity(new([],[],[other],""));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(before-paid.Work.Hours-1,sim.PersonalFreeHours(day));
        Assert.Equal(proof,Assert.Single(w.Career!.OralHistory!));
        Assert.False(proof.CanRead(day.AddDays(1),g,[first]));
        Assert.False(proof.CanRead(day.AddDays(43),g,[first,second]));
        sim.SetPersonalMode(false);
        var reading=day.AddDays(3);
        var forecast=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,reading);
        Assert.Equal(2,forecast.StoriesFromInterviews);
        var eventId=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,reading,null).Id;
        sim.AdvanceTo(reading);
        Assert.Equal(eventId,proof.FirstReading(w)!.Id);
        Assert.Equal(0,sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,day.AddDays(11)).StoriesFromInterviews);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(eventId,proof.FirstReading(w)!.Id);
        Assert.Equal(proof,Assert.Single(w.Career!.OralHistory!));
        Assert.Equal(other,Assert.Single(w.Career.Identity!.Languages));
        Assert.Single(w.Transactions,t=>t.Id==proof.Payment);
    }

    [Theory]
    [InlineData(502)]
    [InlineData(508)]
    public void Ibai_language_does_not_override_a_private_interview(int slot)
    {
        var w=IbaiTable(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["Castellano","Català","Euskara"],""));
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        Assert.Null(sim.InterviewOffer(OralEdition.Shared));
        var p=sim.RecordInterview(sim.InterviewOffer(OralEdition.Notebook)!);
        Assert.Null(p.Partner);
        Assert.Null(p.Payment);
        Assert.Equal(p,Assert.Single(CoastsLoad(w).Career!.OralHistory!));
    }

    [Fact]
    public void Ibai_three_remaining_hours_permit_paid_copy_only()
    {
        var w=IbaiTable(501);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["Català"],""));
        var stale=sim.InterviewOffer(OralEdition.Parallel)!;
        Assert.NotNull(stale);
        sim.DoPersonalActivity(PersonalActionKind.Rest);
        Assert.Equal(3,sim.PersonalFreeHours(w.CurrentDate));
        Assert.Null(sim.InterviewOffer(OralEdition.Parallel));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(stale));
        Assert.Null(sim.CityReply(stale.Work.Visit));
        var p=sim.RecordInterview(sim.InterviewOffer(OralEdition.Shared)!);
        Assert.Equal(0,sim.PersonalFreeHours(w.CurrentDate));
        Assert.Equal(p,Assert.Single(CoastsLoad(w).Career!.OralHistory!));
    }

    [Fact]
    public void Ibai_rejects_relabelled_copy_downgrade_and_changed_payment()
    {
        var w=IbaiTable(507);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.SetSupporterIdentity(new([],[],["Euskara"],""));
        var p=sim.RecordInterview(sim.InterviewOffer(OralEdition.Parallel)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                Assert.Equal(132,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["OralHistory"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=124);
            Reject((_,n)=>n["Edition"]=1);
            Reject((_,n)=>n["Partner"]=n["Host"]!.DeepClone());
            Reject((s,_)=>s["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==p.Payment)!["Amount"]=-4);
            Reject((s,_)=>s["History"]!.AsArray().Single(e=>e!["Type"]!.GetValue<string>()==OralLeaf.Evidence)!["RestrictedTo"]=null);
        });
    }
}
