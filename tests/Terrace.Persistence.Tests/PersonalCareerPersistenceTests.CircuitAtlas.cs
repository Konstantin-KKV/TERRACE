using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("terrace-rhine")]
    [InlineData("terrace-danube")]
    [InlineData("terrace-firth")]
    [InlineData("terrace-lough")]
    [InlineData("terrace-berezina")]
    [InlineData("terrace-neretva")]
    [InlineData("terrace-ibai")]
    [InlineData("terrace-drini")]
    [InlineData("terrace-lana")]
    [InlineData("terrace-mesaoria")]
    [InlineData("terrace-turna")]
    [InlineData("terrace-vatra")]
    [InlineData("terrace-filigrana")]
    [InlineData("terrace-carmel")]
    [InlineData("terrace-varzea")]
    [InlineData("terrace-zellij")]
    public void CircuitAtlas_a_city_start_reaches_the_listed_ground_with_its_own_paid_print(string key)
    {
        var entries=CircuitStarts.CountryOptions(key);
        var register=CircuitRegister.For(key);
        var epoch=register.Epoch;
        var active=entries.First(x=>!StandCompact.Charters.TryGetValue(x.Group,out var charter) || charter.Opening().Permits());
        var world=CircuitStarts.CreateCountry(key,99,active.Group);
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal(entries.Count,entries.Select(x=>x.Group).Distinct().Count());
        foreach (var e in entries)
        {
            Assert.Equal(e.City.CountryId,e.Country.Id);
            Assert.Equal(e.Region.Country,e.Country.Id.Value);
            Assert.Equal(e.Region.Id,world.RegionFor(e.City.Id)!.Id);
            Assert.Equal(e.Ground.Id,e.Club.HomeVenueId);
            Assert.Equal(e.City.Id,e.Ground.CityId);
            Assert.Equal(e.Ground,world.Venues[e.Ground.Id]);
            Assert.Equal(e.Club.Id,world.Organizations[e.Group].ClubId);
            Assert.Equal(e.Country.Id,world.CountryOf(e.Club.Id)!.Id);
            Assert.Equal(key,world.RegisterFor(e.Club.Id)!.Key);
            Assert.Equal(e.Association,register.AssociationOn(e.Club.Id,epoch));
            Assert.Equal(e.Association.Id,e.Region.Association);
            Assert.Equal(e.Association,register.AssociationOn(e.Club.Id,e.FirstMatch));
            foreach (var ru in new[]{true,false})
            {
                string city=ru?e.Region.Cities[e.City.Id.Value]:e.City.Name;
                string place=ru?e.Region.CountryRu:e.Country.Name;
                Assert.False(string.IsNullOrWhiteSpace(city));
                Assert.False(string.IsNullOrWhiteSpace(place));
                Assert.Contains(place,e.Location(ru));
                Assert.Contains(city,e.Location(ru));
                Assert.Contains(e,CircuitStarts.FindStarts(entries,city));
            }
            if (SymbolRegistry.Official(e.Country.Id,epoch) is {} flag)
            {
                Assert.Equal(SymbolKind.Country,flag.Kind);
                Assert.Equal(e.Country.Id,flag.Country);
                Assert.Equal(flag,SymbolRegistry.Resolve(flag.Id));
            }
            if (SymbolRegistry.Union(e.Association.Id,epoch) is {} union)
            {
                Assert.Equal(SymbolKind.Association,union.Kind);
                Assert.Equal(e.Association.Id,union.Subject);
                Assert.Equal(union,SymbolRegistry.Resolve(union.Id));
            }
            var matches=sim.UpcomingMatchdays(e.Group);
            Assert.NotEmpty(matches);
            Assert.Equal(e.FirstMatch,matches.First().Date);
            var fixture=matches.First(x=>x.HomeClubId==e.Club.Id);
            Assert.Equal(e.Ground.Id,world.GroundIdOf(fixture));
            Assert.Equal(e.Association,sim.ReadStand(e.Group)!.Association);
        }
        var id=active.Group;
        var home=sim.UpcomingMatchdays(id).First(f=>f.HomeClubId==active.Club.Id);
        var sheets=RegionalCutSheets.Installed;
        var sheet=sheets.ForCircuit(key)!;
        var cuts=StandPrintTemplates.Create(sheet,4,12,sheets.Ink(sheet),false);
        var design=sim.SaveStandDesign(id,null,sheets.Title(sheet,false),StandSurface.LowerId,cuts);
        var quote=sim.EstimateStandDesign(design.Id);
        var cash=world.Organizations[id].Cash;
        var order=sim.ConfirmChoreography(id,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        Assert.Equal(quote.Budget,order.Cost);
        Assert.Equal(cash-quote.Budget,world.Organizations[id].Cash);
        var later=ReopenMotion(world);
        var book=CampaignSimulator.ForLivePilot(later);
        book.AdvanceTo(home.Date);
        var read=ReopenMotion(later);
        var proof=Assert.Single(read.Choreographies,item=>item.Id==order.Id);
        Assert.Equal(order.TransactionId,proof.TransactionId);
        Assert.Equal(1,proof.Design!.Revision);
        Assert.Equal(home.Id,proof.FixtureId);
        Assert.Equal(active.Ground.Id,read.GroundIdOf(read.Fixtures.Single(f=>f.Id==home.Id)));
        Assert.Equal(world.CircuitOrigin,read.CircuitOrigin);
        Assert.NotNull(proof.Outcome);
        Assert.Equal(home.Date,proof.Outcome.ResolvedOn);
        Assert.NotEmpty(proof.Outcome.OrganizerParticipants);
        Console.WriteLine(FormattableString.Invariant(
            $"ATLAS {key} {entries.Count} {entries.Select(e=>e.City.Id).Distinct().Count()} {home.Date:yyyy-MM-dd} {cash:G29} {order.Cost:G29} {quote.PreparationDays} {proof.Outcome.Participants} {proof.Outcome.Result}"));
    }
}
