using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static byte[] SheetBook(int version)
    {
        using var stream=typeof(RegionalCutSheets).Assembly.GetManifestResourceStream(
            $"Terrace.Core.Content.cut-sheets-v{version}.json")!;
        using var bytes=new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    [Fact]
    public void CutSheet_upgrade_retains_both_legacy_sources_and_refuses_ambiguous_editions()
    {
        var before=SheetBook(1);
        var supplement=SheetBook(2);
        var book=RegionalCutSheets.Upgrade(before,supplement);
        Assert.Equal("cut-barge-v1",book.ForCircuit(CircuitStarts.Germany));
        Assert.Null(book.ForCircuit(null));
        Assert.Null(book.ForCircuit("terrace-circuits"));
        Assert.False(StandPrintTemplates.IsTemplate("cut-barge-v2"));
        Assert.True(StandPrintTemplates.IsTemplate(StandPrintTemplates.Station));
        Assert.True(StandPrintTemplates.IsTemplate(StandPrintTemplates.Floodlights));
        byte[] Change(Action<JsonNode> edit)
        {
            var j=JsonNode.Parse(supplement)!;
            edit(j);
            return Encoding.UTF8.GetBytes(j.ToJsonString());
        }
        void Bad(Action<JsonNode> edit)=>Assert.Throws<InvalidDataException>(
            ()=>RegionalCutSheets.Upgrade(before,Change(edit)));
        Bad(x=>x["schema"]=3);
        Bad(x=>x["from"]=0);
        Bad(x=>x["retain"]![0]="station-v2");
        Bad(x=>x["retain"]!.AsArray().RemoveAt(1));
        Bad(x=>x["editions"]![0]!["id"]="station-v1");
        Bad(x=>x["editions"]![0]!["id"]="cut-platform-clock-v1");
        Bad(x=>x["editions"]![0]!["circuit"]="terrace-danube");
        Bad(x=>x["editions"]![0]!["circuit"]="absent-pack");
        Bad(x=>x["editions"]![1]!["ink"]="1");
        Bad(x=>x["editions"]![0]!["ru"]=null);
        Bad(x=>x["editions"]![1]!["cuts"]![0]!["box"]![2]=13);
        Bad(x=>x["editions"]![0]!["cuts"]![0]!["stock"]="HeavyFabric");
        Bad(x=>x["editions"]![0]!["cuts"]![0]!["form"]="Code");
        Bad(x=>x["editions"]![0]!["script"]="unknown");
        Bad(x=>x["editions"]![1]=null);
        Assert.Throws<InvalidDataException>(()=>RegionalCutSheets.Upgrade(before,
            Encoding.UTF8.GetBytes("{\"schema\":2,\"schema\":2}")));
        Assert.Throws<InvalidDataException>(()=>RegionalCutSheets.Upgrade(supplement,before));
    }

    [Fact]
    public void CutSheet_each_local_drawing_is_distinct_editable_priced_and_persistent()
    {
        var library=RegionalCutSheets.Installed;
        var patterns=new HashSet<string>();
        var fees=new HashSet<decimal>();
        foreach(var name in "rhine danube firth lough berezina neretva ibai drini lana mesaoria turna vatra filigrana carmel varzea zellij".Split(' '))
        {
            var key="terrace-"+name;
            var w=CircuitStarts.CreateCountry(key,99,null);
            var team=w.SelectedOrganizationId!.Value;
            var sim=CampaignSimulator.ForLivePilot(w);
            var id=library.ForCircuit(w.RegisterFor(w.Organizations[team].ClubId)!.Key)!;
            Assert.True(StandPrintTemplates.IsTemplate(id),key);
            Assert.NotEqual(StandPrintTemplates.Title(id,true),StandPrintTemplates.Title(id,false));
            foreach(var sector in StandDesignCatalog.PilotSectors)
            foreach(var ink in Enum.GetValues<DesignColour>())
            foreach(var ru in new[]{true,false})
            {
                DesignElement[] Copy()=>StandPrintTemplates.Create(id,sector.Rows,sector.Columns,ink,ru);
                var a=Copy();
                var b=Copy();
                Assert.True(StandDesignGeometry.SameArtwork(a,b));
                Assert.Empty(a.Select(x=>x.LayerId).Intersect(b.Select(x=>x.LayerId)));
                Assert.All(a,x=>Assert.Contains(x.Material,StandDesignCatalog.MaterialsFor(x.Kind)));
                Assert.Equal(library.Count(id),a.Length);
                var visible=StandDesignGeometry.Compose(sector.Rows,sector.Columns,a);
                Assert.True(a.Length==visible.Cast<int>().Where(i=>i>=0).Distinct().Count(),id);
                var estimate=sim.EstimateStandDesign(team,sector.Id,a);
                Assert.True(estimate.IsValid,id+" "+string.Join(" ",estimate.Problems));
            }
            var layers=StandPrintTemplates.Create(id,4,12,library.Ink(id),false);
            var quote=sim.EstimateStandDesign(team,StandSurface.LowerId,layers);
            Assert.True(patterns.Add(string.Join("/",quote.Pattern)),key);
            var prior=w.Organizations[team].Cash;
            var design=sim.SaveStandDesign(team,null,library.Title(id,false),StandSurface.LowerId,layers);
            var reloaded=ReopenMotion(w);
            Assert.Equal(layers,Assert.Single(reloaded.StandDesigns,d=>d.Id==design.Id).Latest.Layers);
            Assert.Equal(prior,reloaded.Organizations[team].Cash);
            fees.Add(quote.Budget);
            Console.WriteLine($"CUT {name} {id} {quote.Budget} {quote.MinimumParticipants} {quote.PreparationDays} {string.Join("/",quote.Pattern)}");
        }
        Assert.True(fees.Count>=8);
    }

    [Theory]
    [InlineData(CircuitStarts.Germany)]
    [InlineData(CircuitStarts.Serbia)]
    public void CutSheet_handover_does_not_change_paid_revision_or_sister_register(string key)
    {
        var stand=CircuitStarts.CountryOptions(key).Single(x=>x.GroupName==
            (key==CircuitStarts.Germany?"Der Papierkahn":"Rani voz"));
        var w=CircuitStarts.CreateLinked(99,stand.Group);
        var sim=CampaignSimulator.ForLivePilot(w);
        var library=RegionalCutSheets.Installed;
        var id=library.ForCircuit(key)!;
        var layers=StandPrintTemplates.Create(id,4,12,library.Ink(id),true);
        var drawing=sim.SaveStandDesign(stand.Group,null,library.Title(id,true),StandSurface.LowerId,layers);
        var home=sim.UpcomingMatchdays(stand.Group).First(f=>f.HomeClubId==stand.Club.Id);
        var price=sim.EstimateStandDesign(drawing.Id);
        var cash=w.Organizations[stand.Group].Cash;
        var paid=sim.ConfirmChoreography(stand.Group,home.Id,StandDesignCatalog.LayoutIdFor(drawing.Id,1));
        Assert.Equal(price.Budget,paid.Cost);
        Assert.Equal(cash-paid.Cost,w.Organizations[stand.Group].Cash);
        layers[^1]=layers[^1] with {Hidden=true};
        sim.SaveStandDesign(stand.Group,drawing.Id,drawing.Name,StandSurface.LowerId,layers);
        var again=ReopenMotion(w);
        CampaignSimulator.ForLivePilot(again).AdvanceTo(home.Date);
        var read=ReopenMotion(again);
        var order=Assert.Single(read.Choreographies,c=>c.Id==paid.Id);
        Assert.Equal(1,order.Design!.Revision);
        Assert.NotEqual(ChoreographyResult.NotDisplayed,order.Outcome!.Result);
        Assert.True(order.Outcome.Participants>0);
        var saved=read.StandDesigns.Single(d=>d.Id==drawing.Id);
        Assert.True(saved.Latest.Layers[^1].Hidden);
        Assert.False(saved.Revisions.First().Layers[^1].Hidden);
        Assert.Equal(w.LinkedCircuit,read.LinkedCircuit);
        Console.WriteLine($"DISPLAY {key} {home.Date:yyyy-MM-dd} {paid.Cost} {order.Outcome.Result} {order.Outcome.Participants}");
    }
}
