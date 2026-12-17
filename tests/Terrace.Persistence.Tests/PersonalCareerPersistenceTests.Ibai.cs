using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(501,true)]
    [InlineData(507,false)]
    [InlineData(513,true)]
    [InlineData(516,false)]
    public void Ibai_personal_marks_do_not_set_language_politics_citizenship_or_the_workshop(int slot,bool east)
    {
        var group=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Spain,99,group);
        var now=w.CurrentDate;
        var sim=CampaignSimulator.ForLivePilot(w);
        var people=w.Organizations[group].Members.Keys.ToArray();
        var visitor=people[2];
        var state=SymbolRegistry.Official(SymbolRegistry.Spain,now)!;
        Assert.Equal(SymbolRegistry.SpanishFlag,state.Id);
        Assert.Equal(5,SymbolRegistry.Notebook(w,now).Count());
        Assert.DoesNotContain(SymbolRegistry.Notebook(CircuitStarts.Create(99,false,RegionalCircuitCampaign.CustomsHouseStand),now),
            p=>p.Country==SymbolRegistry.Spain);
        foreach(var plate in SymbolRegistry.Plates.Where(p=>p.Country==SymbolRegistry.Spain && p.Kind!=SymbolKind.Cultural))
        {
            Assert.False(SymbolRegistry.CanPrint(w,group,plate,now));
            Assert.Throws<InvalidOperationException>(()=>sim.SaveStandDesign(group,null,"Not printable",StandSurface.LowerId,
                [plate.Layer(Guid.NewGuid())]));
        }
        var motif=Assert.Single(SymbolRegistry.Plates,p=>SymbolRegistry.CanPrint(w,group,p,now));
        Assert.Equal(east?SymbolRegistry.PenyaStub:SymbolRegistry.DerbyEnds,motif.Id);
        sim.SaveStandDesign(group,null,"Print",StandSurface.LowerId,[motif.Layer(Guid.NewGuid())]);
        Assert.Single(SymbolRegistry.Sources(CoastsLoad(w),group,motif,now));
        sim.BeginPersonalCareer(visitor);
        var ties=w.Relationships.ToArray();
        Assert.Null(w.Career!.Identity);
        Assert.Empty(sim.IntroductionOf(visitor).Cultures);
        sim.SetPersonalMark(east?SymbolRegistry.Ikurrina:SymbolRegistry.Senyera,SymbolContext.Notebook,2);
        sim.SetPersonalMark(SymbolRegistry.SpanishFlag,SymbolContext.Yearbook,1);
        Assert.Null(w.Career.Identity);
        Assert.Null(w.Career.PersonalView(CivicTopic.RegionalAutonomy));
        sim.SetSupporterIdentity(new SupporterIdentity([],[],["Català","Euskara","Castellano"],""));
        sim.DescribeSelf(SelfDescription.Blank with {Cultures=["Basque","Catalan"],ShareCultures=true});
        sim.ReflectOn(new(CivicTopic.RegionalAutonomy,-2,Importance.High,Importance.High,Disclosure.Private));
        Assert.DoesNotContain(sim.IntroductionOf(visitor).Views,v=>v.Topic==CivicTopic.RegionalAutonomy);
        Assert.Equal(new[]{"Basque","Catalan"},sim.IntroductionOf(visitor).Cultures);
        sim.ReflectOn(new(CivicTopic.RegionalAutonomy,2,Importance.High,Importance.High,Disclosure.Open));
        Assert.Contains(sim.IntroductionOf(visitor).Views,v=>v.Topic==CivicTopic.RegionalAutonomy && v.Direction==1);
        Assert.Equal(ties,w.Relationships);
        w=CoastsLoad(w);
        Assert.Empty(w.Career!.Identity!.Citizenships);
        Assert.Equal(3,w.Career.Identity.Languages.Count);
        Assert.Equal(2,w.Career.PersonalView(CivicTopic.RegionalAutonomy)!.Value);
        Assert.Equal(east?SymbolRegistry.Ikurrina:SymbolRegistry.Senyera,w.Career.PersonalMark(SymbolContext.Notebook,now)!.Id);
        Assert.Equal(SymbolRegistry.SpanishFlag,w.Career.PersonalMark(SymbolContext.Yearbook,now)!.Id);
        Assert.Equal(motif.Id,Assert.Single(Assert.Single(Assert.Single(w.StandDesigns).Revisions).Layers).StencilId);
        Assert.Empty(w.Choreographies);
    }

    [Fact]
    public void Ibai_both_ends_of_Barcelona_and_the_two_language_placenames_select_real_careers()
    {
        var entries=CircuitStarts.CountryOptions(CircuitStarts.Spain);
        Assert.Equal(15,entries.Select(e=>e.City.Id).Distinct().Count());
        Assert.Equal(16,entries.Select(e=>e.Ground.Id).Distinct().Count());
        Assert.Equal(12,entries.Count(e=>e.Matches==22));
        Assert.Equal(4,entries.Count(e=>e.Matches==6));
        Assert.Equal(2,CircuitStarts.FindStarts(entries,"Барселона").Count);
        Assert.Equal("Penya del Rotlle",Assert.Single(CircuitStarts.FindStarts(entries,"Barcelona Rotlle")).GroupName);
        Assert.Equal("La Corda Llarga",Assert.Single(CircuitStarts.FindStarts(entries,"Барселона Corda")).GroupName);
        Assert.Equal(Assert.Single(CircuitStarts.FindStarts(entries,"Сан-Себастьян")).Group,
            Assert.Single(CircuitStarts.FindStarts(entries,"Donostia")).Group);
        Assert.Equal(Assert.Single(CircuitStarts.FindStarts(entries,"Gasteiz")).City.Id,
            Assert.Single(CircuitStarts.FindStarts(entries,"Vitoria")).City.Id);
        var people=new HashSet<CharacterId>();
        foreach(var entry in entries)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Spain,99,entry.Group);
            Assert.Equal(entry.Group,w.SelectedOrganizationId);
            var team=w.Organizations[entry.Group];
            foreach(var id in team.Members.Keys)
            {
                Assert.True(people.Add(id));
                Assert.Equal(entry.City.Name,w.Characters[id].Locality);
                Assert.Equal(entry.Club.Id,w.Characters[id].ClubAffinity);
                Assert.Equal(DataProvenance.Fictional,w.Characters[id].Provenance);
            }
            var actor=team.Members.Keys.OrderBy(id=>id.Value).Last();
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.BeginPersonalCareer(actor);
            var away=w.Fixtures.First(f=>f.AwayClubId==entry.Club.Id && w.Clubs[f.HomeClubId].City!=entry.City.Name);
            Assert.NotNull(CityJourneyRegistry.ForVisitor(w,entry.Club.Id,away));
            Assert.NotEmpty(sim.PersonalTripOffers(away.Id));
            Assert.Equal(actor,CoastsLoad(w).Career!.CharacterId);
        }
        Assert.Equal(64,people.Count);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(2026)]
    public void Ibai_keeps_a_sunday_calendar_and_the_same_people_when_clubs_change_tier(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Spain,seed,null);
        var origin=w.CircuitOrigin!;
        var calendar=w.Calendars.Single();
        var clubs=w.Organizations.ToDictionary(k=>k.Key,k=>k.Value.ClubId);
        var founders=w.Characters.ToDictionary(k=>k.Key,k=>k.Value.Name);
        for(int year=2026;year<=2029;year++)
        {
            var top=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var lower=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            foreach(var season in new[]{top,lower})
            {
                var ids=season.FixtureIds.ToHashSet();
                var games=w.Fixtures.Where(f=>ids.Contains(f.Id)).ToList();
                var n=season==top?12:4;
                Assert.Equal(n*(n-1),games.Count);
                Assert.Equal(games.Count,games.Select(f=>(f.HomeClubId,f.AwayClubId)).Distinct().Count());
                Assert.Equal(2*(n-1),games.Select(f=>f.Date).Distinct().Count());
                Assert.All(games.GroupBy(f=>f.Date),day=>
                {
                    Assert.Equal(DayOfWeek.Sunday,day.Key.DayOfWeek);
                    Assert.Equal(n,day.SelectMany(f=>new[]{f.HomeClubId,f.AwayClubId}).Distinct().Count());
                });
            }
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,1,1));
            w=CoastsLoad(w);
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,6,14));
            w=CoastsLoad(w);
            Assert.Equal(origin,w.CircuitOrigin);
            var promoted=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var relegated=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            Assert.Equal(2,promoted.Participants.Intersect(lower.Participants).Count());
            Assert.Equal(2,relegated.Participants.Intersect(top.Participants).Count());
            Assert.Equal(year-2025,w.History.Count(h=>h.Type==LeagueCalendar.MoveRecord));
            Assert.All(founders,p=>Assert.Equal(p.Value,w.Characters[p.Key].Name));
            Assert.All(clubs,p=>Assert.Equal(p.Value,w.Organizations[p.Key].ClubId));
        }
    }
}
