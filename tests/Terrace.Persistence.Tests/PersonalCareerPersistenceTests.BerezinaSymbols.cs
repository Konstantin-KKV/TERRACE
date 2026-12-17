using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Berezina_country_identifier_is_distinct_from_the_personal_and_cultural_contexts()
    {
        var c=Charter(301);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,c.Group);
        var now=w.CurrentDate;
        var sim=CampaignSimulator.ForLivePilot(w);
        var state=SymbolRegistry.Official(SymbolRegistry.Belarus,now)!;
        var historic=SymbolRegistry.Resolve(SymbolRegistry.HeritageFlag)!;
        Assert.Equal(SymbolRegistry.StateFlag,state.Id);
        Assert.Equal(SymbolKind.Historical,historic.Kind);
        Assert.Null(SymbolRegistry.Official(SymbolRegistry.Belarus,now.AddDays(-1)));
        Assert.False(historic.Available(SymbolUse.Geography,now));
        Assert.False(state.Available(SymbolUse.Workshop,now));
        Assert.True(SymbolRegistry.CanPrint(w,c.Group,historic,now));
        Assert.False(SymbolRegistry.CanPrint(w,w.Organizations.Keys.First(id=>!StandCompact.Charters.ContainsKey(id)),historic,now));
        Assert.Equal(new[]{state,historic},SymbolRegistry.Notebook(w,now));
        Assert.DoesNotContain(SymbolRegistry.Notebook(CircuitStarts.Create(99,false,RegionalCircuitCampaign.CustomsHouseStand),now),
            p=>p.Country==SymbolRegistry.Belarus);
        Assert.Throws<InvalidOperationException>(()=>sim.SaveStandDesign(c.Group,null,"Geography",StandSurface.LowerId,
            [state.Layer(Guid.NewGuid())]));
        var layer=historic.Layer(Guid.NewGuid());
        Assert.Equal(["WWWWWW","RRRRRR","WWWWWW"],StandDesignGeometry.Pattern(3,6,[layer]));
        sim.SaveStandDesign(c.Group,null,"Three stripes",StandSurface.LowerId,[layer]);
        var archived=CoastsLoad(w);
        Assert.Single(SymbolRegistry.Sources(archived,c.Group,historic,now));
        Assert.Empty(SymbolRegistry.Sources(archived,c.Group,state,now));
        Assert.Empty(archived.Choreographies);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Berezina_citizenship_and_personal_preferences_do_not_supply_a_vote(bool citizen)
    {
        var c=Charter(309);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,c.Group);
        var sim=CampaignSimulator.ForLivePilot(w);
        var actor=c.Founder(2);
        sim.BeginPersonalCareer(actor);
        var before=sim.IntroductionOf(actor);
        var ballot=sim.StandOpinionOf(c.Group);
        if(citizen) sim.SetSupporterIdentity(new SupporterIdentity(["Беларусь"],[],[],""));
        Assert.Null(w.Career!.SymbolChoices);
        sim.SetPersonalMark(SymbolRegistry.HeritageFlag,SymbolContext.Notebook,2);
        sim.SetPersonalMark(SymbolRegistry.StateFlag,SymbolContext.Notebook,-2);
        sim.SetPersonalMark(SymbolRegistry.StateFlag,SymbolContext.Yearbook,1);
        Assert.Throws<InvalidOperationException>(()=>sim.SetPersonalMark("symbol/coast-01",SymbolContext.Yearbook,2));
        w=CoastsLoad(w);
        var after=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(citizen,w.Career!.Identity!=null);
        Assert.Equal(SymbolRegistry.StateFlag,w.Career.PersonalMark(SymbolContext.Yearbook,w.CurrentDate)!.Id);
        Assert.Equal(SymbolRegistry.HeritageFlag,w.Career.PersonalMark(SymbolContext.Notebook,w.CurrentDate)!.Id);
        Assert.Equal(before.Views,after.IntroductionOf(actor).Views);
        Assert.Equal(ballot,after.StandOpinionOf(c.Group));
        Assert.Equal(c.Opening(),w.Compact(c.Group));
        Assert.All(w.History.Where(h=>h.Type==SymbolChoice.Evidence),h=>
        {
            Assert.Empty(h.RestrictedTo!);
            Assert.Null(after.HistoryTextFor(h.Id,c.Group));
        });
        Assert.Empty(w.MotifReviews);
    }

    [Theory]
    [InlineData(305,false,false,MotifVerdict.Amend)]
    [InlineData(305,true,false,MotifVerdict.Rejected)]
    [InlineData(307,false,false,MotifVerdict.Rejected)]
    [InlineData(307,false,true,MotifVerdict.Amend)]
    [InlineData(307,true,true,MotifVerdict.Rejected)]
    public void Berezina_editors_vote_on_visible_work_only(int slot,bool repeat,bool evening,MotifVerdict expected)
    {
        var c=Charter(slot);
        var g=c.Group;
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        if(evening)
        {
            var date=Enumerable.Range(2,12).Select(i=>w.CurrentDate.AddDays(i)).First(day=>
                sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,day).Funding[0].UnavailableReason==null);
            var project=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
            sim.AdvanceTo(date.AddDays(1));
            w=CoastsLoad(w);
            sim=CampaignSimulator.ForLivePilot(w);
            var outcome=w.CommunityEvents.Single(e=>e.Id==project.Id).Outcome!;
            Assert.Equal(CommunityEventResult.Completed,outcome.Result);
            Assert.Contains(c.Founder(1),outcome.Participants);
        }
        var members=w.Organizations[g].Members.ToArray();
        var relations=w.Relationships.ToArray();
        var cash=w.Organizations[g].Cash;
        var home=sim.UpcomingMatchdays(g).First(f=>f.HomeClubId==w.Organizations[g].ClubId &&
            f.Date>w.CurrentDate.AddDays(6) && f.Kind==FootballFixtureKind.Club);
        var layer=SymbolRegistry.Resolve(SymbolRegistry.HeritageFlag)!.Layer(Guid.NewGuid());
        var copy=layer with {Column=6,LayerId=Guid.NewGuid()};
        var design=sim.SaveStandDesign(g,null,"Three bands",StandSurface.LowerId,repeat ? [layer,copy] : [layer]);
        var layout=StandDesignCatalog.LayoutIdFor(design.Id,1);
        Assert.Equal(repeat,CampaignSimulator.RepeatedPrint(design.Latest));
        var hidden=design.Latest with {Layers=[layer with {Hidden=true}]};
        Assert.False(MotifReview.NeedsVote(MotifReview.Visible(hidden)));
        var plain=new DesignElement(DesignElementKind.Cards,0,0,3,6,DesignColour.Green,DesignMaterial.Card);
        Assert.Empty(MotifReview.Visible(design.Latest with {Layers=[layer,plain]}));
        Assert.False(CampaignSimulator.RepeatedPrint(design.Latest with {Layers=[layer,copy,plain]}));
        Assert.Equal(CampaignSimulator.HeritageReview,sim.ChoreographyUnavailableReason(g,home.Id,layout));
        MotifReview Propose(MotifMotion motion)=>sim.ProposeMotif(design.Id,1,home.Id,motion)!;
        sim.HoldMotifVote(Propose(MotifMotion.Submit));
        Assert.Null(Propose(MotifMotion.Civic));
        var ballot=Propose(MotifMotion.AsDrawn);
        Assert.Equal(expected,ballot.Verdict);
        Assert.Equal(4,ballot.Voices.Length);
        Assert.Equal(3,ballot.Required);
        Assert.Throws<InvalidOperationException>(()=>sim.HoldMotifVote(ballot with {Required=1}));
        sim.HoldMotifVote(ballot);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmChoreography(g,home.Id,layout));
        Assert.Equal(cash,w.Organizations[g].Cash);
        Assert.Equal(members,w.Organizations[g].Members.ToArray());
        Assert.Equal(relations,w.Relationships.ToArray());
        var restored=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(expected,restored.MotifReviews.Last().Verdict);
        if(expected==MotifVerdict.Rejected)
        {
            Assert.Null(Propose(MotifMotion.Programme));
            Assert.Equal(CampaignSimulator.HeritageRefusal,sim.ChoreographyUnavailableReason(g,home.Id,layout));
            Assert.Empty(restored.Choreographies.Where(x=>x.OrganizationId==g));
            return;
        }
        var note=Propose(MotifMotion.Programme);
        Assert.Equal(MotifVerdict.Accepted,note.Verdict);
        Assert.Equal(3,note.Support);
        sim.HoldMotifVote(note);
        var order=sim.ConfirmChoreography(g,home.Id,layout);
        Assert.Equal(sim.EstimateStandDesign(design.Id,1).PreparationDays+1,order.Design!.PreparationDays);
        Assert.True(cash>restored.Organizations[g].Cash);
        Assert.Single(CoastsLoad(restored).History,h=>h.Type==MotifReview.Issued);
    }

    [Fact]
    public void Berezina_editorial_register_never_assigns_the_player_a_political_view()
    {
        var c=Charter(305);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,c.Group);
        var sim=CampaignSimulator.ForLivePilot(w);
        var roster=sim.EditorialStatements(c.Group);
        Assert.Equal(4,roster.Select(v=>v.Voice).Distinct().Count());
        Assert.Equal(4,roster.Select(v=>v.State).Distinct().Count());
        Assert.Equal(4,roster.Select(v=>v.Heritage).Distinct().Count());
        sim.BeginPersonalCareer(c.Founder(0));
        sim.SetPersonalMark(SymbolRegistry.StateFlag,SymbolContext.Notebook,2);
        sim.SetPersonalMark(SymbolRegistry.HeritageFlag,SymbolContext.Notebook,-2);
        var carried=CampaignSimulator.ForLivePilot(CoastsLoad(w)).EditorialStatements(c.Group);
        Assert.Equal(roster.Skip(1),carried);
        Assert.Equal(4,w.Organizations[c.Group].Members.Count);
    }
}
