using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void SymbolRegistry_private_plates_carry_separate_evidence_even_when_a_venue_permits_the_art()
    {
        var owner=RegionalCircuitCampaign.CustomsHouseStand;
        var world=CircuitStarts.Create(99,false,owner);
        var plates=SymbolRegistry.Plates;
        var files=plates.Select(SymbolRegistry.ReviewOf).ToArray();
        Assert.Equal(19,files.Length);
        Assert.Equal(14,files.Count(f=>f.Basis==SymbolBasis.OriginalArt));
        Assert.Contains(files,f=>f.Basis==SymbolBasis.HistoricalReference);
        Assert.Equal(2,files.Count(f=>f.Basis==SymbolBasis.RegionalReference));
        Assert.Equal(2,files.Count(f=>f.Basis==SymbolBasis.CountryReference));
        Assert.Contains(plates,p=>SymbolRegistry.CanPrint(world,owner,p,world.CurrentDate));
        foreach (var plate in plates)
        {
            var record=SymbolRegistry.ReviewOf(plate);
            Assert.Equal(SymbolRights.Pending,record.CreativeRights);
            Assert.Equal(SymbolDistribution.Hold,record.Distribution);
            Assert.True(record.SourceChecked<=record.Recorded);
            Assert.NotEqual(record.Explanation(true),record.Explanation(false));
            Assert.Throws<InvalidDataException>(()=>SymbolRegistry.ReviewOf(plate with {Cut=new string('#',18),Attribution="Unfiled"}));
            Assert.Throws<InvalidDataException>(()=>SymbolRegistry.ReviewOf(plate with {Review=SymbolReview.Hold}));
        }
    }

    [Fact]
    public void SymbolRegistry_keeps_union_geography_and_artwork_separate_at_a_change_of_flag()
    {
        var before = new DateOnly(2027,12,31);
        var after = before.AddDays(1);
        var options = CircuitStarts.Options(true);
        foreach (var town in options)
        {
            var country = SymbolRegistry.Official(town.Country.Id,before)!;
            var association = SymbolRegistry.Union(town.Association.Id,before)!;
            Assert.Equal(SymbolKind.Country,country.Kind);
            Assert.Equal(SymbolKind.Association,association.Kind);
            Assert.Equal(town.Country.Id,association.Country);
            Assert.False(country.Available(SymbolUse.Personal,before));
            Assert.False(association.Available(SymbolUse.Workshop,before));
            Assert.NotEqual(country.Id,association.Id);
        }
        foreach (var plate in SymbolRegistry.Plates)
        {
            Assert.Same(plate,SymbolRegistry.Resolve(plate.Id));
            Assert.Equal(18,plate.Cut.Length);
            Assert.All(plate.Cut,c => Assert.True(c is '#' or '.'));
            Assert.NotEqual(plate.Ink,plate.Paper);
            Assert.NotEqual(plate.En,plate.Ru);
            Assert.NotEqual(plate.Meaning,plate.MeaningRu);
            Assert.Equal(SymbolReview.OriginalInternal,plate.Review);
            Assert.NotEmpty(plate.Attribution);
        }
        Assert.Null(SymbolRegistry.Official(new CountryId(Guid.Empty),before));
        var home = options.Single(s => s.Group == RegionalCircuitCampaign.CustomsHouseStand);
        var old = SymbolRegistry.Official(home.Country.Id,before)!;
        Assert.False(old.Available(SymbolUse.Workshop,before));
        Assert.True(old.Available(SymbolUse.Workshop,after));
        Assert.False(old.Available(SymbolUse.Geography,after));
        Assert.NotEqual(old.Id,SymbolRegistry.Official(home.Country.Id,after)!.Id);
        Assert.Equal("##..###....#######",SymbolRegistry.Resolve(old.Id)!.Cut);
        Assert.Empty(SymbolRegistry.Notebook(CampaignFactory.CreateNewCampaign(99),after));
    }

    [Fact]
    public void SymbolRegistry_explains_official_status_without_implying_a_workshop_permit()
    {
        var owner=RegionalCircuitCampaign.CustomsHouseStand;
        var world=CircuitStarts.Create(99,false,owner);
        var day=world.CurrentDate;
        var country=world.CountryOf(world.Organizations[owner].ClubId)!.Id;
        var atStart=SymbolRegistry.Official(country,day)!;
        var before=SymbolRegistry.Standing(atStart,day,world,owner);
        Assert.True(before.Country);
        Assert.True(before.Archive);
        Assert.False(before.Association || before.Private || before.Creative);
        Assert.False(before.Local);
        Assert.Null(before.ReplacedBy);
        var after=SymbolRegistry.Standing(atStart,atStart.Until!.Value,world,owner);
        Assert.False(after.Country);
        Assert.True(after.Archive && after.Creative && after.Private);
        Assert.True(after.Local);
        Assert.Equal("symbol/serrandia-02",after.ReplacedBy!.Id);
        Assert.Equal(day,world.CurrentDate);
        var quay=SymbolRegistry.Resolve("symbol/quay-01")!;
        var heritage=SymbolRegistry.Standing(quay,day);
        Assert.Null(heritage.Local);
        Assert.False(heritage.Country || heritage.Association);
        Assert.True(heritage.Archive && heritage.Creative);
        var wrongRegion=SymbolRegistry.Standing(SymbolRegistry.Resolve("symbol/inland-01")!,day,world,owner);
        Assert.True(wrongRegion.Creative && wrongRegion.Private);
        Assert.False(wrongRegion.Local);
        var blocked=SymbolRegistry.Standing(quay with { Review=SymbolReview.Hold },day,world,owner);
        Assert.False(blocked.Archive || blocked.Private || blocked.Creative);
        Assert.False(blocked.Local);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SymbolRegistry_ink_collision_leaves_the_paid_plate_intact_and_allows_a_different_recipe(bool twoInks)
    {
        var owner = RegionalCircuitCampaign.CustomsHouseStand;
        var world = CircuitStarts.Create(99,false,owner);
        var sim = CampaignSimulator.ForLivePilot(world);
        var plate = SymbolRegistry.Resolve("symbol/quay-01")!.Layer(Guid.NewGuid());
        var drawing = sim.SaveStandDesign(owner,null,"The landing",StandSurface.LowerId,[plate]);
        var home = world.Organizations[owner].ClubId;
        var match = world.Fixtures.Where(f=>f.HomeClubId==home && f.Date>world.CurrentDate.AddDays(5))
            .OrderBy(f=>f.Date).First();
        var paid = sim.ConfirmChoreography(owner,match.Id,StandDesignCatalog.LayoutIdFor(drawing.Id,1));
        var swatch = new DesignElement(DesignElementKind.Cards,0,0,2,4,DesignColour.White,DesignMaterial.Card)
        {
            LayerId=Guid.NewGuid(),LayerName="Бумага",TransparencyPercent=25,
            SecondaryColour=twoInks ? DesignColour.White : null
        };
        var blue = swatch with { LayerId=Guid.NewGuid(), LayerName="Sea", Colour=DesignColour.Blue, Column=5 };
        sim.SaveStandDesign(owner,null,"Inks",StandSurface.LowerId,[swatch,blue]);
        var restored = CoastsLoad(world);
        var play = CampaignSimulator.ForLivePilot(restored);
        var ink = WorkshopInk.Available(owner,restored.StandDesigns).ToArray();
        var white = Assert.Single(ink,i=>i.Cut==swatch.LayerId);
        var cut = play.GetStandDesign(drawing.Id).Latest.Layers.Single();
        Assert.Equal(plate,cut);
        var debits = restored.Transactions.ToArray();
        var records = restored.History.ToArray();
        Assert.False(white.TryTransfer(cut,out var rejected));
        Assert.Same(cut,rejected);
        Assert.Same(cut,white.Transfer(cut));
        Assert.True(white.TryTransfer(cut with { StencilId="stripes-v1" },out var plain));
        Assert.Equal(DesignColour.White,plain.Colour);
        Assert.Equal(DesignColour.White,plain.SecondaryColour);
        Assert.NotNull(play.StandDesignUnavailableReason(owner,drawing.Id,drawing.Name,StandSurface.LowerId,
            [cut with { Colour=DesignColour.White }]));
        Assert.Equal(records,restored.History);
        Assert.True(Assert.Single(ink,i=>i.Cut==blue.LayerId).TryTransfer(cut,out var changed));
        Assert.Equal(cut with { Colour=DesignColour.Blue,TransparencyPercent=25 },changed);
        play.SaveStandDesign(owner,drawing.Id,drawing.Name,StandSurface.LowerId,[changed]);
        var saved = CoastsLoad(restored);
        var revisions = saved.StandDesigns.Single(d=>d.Id==drawing.Id).Revisions;
        Assert.Equal(new[]{plate,changed},revisions.Select(r=>r.Layers.Single()).ToArray());
        var order = Assert.Single(saved.Choreographies,c=>c.Design?.DesignId==drawing.Id);
        Assert.Equal(1,order.Design!.Revision);
        Assert.Equal(paid.TransactionId,order.TransactionId);
        Assert.Equal(paid.Pattern,order.Pattern);
        Assert.Equal(debits,saved.Transactions);
    }

    [Fact]
    public void SymbolRegistry_replays_a_paid_historic_plate_after_revision_and_change_of_flag()
    {
        var owner = RegionalCircuitCampaign.CustomsHouseStand;
        var world = CircuitStarts.Create(99,false,owner);
        var group = world.Organizations[owner];
        var sim = CampaignSimulator.ForLivePilot(world);
        var available = SymbolRegistry.Plates.Where(p => SymbolRegistry.CanPrint(world,owner,p,world.CurrentDate)).ToList();
        Assert.Equal(4,available.Count);
        var quay = available.Single(p => p.Kind == SymbolKind.Historical);
        var layer = quay.Layer(Guid.NewGuid());
        var pattern = StandDesignGeometry.Pattern(3,6,[layer]);
        Assert.Equal(["RRRRWR","WRWWRW","WRWWRW"],pattern);
        foreach (var blocked in SymbolRegistry.Plates.Except(available))
            Assert.Throws<InvalidOperationException>(() => sim.SaveStandDesign(owner,null,"Not available",StandSurface.LowerId,
                [blocked.Layer(Guid.NewGuid())]));
        var drawing = sim.SaveStandDesign(owner,null,"The landing",StandSurface.LowerId,[layer]);
        var fixture = world.Fixtures.Where(f => f.HomeClubId == group.ClubId && f.Date > world.CurrentDate.AddDays(5))
            .OrderBy(f => f.Date).First();
        sim.ConfirmChoreography(owner,fixture.Id,StandDesignCatalog.LayoutIdFor(drawing.Id,1));
        var original = Assert.Single(world.Choreographies).Pattern;
        var second = available.Single(p => p.Kind == SymbolKind.Organization).Layer(layer.LayerId!.Value);
        sim.SaveStandDesign(owner,drawing.Id,drawing.Name,StandSurface.LowerId,[second]);
        sim.AdvanceTo(new DateOnly(2028,1,1));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(69,json["FormatVersion"]!.GetValue<int>());
            var restored = store.Load(path);
            var display = restored.Choreographies.Single(c => c.Design?.DesignId == drawing.Id);
            var prior=Assert.Single(SymbolRegistry.Sources(restored,owner,quay,display.ConfirmedOn));
            Assert.Equal(display.ConfirmedOn,prior.Paid);
            Assert.Null(prior.Result);
            Assert.Null(prior.Played);
            var proof=Assert.Single(SymbolRegistry.Sources(restored,owner,quay,restored.CurrentDate));
            Assert.Equal(1,proof.Revision);
            Assert.Equal(drawing.Latest.HistoryId,proof.Source);
            Assert.Equal(ChoreographyResult.Complete,proof.Result);
            Assert.Equal(fixture.Date,proof.Played);
            var later=Assert.Single(SymbolRegistry.Sources(restored,owner,SymbolRegistry.Resolve(second.StencilId)!,restored.CurrentDate));
            Assert.Equal(2,later.Revision);
            Assert.Null(later.Paid);
            Assert.Null(later.Result);
            Assert.Empty(SymbolRegistry.Sources(restored,owner,quay,restored.CurrentDate.AddDays(1)));
            Assert.Empty(SymbolRegistry.Sources(restored,new OrganizationId(Guid.Empty),quay,restored.CurrentDate));
            Assert.Equal(ChoreographyResult.Complete,display.Outcome!.Result);
            Assert.Equal(original,display.Pattern);
            var saved = Assert.Single(restored.StandDesigns);
            Assert.Equal(pattern,StandDesignGeometry.Pattern(3,6,saved.Revisions[0].Layers));
            Assert.Equal(quay.Id,saved.Revisions[0].Layers.Single().StencilId);
            Assert.Equal(second.StencilId,saved.Latest.Layers.Single().StencilId);
            var plate = json["StandDesigns"]![0]!["Revisions"]![1]!["Layers"]![0]!;
            foreach (var bad in new[] { "symbol/union-ports-01","symbol/inland-01","symbol/serrandia-01","symbol/missing" })
            {
                plate["StencilId"] = bad;
                File.WriteAllText(path,json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            plate["StencilId"] = second.StencilId;
            json["FormatVersion"] = 65;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void SymbolRegistry_choices_are_optional_private_dated_and_never_a_public_position()
    {
        var owner = RegionalCircuitCampaign.CustomsHouseStand;
        var world = CircuitStarts.Create(99,false,owner);
        var sim = CampaignSimulator.ForLivePilot(world);
        var person = world.Organizations[owner].Members.Keys.First();
        sim.BeginPersonalCareer(person);
        var career = world.Career!;
        var start = world.CurrentDate;
        var marks = SymbolRegistry.Notebook(world,start).ToList();
        var a = marks.First().Id;
        var b = marks.Last().Id;
        Assert.Null(career.SymbolChoices);
        Assert.Null(career.PersonalMark(SymbolContext.Notebook,start));
        var publicCard = sim.IntroductionOf(person);
        sim.SetPersonalMark(a,SymbolContext.Notebook,-2);
        sim.SetPersonalMark(a,SymbolContext.Yearbook,2);
        sim.SetPersonalMark(b,SymbolContext.Yearbook,1);
        Assert.Throws<InvalidOperationException>(() => sim.SetPersonalMark(a,SymbolContext.Yearbook,2));
        Assert.Throws<InvalidOperationException>(() => sim.SetPersonalMark("symbol/unknown",SymbolContext.Yearbook,1));
        Assert.Throws<InvalidOperationException>(() => sim.SetPersonalMark("symbol/serrandia-01",SymbolContext.Yearbook,1));
        Assert.Throws<InvalidOperationException>(() => sim.SetPersonalMark(a,SymbolContext.Yearbook,3));
        sim.AdvanceTo(start.AddDays(1));
        sim.SetPersonalMark(a,SymbolContext.Yearbook,0);
        Assert.Equal(publicCard.Views,sim.IntroductionOf(person).Views);
        Assert.Equal(SelfDescription.Blank,career.CurrentDescription);
        Assert.Equal(4,sim.PersonalHistory(person).Count(h => h.Type == SymbolChoice.Evidence));
        Assert.All(world.History.Where(h => h.Type==SymbolChoice.Evidence),e =>
        {
            Assert.Empty(e.RestrictedTo!);
            Assert.DoesNotContain("symbol/",e.Description);
            Assert.Null(sim.PublishedNewsItem(owner,e.Id));
        });
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var saved = File.ReadAllText(path);
            var after = store.Load(path).Career!;
            Assert.Equal(-2,after.SymbolStrength(a,SymbolContext.Notebook));
            Assert.Null(after.PersonalMark(SymbolContext.Notebook,world.CurrentDate));
            Assert.Equal(a,after.PersonalMark(SymbolContext.Yearbook,start)!.Id);
            Assert.Equal(b,after.PersonalMark(SymbolContext.Yearbook,world.CurrentDate)!.Id);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(saved)!;
                change(root,root["PersonalCareer"]!["SymbolChoices"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"]=65);
            Reject((_,list) => list[0]!["Strength"]=1);
            Reject((_,list) => list[1]!["Plate"]=b);
            Reject((_,list) => list[2]!["Context"]=0);
            Reject((_,list) => list.AsArray().RemoveAt(2));
            Reject((root,_) => root["History"]!.AsArray().First(e =>
                e!["Type"]!.GetValue<string>()==SymbolChoice.Evidence)!["RestrictedTo"]=null);
        });
    }
}
