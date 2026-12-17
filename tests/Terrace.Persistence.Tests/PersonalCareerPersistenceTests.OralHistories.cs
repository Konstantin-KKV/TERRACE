using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState OralTable(int slot=401,int actor=2)
    {
        var g=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Bosnia,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var self=w.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(actor);
        Assert.NotEmpty(sim.IntroductionOf(self).Cultures);
        sim.BeginPersonalCareer(self);
        Assert.Empty(sim.IntroductionOf(self).Cultures);
        sim.AttendCitySession(sim.PreviewCitySession(g,CityActivity.PrintTable,w.CurrentDate));
        return w;
    }

    [Theory]
    [InlineData(401,2,OralEdition.Shared)]
    [InlineData(402,2,OralEdition.Shared)]
    [InlineData(405,3,OralEdition.Shared)]
    [InlineData(401,2,OralEdition.Notebook)]
    [InlineData(404,1,OralEdition.Notebook)]
    public void Oral_editing_uses_one_real_shift_then_only_the_first_attended_evening(
        int slot,int actor,OralEdition edition)
    {
        var w=CoastsLoad(OralTable(slot,actor));
        var g=EditorialRegister.Group(slot);
        var self=w.Career!.CharacterId;
        var sim=CampaignSimulator.ForLivePilot(w);
        var day=w.CurrentDate;
        var on=day.AddDays(3);
        var hours=sim.PersonalFreeHours(day);
        var cash=w.PersonalBalance(self);
        var treasury=w.Organizations[g].Cash;
        var baseline=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,on);
        var quote=sim.InterviewOffer(edition)!;
        var shared=edition==OralEdition.Shared;
        Assert.NotNull(quote);
        Assert.Null(quote.Work.Blocked);
        var host=quote.Work.Visit.Host;
        int Trust(CharacterId other) => w.Relationships.SingleOrDefault(r=>r.From==other && r.To==self)?.Trust ?? 0;
        var hostTrust=Trust(host);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(quote with {Fee=25}));
        Assert.Null(sim.CityReply(quote.Work.Visit));
        var p=sim.RecordInterview(quote);
        Assert.Equal(hostTrust+(shared?3:5),Trust(host));
        Assert.Equal(hours-quote.Work.Hours,sim.PersonalFreeHours(day));
        Assert.Equal(cash-quote.Work.Cost-(shared?4:0),w.PersonalBalance(self));
        Assert.Equal(shared,p.Payment.HasValue);
        Assert.Equal(shared,p.Partner.HasValue);
        Assert.Equal(treasury,w.Organizations[g].Cash);
        Assert.Equal(p.Shift,sim.CityReply(quote.Work.Visit)!.Id);
        Assert.Null(sim.PublishedNewsItem(g,p.Entry().Id));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(quote));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(p,Assert.Single(w.Career!.OralHistory!));
        Assert.Null(sim.InterviewOffer(OralEdition.Notebook));
        if(p.Partner is { } second)
        {
            Assert.True(p.CanRead(day.AddDays(42),g,[host,second]));
            Assert.False(p.CanRead(day.AddDays(43),g,[host,second]));
            Assert.False(p.CanRead(day,g,[host,second]));
            Assert.False(p.CanRead(on,g,[host]));
            Assert.False(p.CanRead(on,EditorialRegister.Group(406),[host,second]));
        }
        sim.SetPersonalMode(false);
        var expected=baseline.EstimatedImpact+(shared?2:0);
        var paper=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,on);
        Assert.Equal(shared?2:0,paper.StoriesFromInterviews);
        Assert.Equal(expected,paper.EstimatedImpact);
        var first=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,on,null);
        Assert.Null(p.FirstReading(w));
        sim.AdvanceTo(on);
        w=CoastsLoad(w);
        Assert.Equal(expected,w.CommunityEvents.Single(e=>e.Id==first.Id).Outcome!.Impact);
        if(shared) Assert.Equal(first.Id,p.FirstReading(w)!.Id);
        else Assert.Null(p.FirstReading(w));
        sim=CampaignSimulator.ForLivePilot(w);
        var again=day.AddDays(11);
        Assert.Equal(baseline.EstimatedImpact,sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,again).EstimatedImpact);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddDays(7));
        sim.AttendCitySession(sim.PreviewCitySession(g,CityActivity.PrintTable,w.CurrentDate));
        Assert.NotNull(sim.CurrentCityInvitation());
        Assert.Null(sim.InterviewOffer(OralEdition.Shared));
        Assert.Null(sim.InterviewOffer(OralEdition.Notebook));
    }

    [Theory]
    [InlineData(403,2)]
    [InlineData(404,1)]
    [InlineData(401,0)]
    public void Oral_second_copy_needs_two_independent_permissions_and_a_current_offer(int slot,int actor)
    {
        var w=OralTable(slot,actor);
        var sim=CampaignSimulator.ForLivePilot(w);
        var offer=sim.InterviewOffer(OralEdition.Notebook)!;
        Assert.NotNull(offer);
        Assert.Null(sim.InterviewOffer(OralEdition.Shared));
        if(slot==404) Assert.Equal(2,offer.Work.Visit.Participants.Count);
        sim.AnswerCityInvitation(offer.Work,false);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(offer));
        Assert.Null(CoastsLoad(w).Career!.OralHistory);
    }

    [Fact]
    public void Oral_a_lost_budget_never_spends_the_last_hours_or_another_persons_money()
    {
        var w=OralTable();
        var sim=CampaignSimulator.ForLivePilot(w);
        var offer=sim.InterviewOffer(OralEdition.Shared)!;
        var editor=w.Career!.CharacterId;
        var hours=sim.PersonalFreeHours(w.CurrentDate);
        w.Transactions.Add(new(Guid.NewGuid(),w.CurrentDate,1-w.PersonalBalance(editor),
            editor.Value.ToString(),"Fixture wallet adjustment","Test only"));
        Assert.False(sim.InterviewOffer(OralEdition.Shared)!.Affordable);
        Assert.True(sim.InterviewOffer(OralEdition.Notebook)!.Affordable);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(offer));
        Assert.Equal(hours,sim.PersonalFreeHours(w.CurrentDate));
        Assert.Null(sim.CityReply(offer.Work.Visit));
        Assert.Equal(1m,w.PersonalBalance(editor));
        sim.RecordInterview(sim.InterviewOffer(OralEdition.Notebook)!);
        Assert.Equal(1m,w.PersonalBalance(editor));
    }

    [Fact]
    public void Oral_private_words_are_independent_of_citizenship_and_never_appear_in_proofs()
    {
        var w=OralTable();
        var sim=CampaignSimulator.ForLivePilot(w);
        var actor=w.Career!.CharacterId;
        sim.SetSupporterIdentity(new(["A","B"],[],["Bosanski"],""));
        var desc=SelfDescription.Blank with {Cultures=["Yugoslav","Mostar"],Affiliation="Private faith",Ethnicity="Private heritage"};
        sim.DescribeSelf(desc);
        Assert.Empty(sim.IntroductionOf(actor).Cultures);
        var leaf=sim.RecordInterview(sim.InterviewOffer(OralEdition.Shared)!);
        Assert.Contains("Bosnian",sim.IntroductionOf(leaf.Host).Cultures.Concat(sim.IntroductionOf(leaf.Partner!.Value).Cultures));
        Assert.DoesNotContain("Private",leaf.Entry().Description);
        Assert.Empty(leaf.Entry().RestrictedTo!);
        sim.DescribeSelf(desc with {ShareCultures=true});
        w=CoastsLoad(w);
        Assert.Equal(desc.Cultures,CampaignSimulator.ForLivePilot(w).IntroductionOf(actor).Cultures);
        Assert.Equal(["A","B"],w.Career!.Identity!.Citizenships);
        Assert.Equal("Private faith",w.Career.CurrentDescription.Affiliation);
    }

    [Fact]
    public void Oral_load_rejects_rewritten_or_orphaned_private_proofs_and_receipts()
    {
        var w=OralTable();
        var sim=CampaignSimulator.ForLivePilot(w);
        var p=sim.RecordInterview(sim.InterviewOffer(OralEdition.Shared)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["OralHistory"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=123);
            Reject((_,n)=>n["Edition"]=0);
            Reject((_,n)=>n["Partner"]=n["Host"]!.DeepClone());
            Reject((_,n)=>n["Shift"]=n["Visit"]!.DeepClone());
            Reject((_,n)=>n["Payment"]=Guid.NewGuid());
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("OralHistory"));
            Reject((s,_)=>s["History"]!.AsArray().RemoveAt(s["History"]!.AsArray().Count-1));
            Reject((s,_)=>s["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==p.Payment)!["Amount"]=-3);
        });
    }
}
