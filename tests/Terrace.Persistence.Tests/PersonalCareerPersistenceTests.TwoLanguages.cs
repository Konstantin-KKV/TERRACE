using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState TwoLanguageTable(int slot,SelfDescription? profile=null)
    {
        var g=EditorialRegister.Group(slot);
        var key=slot switch{105=>CircuitStarts.Serbia,801=>CircuitStarts.Kosovo,901=>CircuitStarts.Albania,
            1001 or 1002 or 1015=>CircuitStarts.Cyprus,
            1101 or 1102 or 1119=>CircuitStarts.Turkiye,
            1201 or 1202 or 1219=>CircuitStarts.Ukraine,
            1301 or 1302 or 1321 or 1322=>CircuitStarts.Italy,
            1401 or 1402 or 1415=>CircuitStarts.Israel,
            1501 or 1502 or 1503 or 1504=>CircuitStarts.Brazil,
            1601 or 1602 or 1603 or 1617=>CircuitStarts.Morocco,
            _=>throw new ArgumentOutOfRangeException(nameof(slot))};
        var world=CircuitStarts.CreateCountry(key,99,g);
        var sim=CampaignSimulator.ForLivePilot(world);
        var editor=world.Organizations[g].Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        Assert.NotEmpty(sim.IntroductionOf(editor).Cultures);
        sim.BeginPersonalCareer(editor);
        Assert.Null(NeighbourhoodVoices.Public(world,editor));
        Assert.Empty(sim.IntroductionOf(editor).Cultures);
        if (profile != null) sim.DescribeSelf(profile);
        sim.AttendCitySession(sim.PreviewCitySession(g,CityActivity.PrintTable,world.CurrentDate));
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(1601,"العربية","Français",true)]
    [InlineData(1601,"العربية","Français",false)]
    [InlineData(1602,"العربية","Français",true)]
    [InlineData(1602,"العربية","Français",false)]
    [InlineData(1603,"العربية","Français",true)]
    [InlineData(1603,"العربية","Français",false)]
    [InlineData(1617,"العربية","Français",true)]
    [InlineData(1617,"العربية","Français",false)]
    [InlineData(1501,"Português","Español",true)]
    [InlineData(1501,"Português","Español",false)]
    [InlineData(1502,"Português","Español",true)]
    [InlineData(1502,"Português","Español",false)]
    [InlineData(1503,"Português","English",true)]
    [InlineData(1503,"Português","English",false)]
    [InlineData(1504,"Português","English",true)]
    [InlineData(1504,"Português","English",false)]
    [InlineData(1401,"עברית","العربية",true)]
    [InlineData(1401,"עברית","العربية",false)]
    [InlineData(1402,"العربية","עברית",true)]
    [InlineData(1402,"العربية","עברית",false)]
    [InlineData(1415,"العربية","English",true)]
    [InlineData(1415,"العربية","English",false)]
    [InlineData(1301,"Italiano","Français",true)]
    [InlineData(1301,"Italiano","Français",false)]
    [InlineData(1302,"Italiano","English",true)]
    [InlineData(1302,"Italiano","English",false)]
    [InlineData(1321,"Italiano","English",true)]
    [InlineData(1321,"Italiano","English",false)]
    [InlineData(1322,"Italiano","Shqip",true)]
    [InlineData(1322,"Italiano","Shqip",false)]
    [InlineData(1201,"Українська","Русский",true)]
    [InlineData(1201,"Українська","Русский",false)]
    [InlineData(1202,"Українська","Polski",true)]
    [InlineData(1202,"Українська","Polski",false)]
    [InlineData(1219,"Українська","English",true)]
    [InlineData(1219,"Українська","English",false)]
    [InlineData(1101,"Kurmancî","Türkçe",true)]
    [InlineData(1101,"Kurmancî","Türkçe",false)]
    [InlineData(1102,"Türkçe","Deutsch",true)]
    [InlineData(1102,"Türkçe","Deutsch",false)]
    [InlineData(1119,"Türkçe","Kurmancî",true)]
    [InlineData(1119,"Türkçe","Kurmancî",false)]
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
        Assert.Equal(slot==1015,sim.InterviewOffer(OralEdition.RotationCard)!=null);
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
    public void Zellij_history_is_shared_but_interviews_positions_and_permission_belong_to_individuals()
    {
        var g=EditorialRegister.Group(1603);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Morocco,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        OralSubject Table(int slot)=>NeighbourhoodVoices.Subject(w,EditorialRegister.Group(slot))!;
        CharacterId Member(int slot,int i)=>w.Organizations[EditorialRegister.Group(slot)].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var article=Table(1601).History!;
        Assert.Equal("context",article.Confidence);
        Assert.Equal(new DateOnly(2024,2,12),article.Published);
        Assert.Equal(article.Url,Table(1602).History!.Url);
        Assert.NotEqual(article.Ru,Table(1602).History!.Ru);
        Assert.Contains("Tifinagh",Table(1602).History!.En);
        Assert.Equal("documented",Table(1603).History!.Confidence);
        Assert.Equal(new DateOnly(2025,7,3),Table(1603).History!.Published);
        Assert.Same(Table(1603).History,Table(1617).History);
        Assert.NotEqual(Table(1603).Question,Table(1617).Question);
        Assert.Null(NeighbourhoodVoices.Subject(w,EditorialRegister.Group(1604)));
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,Member(1617,0)));
        Assert.Null(NeighbourhoodVoices.Pair(w,Member(1603,0),Member(1617,1)));
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(Member(1601,0)).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(Member(1601,1)).Views);
        Assert.Equal("Moroccan and French",NeighbourhoodVoices.Public(w,Member(1617,0))!.NationalIdentity);
        Assert.Null(NeighbourhoodVoices.Public(w,Member(1603,1))!.NationalIdentity);
        sim.BeginPersonalCareer(Member(1603,1));
        Assert.Null(NeighbourhoodVoices.Public(w,w.Career!.CharacterId));
        Assert.Null(w.Career.Identity);
        Assert.Empty(sim.IntroductionOf(w.Career.CharacterId).Views);
        var b=TwoLanguageTable(1602);
        var s=CampaignSimulator.ForLivePilot(b);
        s.SetSupporterIdentity(new([],[],["Tachelhit","Darija"],""));
        Assert.Null(s.InterviewOffer(OralEdition.CoEdited));
        Assert.Null(s.InterviewOffer(OralEdition.Parallel));
        Assert.NotNull(s.InterviewOffer(OralEdition.Shared));
        s.SetSupporterIdentity(new([],[],["العربية","Français"],""));
        Assert.NotNull(s.InterviewOffer(OralEdition.Parallel));
        Assert.Empty(b.Career!.Identity!.Citizenships);
        Assert.Equal("",b.Career.CurrentDescription.Nationality);
    }

    [Theory]
    [InlineData(105)]
    [InlineData(801)]
    [InlineData(901)]
    [InlineData(1001)]
    [InlineData(1101)]
    [InlineData(1201)]
    [InlineData(1301)]
    [InlineData(1401)]
    [InlineData(1502)]
    [InlineData(1601)]
    public void Private_origin_fields_do_not_assign_interview_partners_work_terms_or_guest_turnout(int slot)
    {
        var group = EditorialRegister.Group(slot);
        var baseline = SelfDescription.Blank with { Nationality="Portuguese", Ethnicity="Mixed", Affiliation="Christian" };
        WorldState Read(SelfDescription card)
        {
            var w = TwoLanguageTable(slot,card);
            var editor = w.Career!.CharacterId;
            var sim = CampaignSimulator.ForLivePilot(w);
            var shared = sim.InterviewOffer(OralEdition.Shared)!;
            var pair = NeighbourhoodVoices.Pair(w,shared.Work.Visit.Host,shared.Partner!.Value)!;
            sim.SetSupporterIdentity(new([],[],[pair.EditorText,pair.ReaderText],""));
            w = CoastsLoad(w);
            sim = CampaignSimulator.ForLivePilot(w);
            Assert.NotNull(sim.InterviewOffer(OralEdition.CoEdited));
            var leaf = sim.RecordInterview(sim.InterviewOffer(OralEdition.Parallel)!);
            Assert.Equal(editor,leaf.Editor);
            sim.SetPersonalMode(false);
            var when = w.CurrentDate.AddDays(4);
            var plan = sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,when,null);
            sim.AdvanceTo(when);
            w = CoastsLoad(w);
            Assert.Equal(plan.Id,leaf.FirstReading(w)!.Id);
            var after = w.Career!.CurrentDescription;
            Assert.Equal((card.Nationality,card.Ethnicity,card.Affiliation),(after.Nationality,after.Ethnicity,after.Affiliation));
            return w;
        }
        var a = Read(baseline);
        var first = Assert.Single(a.Career!.OralHistory!);
        var expected = first.FirstReading(a)!.Outcome!;
        Assert.NotEmpty(expected.Participants);
        Assert.NotEmpty(a.Relationships);
        foreach (var other in new[] {baseline with { Nationality="Brazilian" },
                                     baseline with { Ethnicity="Arab" },
                                     baseline with { Affiliation="Muslim" }})
        {
            var b = Read(other);
            var copy = Assert.Single(b.Career!.OralHistory!);
            var outcome = copy.FirstReading(b)!.Outcome!;
            var visit = Assert.Single(a.Career.CityVisits!);
            var arrival = Assert.Single(b.Career.CityVisits!);
            Assert.Equal(visit.Host,arrival.Host);
            Assert.Equal(visit.Participants.ToArray(),arrival.Participants.ToArray());
            Assert.Equal((first.Host,first.Partner,first.Editor),(copy.Host,copy.Partner,copy.Editor));
            Assert.Equal(expected.Participants.ToArray(),outcome.Participants.ToArray());
            Assert.Equal(expected.Impact,outcome.Impact);
            Assert.Equal(a.Transactions.Single(t=>t.Id==first.Payment).Amount,b.Transactions.Single(t=>t.Id==copy.Payment).Amount);
            Assert.Equal(a.PersonalBalance(first.Editor),b.PersonalBalance(copy.Editor));
            Assert.Equal(a.Organizations[group].Cash,b.Organizations[group].Cash);
            Assert.Equal(a.Relationships.ToArray(),b.Relationships.ToArray());
            Assert.Equal(a.OrganizationRelationships.ToArray(),b.OrganizationRelationships.ToArray());
        }
    }

    [Fact]
    public void Varzea_two_citizenships_preserve_the_same_choices_costs_directed_ties_and_audience()
    {
        var g=EditorialRegister.Group(1502);
        WorldState Print(string country,string description)
        {
            var w=TwoLanguageTable(1502);
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.SetSupporterIdentity(new([country],[],["Português","Español"],""));
            sim.DescribeSelf(SelfDescription.Blank with {Nationality=description});
            var edition=sim.RecordInterview(sim.InterviewOffer(OralEdition.Parallel)!);
            Assert.Equal("Español",NeighbourhoodVoices.Pair(w,edition.Host,edition.Partner!.Value)!.ReaderText);
            sim.SetPersonalMode(false);
            var reading=w.CurrentDate.AddDays(4);
            var evening=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,reading,null);
            sim.AdvanceTo(reading);
            var saved=CoastsLoad(w);
            var printed=Assert.Single(saved.Career!.OralHistory!);
            var result=printed.FirstReading(saved)!;
            Assert.Equal(evening.Id,result.Id);
            Assert.Equal(4,result.Outcome!.Participants.Count);
            Assert.Equal(8,result.Outcome.Impact);
            Assert.Equal(35m,result.Cost);
            Assert.Equal(-2m,saved.Transactions.Single(t=>t.Id==printed.Payment).Amount);
            Assert.Equal(country,Assert.Single(saved.Career.Identity!.Citizenships));
            Assert.Equal(description,saved.Career.CurrentDescription.Nationality);
            Assert.Empty(CampaignSimulator.ForLivePilot(saved).IntroductionOf(edition.Editor).Cultures);
            return saved;
        }
        var a=Print("Brazil","Brazilian");
        var b=Print("Uruguay","Uruguayan");
        Assert.NotEmpty(a.Relationships);
        Assert.Equal(a.Relationships.ToArray(),b.Relationships.ToArray());
        Assert.Equal(a.OrganizationRelationships.ToArray(),b.OrganizationRelationships.ToArray());
        Assert.Equal(a.PersonalBalance(a.Career!.CharacterId),b.PersonalBalance(b.Career!.CharacterId));
        Assert.Equal(a.Organizations[g].Cash,b.Organizations[g].Cash);
        Assert.Equal(a.CommunityEvents.Single(e=>e.OrganizationId==g).Outcome!.Participants,
                     b.CommunityEvents.Single(e=>e.OrganizationId==g).Outcome!.Participants);
    }

    [Fact]
    public void Varzea_sharing_a_trip_does_not_transfer_an_interview_or_publish_a_private_identity()
    {
        var g=EditorialRegister.Group(1502);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        CharacterId Member(int slot,int i)=>w.Organizations[EditorialRegister.Group(slot)].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var iara=Member(1502,0);
        var breno=Member(1502,1);
        var gil=Member(1503,0);
        Assert.Equal("Português",NeighbourhoodVoices.Public(w,iara)!.Language);
        Assert.Equal("Português",NeighbourhoodVoices.Public(w,gil)!.Language);
        Assert.Equal("Brazilian and Uruguayan",NeighbourhoodVoices.Public(w,breno)!.NationalIdentity);
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,gil));
        Assert.Null(NeighbourhoodVoices.Pair(w,gil,breno));
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(Member(1501,0)).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(Member(1501,1)).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,0),sim.IntroductionOf(iara).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(gil).Views);
        sim.BeginPersonalCareer(breno);
        Assert.Null(w.Career!.Identity);
        Assert.Null(NeighbourhoodVoices.Pair(w,iara,breno));
        sim.SetSupporterIdentity(new([],[],["Português","Libras"],""));
        var card=SelfDescription.Blank with { Nationality="Uruguayan",Cultures=["Porto Alegre","Uruguayan"],
            Politics=PoliticalLife.Independent };
        sim.DescribeSelf(card);
        w=CoastsLoad(w);
        Assert.True(card.Same(w.Career!.CurrentDescription));
        Assert.Empty(w.Career.Identity!.Citizenships);
        var publicCard=CampaignSimulator.ForLivePilot(w).IntroductionOf(breno);
        Assert.Empty(publicCard.Cultures);
        Assert.Empty(publicCard.Views);
        Assert.Equal(PoliticalLife.Unspecified,publicCard.Politics);

        var b=TwoLanguageTable(1504);
        var s=CampaignSimulator.ForLivePilot(b);
        s.SetSupporterIdentity(new([],[],["Português","Libras"],""));
        Assert.Null(s.InterviewOffer(OralEdition.Parallel));
        Assert.NotNull(s.InterviewOffer(OralEdition.CoEdited));
        s.SetSupporterIdentity(new([],[],["Português","English"],""));
        Assert.NotNull(s.InterviewOffer(OralEdition.Parallel));
    }

    [Fact]
    public void Carmel_witnesses_and_players_choose_identity_independently_of_language_practice_and_ballot()
    {
        var g=EditorialRegister.Group(1401);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Israel,99,g);
        CharacterId Speaker(int slot,int i)=>w.Organizations[EditorialRegister.Group(slot)].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var yael=Speaker(1401,0);
        var samir=Speaker(1401,1);
        var mariam=Speaker(1402,0);
        var rami=Speaker(1402,1);
        var laila=Speaker(1415,0);
        var sim=CampaignSimulator.ForLivePilot(w);
        foreach(var p in new[]{yael,samir}) Assert.Equal("Israeli",NeighbourhoodVoices.Public(w,p)!.NationalIdentity);
        Assert.Equal("Palestinian",NeighbourhoodVoices.Public(w,mariam)!.NationalIdentity);
        Assert.Equal("Arab and Israeli",NeighbourhoodVoices.Public(w,rami)!.NationalIdentity);
        Assert.Null(NeighbourhoodVoices.Public(w,laila)!.NationalIdentity);
        foreach(var p in new[]{samir,mariam,laila}) Assert.Equal("العربية",NeighbourhoodVoices.Public(w,p)!.Language);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(yael).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(samir).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(mariam).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,0),sim.IntroductionOf(laila).Views);
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,mariam));
        Assert.Null(NeighbourhoodVoices.Pair(w,yael,mariam));
        sim.BeginPersonalCareer(samir);
        Assert.Null(w.Career!.Identity);
        Assert.Null(NeighbourhoodVoices.Public(w,samir));
        Assert.Equal(SelfDescription.Blank with {Cultures=w.Career.CurrentDescription.Cultures},w.Career.CurrentDescription);
        sim.SetSupporterIdentity(new(["Israel"],[],["עברית","العربية"],""));
        var privateNote=SelfDescription.Blank with { Nationality="Palestinian",Cultures=["Haifa","Arab"],
            Affiliation="Christian",Practice="Sunday service",Politics=PoliticalLife.Independent };
        sim.DescribeSelf(privateNote);
        w=CoastsLoad(w);
        Assert.True(privateNote.Same(w.Career!.CurrentDescription));
        Assert.Equal("Israel",Assert.Single(w.Career.Identity!.Citizenships));
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Empty(sim.IntroductionOf(samir).Views);
        Assert.Empty(sim.IntroductionOf(samir).Cultures);
        Assert.Equal(PoliticalLife.Unspecified,sim.IntroductionOf(samir).Politics);
        sim.DescribeSelf(privateNote with {ShareCultures=true,Practice="Secular"});
        var copy=CoastsLoad(w);
        var shown=CampaignSimulator.ForLivePilot(copy).IntroductionOf(samir);
        Assert.Equal(privateNote.Cultures,shown.Cultures);
        Assert.Empty(shown.Views);
        Assert.Equal(PoliticalLife.Unspecified,shown.Politics);
        Assert.Equal("Palestinian",copy.Career!.CurrentDescription.Nationality);
        Assert.Equal("Christian",copy.Career.CurrentDescription.Affiliation);
        Assert.Equal("Secular",copy.Career.CurrentDescription.Practice);
        Assert.Equal("Sunday service",copy.Career.Descriptions![0].Description!.Practice);
        Assert.Equal(new[]{"עברית","العربية"},copy.Career.Identity!.Languages);
    }

    [Fact]
    public void Filigrana_politics_belong_to_individuals_and_do_not_spread_from_a_language_or_an_address()
    {
        var g=EditorialRegister.Group(1321);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Italy,99,g);
        CharacterId Speaker(int slot,int i)=>w.Organizations[EditorialRegister.Group(slot)].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var enzo=Speaker(1321,0);
        var giada=Speaker(1321,1);
        var paolo=Speaker(1302,1);
        var marco=Speaker(1322,1);
        var sim=CampaignSimulator.ForLivePilot(w);
        foreach(var p in new[]{enzo,giada,paolo}) Assert.Equal("Italian",NeighbourhoodVoices.Public(w,p)!.NationalIdentity);
        Assert.Equal("Italiano",NeighbourhoodVoices.Public(w,enzo)!.Language);
        Assert.Equal("English",NeighbourhoodVoices.Public(w,giada)!.Language);
        Assert.Equal("English",NeighbourhoodVoices.Public(w,paolo)!.Language);
        Assert.Null(NeighbourhoodVoices.Public(w,marco)!.NationalIdentity);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(enzo).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(giada).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(paolo).Views);
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,paolo));
        Assert.Null(NeighbourhoodVoices.Pair(w,enzo,marco));
        var votes=sim.StandOpinionOf(g);
        Assert.Equal((1,1,0,2),(votes.OpposeCampaigning,votes.FavourCampaigning,votes.Undecided,votes.Undisclosed));
        sim.BeginPersonalCareer(giada);
        Assert.Null(w.Career!.Identity);
        Assert.Null(NeighbourhoodVoices.Public(w,giada));
        sim.SetSupporterIdentity(new([],[],["Italiano","English"],""));
        var copy=CoastsLoad(w);
        var identity=copy.Career!.Identity!;
        Assert.Empty(identity.Citizenships);
        Assert.Empty(identity.Ancestries);
        var reloaded=CampaignSimulator.ForLivePilot(copy);
        Assert.Empty(reloaded.IntroductionOf(giada).Views);
        Assert.Empty(reloaded.IntroductionOf(giada).Cultures);
        Assert.Equal(1,reloaded.StandOpinionOf(g).FavourCampaigning);
        Assert.Equal(0,reloaded.StandOpinionOf(g).OpposeCampaigning);
    }

    [Fact]
    public void Vatra_public_identity_is_independent_of_language_and_not_inherited_by_the_player()
    {
        var g=EditorialRegister.Group(1201);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Ukraine,99,g);
        CharacterId Speaker(int slot,int i)=>w.Organizations[EditorialRegister.Group(slot)].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var a=Speaker(1201,0);
        var b=Speaker(1201,1);
        var neighbour=Speaker(1202,0);
        var editor=Speaker(1219,1);
        var sim=CampaignSimulator.ForLivePilot(w);
        foreach(var p in new[]{a,b,neighbour}) Assert.Equal("Ukrainian",NeighbourhoodVoices.Public(w,p)!.NationalIdentity);
        Assert.Equal("Українська",NeighbourhoodVoices.Public(w,a)!.Language);
        Assert.Equal("Русский",NeighbourhoodVoices.Public(w,b)!.Language);
        Assert.Equal("English",NeighbourhoodVoices.Public(w,editor)!.Language);
        Assert.Null(NeighbourhoodVoices.Public(w,editor)!.NationalIdentity);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(a).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(b).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(neighbour).Views);
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,neighbour));
        Assert.Null(NeighbourhoodVoices.Pair(w,a,editor));
        var votes=sim.StandOpinionOf(g);
        Assert.Equal((1,1,0,2),(votes.OpposeCampaigning,votes.FavourCampaigning,votes.Undecided,votes.Undisclosed));
        sim.BeginPersonalCareer(b);
        Assert.Null(w.Career!.Identity);
        Assert.Null(NeighbourhoodVoices.Public(w,b));
        sim.SetSupporterIdentity(new([],[],["Українська","Русский"],""));
        var copy=CoastsLoad(w);
        var identity=copy.Career!.Identity!;
        Assert.Empty(identity.Citizenships);
        Assert.Empty(identity.Ancestries);
        var reloaded=CampaignSimulator.ForLivePilot(copy);
        Assert.Empty(reloaded.IntroductionOf(b).Views);
        Assert.Empty(reloaded.IntroductionOf(b).Cultures);
        Assert.Equal(1,reloaded.StandOpinionOf(g).FavourCampaigning);
        Assert.Equal(0,reloaded.StandOpinionOf(g).OpposeCampaigning);
    }

    [Fact]
    public void Turna_speakers_share_culture_but_disagree_and_players_choose_their_own_words()
    {
        var g=EditorialRegister.Group(1101);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,99,g);
        CharacterId Speaker(int slot,int i)=>w.Organizations[EditorialRegister.Group(slot)].Members.Keys.OrderBy(id=>id.Value).ElementAt(i);
        var a=Speaker(1101,0);
        var b=Speaker(1101,1);
        var van=Speaker(1119,1);
        var sim=CampaignSimulator.ForLivePilot(w);
        foreach(var p in new[]{a,b,van}) Assert.Contains("Kurdish",sim.IntroductionOf(p).Cultures);
        Assert.Equal("Kurdish",NeighbourhoodVoices.Public(w,a)!.NationalIdentity);
        Assert.Null(NeighbourhoodVoices.Public(w,b)!.NationalIdentity);
        Assert.Equal("Turkish",NeighbourhoodVoices.Public(w,van)!.NationalIdentity);
        Assert.Equal("Kurmancî",NeighbourhoodVoices.Public(w,van)!.Language);
        Assert.Contains((CivicTopic.PoliticalActivism,1),sim.IntroductionOf(a).Views);
        Assert.Contains((CivicTopic.PoliticalActivism,-1),sim.IntroductionOf(b).Views);
        var votes=sim.StandOpinionOf(g);
        Assert.Equal((1,1,0,2),(votes.OpposeCampaigning,votes.FavourCampaigning,votes.Undecided,votes.Undisclosed));
        Assert.False(NeighbourhoodVoices.VolunteeredAt(w,g,van));
        sim.BeginPersonalCareer(a);
        Assert.Null(w.Career!.Identity);
        Assert.Empty(sim.IntroductionOf(a).Cultures);
        Assert.Empty(sim.IntroductionOf(a).Views);
        sim.SetSupporterIdentity(new([],[],["Kurmancî","Türkçe"],""));
        var copy=CoastsLoad(w);
        var identity=copy.Career!.Identity!;
        Assert.Empty(identity.Citizenships);
        Assert.Empty(identity.Ancestries);
        var reloaded=CampaignSimulator.ForLivePilot(copy);
        Assert.Empty(reloaded.IntroductionOf(a).Views);
        Assert.Equal(0,reloaded.StandOpinionOf(g).FavourCampaigning);
        Assert.Equal(1,reloaded.StandOpinionOf(g).OpposeCampaigning);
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

    [Theory]
    [InlineData(true,4,9,2,PlayerTier.A)]
    [InlineData(true,21,9,2,PlayerTier.A)]
    [InlineData(true,22,6,3,PlayerTier.B)]
    [InlineData(false,4,6,3,PlayerTier.B)]
    public void Pyla_bench_and_clock_have_one_timed_attempt_instead_of_a_public_reading(
        bool cards,int wait,int performance,int place,PlayerTier tier)
    {
        var w=TwoLanguageTable(1015);
        var sim=CampaignSimulator.ForLivePilot(w);
        var day=w.CurrentDate;
        var g=EditorialRegister.Group(1015);
        var treasury=w.Organizations[g].Cash;
        var offer=sim.InterviewOffer(cards ? OralEdition.RotationCard : OralEdition.Shared)!;
        var before=w.PersonalBalance(w.Career!.CharacterId);
        var sheet=sim.RecordInterview(offer);
        var b=sheet.Partner!.Value;
        Assert.Equal(before-offer.Work.Cost-(cards ? 7m : 4m),w.PersonalBalance(sheet.Editor));
        Assert.Equal(treasury,w.Organizations[g].Cash);
        Assert.Null(sim.InterviewOffer(OralEdition.Shared));
        var cup=CommunityEventKind.Tournament;
        var size=CommunityEventScale.Local;
        var date=day.AddDays(wait);
        Assert.Equal(0,sheet.Contribution(w,cup,date,g,[sheet.Host]));
        Assert.Equal(0,sheet.Contribution(w,cup,date,g,[b]));
        Assert.Equal(0,sheet.Contribution(w,cup,day.AddDays(3),g,[sheet.Host,b]));
        Assert.Equal(0,sheet.Contribution(w,cup,date,EditorialRegister.Group(1001),[sheet.Host,b]));
        sim.SetPersonalMode(false);
        var alternative=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,size,date);
        Assert.Equal(cards ? 0 : 2,alternative.StoriesFromInterviews);
        var preview=sim.PreviewCommunityEvent(g,cup,size,date);
        Assert.Equal(performance,preview.EstimatedImpact);
        Assert.Equal(place,preview.ExpectedPlace);
        Assert.Equal(performance-6,preview.RotationBonus);
        var id=sim.ScheduleCommunityEvent(g,cup,size,date,null).Id;
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(date);
        var outcome=w.CommunityEvents.Single(e=>e.Id==id).Outcome!;
        Assert.Equal(place,outcome.TournamentPlace);
        Assert.Equal(performance,outcome.Impact);
        Assert.Equal(treasury-65m,w.Organizations[g].Cash);
        Assert.Equal(performance==9,sheet.FirstUse(w,b)!=null);
        Assert.Equal(0,sim.PreviewCommunityEvent(g,cup,size,date.AddDays(5)).RotationBonus);
        Assert.Equal(tier,sim.PlayerRankingsOf(g,PlayerRankingKind.TerraceAchievements)
            .Single(i=>i.Id=="event:"+id.Value.ToString("D")).SimulationTier);
        if(performance==9) WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(140,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=139);
            Reject(j=>j["CommunityEvents"]!.AsArray().Single(e=>e!["Id"]!.GetValue<Guid>()==id.Value)!["Outcome"]!["TournamentPlace"]=1);
            Reject(j=>j["CommunityEvents"]!.AsArray().Single(e=>e!["Id"]!.GetValue<Guid>()==id.Value)!["Outcome"]!["Impact"]=22);
            Reject(j=>j["PersonalCareer"]!["OralHistory"]![0]!["Edition"]=1);
        });
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(sheet,Assert.Single(w.Career!.OralHistory!));
        Assert.Equal(performance==9 ? 1 : 0,w.History.Count(e=>e.Type==OralLeaf.UseEvidence));
        Assert.Equal(place,w.CommunityEvents.Single(e=>e.Id==id).Outcome!.TournamentPlace);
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
