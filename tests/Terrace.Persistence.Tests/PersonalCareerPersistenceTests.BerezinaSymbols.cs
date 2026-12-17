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
}
