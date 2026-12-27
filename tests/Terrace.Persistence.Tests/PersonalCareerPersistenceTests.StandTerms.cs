using Terrace.Application;
using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void StandTerms_cover_each_interview_crew_with_localized_choices_and_voluntary_accounts()
    {
        Assert.Equal(14,StandTerms.All.Count());
        Assert.Empty(NeighbourhoodVoices.OfferedTerms("unknown",false));
        Assert.Empty(NeighbourhoodVoices.OfferedTerms(null,true));
        Assert.Equal(new[]{"Català","Euskara","Castellano","Aranés"},NeighbourhoodVoices.IbaiLanguages);
        Assert.Equal(new[]{"Bosanski","Srpski","Hrvatski"},NeighbourhoodVoices.OfferedTerms(CircuitStarts.Bosnia,true));
        var total=0;
        var editions=new HashSet<OralEdition>();
        foreach(var terms in StandTerms.All)
        {
            var w=CircuitStarts.CreateCountry(terms.Circuit,99,null);
            Assert.True(NeighbourhoodVoices.Available(w));
            Assert.All(terms.Cultures,c=>Assert.NotEqual(c,StandTerms.Label(c,true)));
            Assert.NotEmpty(terms.Languages);
            var active=w.Organizations.Keys.Where(g=>NeighbourhoodVoices.Subject(w,g)!=null).ToArray();
            Assert.NotEmpty(active);
            total+=active.Length;
            foreach(var group in active)
            {
                var place=NeighbourhoodVoices.Subject(w,group)!;
                Assert.Equal(terms.Circuit,w.RegisterFor(place.Club)?.Key);
                if(place.LocalEdition is {} edition) editions.Add(edition);
                var voices=w.Organizations[group].Members.Keys.Select(id=>NeighbourhoodVoices.Public(w,id))
                    .OfType<NeighbourhoodVoice>().ToArray();
                Assert.True(voices.Length>=2);
                Assert.All(voices,v=>Assert.All(v.PublicCultures,c=>Assert.Contains(c,terms.Cultures)));
            }
        }
        Assert.Equal(40,total);
        Assert.True(editions.SetEquals(Enum.GetValues<OralEdition>().Where(OralLeaf.Local)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandTerms_find_the_same_Belgrade_table_from_either_opening_after_reload(bool germany)
    {
        var table=EditorialRegister.Group(105);
        var german=CircuitStarts.CountryOptions(CircuitStarts.Germany).First().Group;
        var world=CircuitStarts.CreateLinked(99,germany?german:table);
        foreach(var w in new[]{world,CivicSave(world)})
        {
            Assert.Equal(germany?CircuitStarts.Germany:CircuitStarts.Serbia,w.ActiveCircuit?.Key);
            Assert.Equal(!germany,NeighbourhoodVoices.Available(w));
            Assert.Null(NeighbourhoodVoices.Subject(w,german));
            Assert.Equal("The handwriting on the tram",NeighbourhoodVoices.Subject(w,table)?.Title);
            Assert.Contains(w.Organizations[table].Members.Keys,
                id=>NeighbourhoodVoices.Public(w,id)?.PublicCultures.Contains("Belgrade")==true);
        }
    }
}
