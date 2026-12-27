using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void CitizenshipReferences_are_dated_and_never_come_from_a_hobby_or_regional_sign()
    {
        var owner=RegionalCircuitCampaign.CustomsHouseStand;
        var world=CircuitStarts.Create(99,false,owner);
        var game=CampaignSimulator.ForLivePilot(world);
        var who=world.Organizations[owner].Members.Keys.First();
        var starts=world.CurrentDate;
        var law=new SupporterIdentity(["Serrandia","Лорвенн","Old quay"],["Spain"],["Belarus"],"");
        var sign=SymbolRegistry.Notebook(world,starts).First(p=>p.Kind==SymbolKind.Historical);
        game.BeginPersonalCareer(who);
        game.SetPersonalMark(sign.Id,SymbolContext.Notebook,2);
        game.SetSupporterIdentity(law);
        game.KeepPrivateParticulars(true);
        var recorded=world.Career!.LastParticulars!;
        var record=world.Career.Descriptions!.Last().Entry(world.Career);
        Assert.Null(game.HistoryTextFor(record.Id,owner));
        Assert.Equal("symbol/serrandia-01",SymbolRegistry.Citizenship(world,law.Citizenships[0],starts).Official!.Id);
        Assert.Equal("symbol/lorvenne-01",SymbolRegistry.Citizenship(world,law.Citizenships[1],starts).Official!.Id);
        Assert.Null(SymbolRegistry.Citizenship(world,law.Citizenships[2],starts).Country);
        Assert.Null(SymbolRegistry.Citizenship(world,"Catalonia",starts).Country);
        Assert.Null(SymbolRegistry.Citizenship(world,"Spain / Belarus",starts).Official);
        foreach(var plate in SymbolRegistry.Plates.Where(p=>p.Kind!=SymbolKind.Country))
            Assert.Null(SymbolRegistry.Citizenship(world,plate.Name(true),starts).Official);
        SavePriorities(CivicSave(world),"first");
        game.AdvanceTo(new DateOnly(2028,1,1));
        var later=CivicSave(world);
        var old=later.Career!.Descriptions!.Single(d=>d.Entry(later.Career).Id==record.Id);
        Assert.Equal(recorded.Citizenships,old.Particulars!.Citizenships);
        Assert.Equal("symbol/serrandia-01",SymbolRegistry.Citizenship(later,"Серрандия",old.Day).Official!.Id);
        Assert.Equal("symbol/serrandia-02",SymbolRegistry.Citizenship(later,"Serrandia",later.CurrentDate).Official!.Id);
        Assert.Equal(sign,later.Career.PersonalMark(SymbolContext.Notebook,later.CurrentDate));
        Assert.Equal(law.Citizenships,later.Career.Identity!.Citizenships);
        Assert.Equal(law.Ancestries,later.Career.Identity!.Ancestries);
        Assert.Equal(SymbolRegistry.StateFlag,SymbolRegistry.Citizenship(later,"Рэспубліка Беларусь",later.CurrentDate).Official!.Id);
        Assert.Equal(SymbolRegistry.SpanishFlag,SymbolRegistry.Citizenship(later,"Espainia",later.CurrentDate).Official!.Id);
        SavePriorities(later,"later");
    }
}
