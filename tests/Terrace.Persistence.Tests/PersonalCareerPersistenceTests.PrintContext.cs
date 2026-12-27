using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void PrintContext_each_opening_table_has_cited_history_separate_from_private_speakers()
    {
        var count=0;
        var fictional=0;
        foreach(var row in StandTerms.All)
        {
            var w=CircuitStarts.CreateCountry(row.Circuit,99,null);
            foreach(var group in w.Organizations.Keys)
            {
                var place=NeighbourhoodVoices.Subject(w,group);
                var note=NeighbourhoodVoices.Context(w,group);
                if(place==null)
                {
                    Assert.Null(note);
                    continue;
                }
                Assert.NotNull(note);
                Assert.NotEmpty(note.Sources);
                Assert.All(note.Sources,s=>Assert.Equal("https",new Uri(s.Url).Scheme));
                Assert.Equal(note.FictionEn==null,note.FictionRu==null);
                Assert.DoesNotContain(place.Question,note.En);
                Assert.DoesNotContain(place.QuestionRu,note.Ru);
                Assert.Equal(group==EditorialRegister.Group(507) || group==EditorialRegister.Group(508),note.Retrospective);
                if(note.FictionEn!=null)
                {
                    Assert.DoesNotContain(note.FictionEn,note.En);
                    Assert.DoesNotContain(note.FictionRu!,note.Ru);
                    fictional++;
                }
                count++;
            }
        }
        Assert.Equal(40,count);
        Assert.Equal(20,fictional);
    }

    [Theory]
    [InlineData(CircuitStarts.Spain,507,"1976","2026-10-30","Athletic Club")]
    [InlineData(CircuitStarts.NorthernIreland,701,"1949",null,"Belfast Celtic Society")]
    [InlineData(CircuitStarts.Brazil,1503,"2016","2016-07","Globo Esporte")]
    [InlineData(CircuitStarts.Italy,1321,"2013","2013","M. Doidge")]
    [InlineData(CircuitStarts.Morocco,1601,"2019","2024-02-12","Cahiers de littérature orale")]
    public void PrintContext_preserves_precision_and_history_after_a_season_and_reload(
        string key,int slot,string reference,string? published,string outlet)
    {
        var g=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(key,99,g);
        var note=Assert.IsType<PrintContext>(NeighbourhoodVoices.Context(w,g));
        Assert.Contains(reference,note.En);
        Assert.Contains(reference,note.Ru);
        Assert.Equal(published,note.Sources.First().Published);
        Assert.Equal(outlet,note.Sources.First().Outlet);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2027,7,2));
        var after=CivicSave(w);
        Assert.Equal(note,NeighbourhoodVoices.Context(after,g));
        Assert.DoesNotContain(after.History,e=>e.Description.Contains(note.Sources[0].Url));
    }
}
