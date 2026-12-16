using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PhaseEightOverlapTests
{
    [Theory]
    [InlineData("terrace-danube")]
    [InlineData("terrace-rhine")]
    [InlineData("terrace-circuits")]
    public void VisitReceiptKeepsTheFoundingStandAndCountrySchedule(string key)
    {
        var world = key == "terrace-circuits" ? CircuitStarts.Create(101,false,CircuitStarts.Options(false).First().Group)
            : CircuitStarts.CreateCountry(key,101,null);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var visitor = world.Organizations[owner].Members.Keys.Skip(1).First();
        sim.BeginPersonalCareer(visitor);
        if (key == "terrace-circuits")
        {
            // The customs house has no eligible print host. Training is led by its strategist on Saturday.
            var closed = sim.CityCalendar(owner).First();
            Assert.Equal(CityBlock.NoHost,closed.Block);
            var original = world.PersonalBalance(visitor);
            Assert.Throws<InvalidOperationException>(()=>sim.AttendCitySession(closed));
            Assert.Equal(original,world.PersonalBalance(visitor));
            sim.AdvanceTo(new DateOnly(2026,7,4));
        }
        var session = sim.CityCalendar(owner).First();
        Assert.Null(session.Block);
        var visit = sim.AttendCitySession(session);
        var file = Path.Combine(Directory.CreateTempSubdirectory("terrace-city-origin-").FullName, "save.json");
        var store = new JsonCampaignStore();
        store.Save(world,file);
        Assert.Equal(45,(int)JsonNode.Parse(File.ReadAllText(file))!["FormatVersion"]!);
        var copy = store.Load(file);
        Assert.Equal(world.CircuitOrigin,copy.CircuitOrigin);
        Assert.Equal(visit.Receipt,Assert.Single(copy.Career!.CityVisits!).Receipt);
        Assert.Equal(world.PersonalBalance(visitor),copy.PersonalBalance(visitor));
        var resumed = CampaignSimulator.ForLivePilot(copy);
        Assert.Equal(CityBlock.AlreadyVisited,resumed.CityCalendar(owner).First().Block);
        resumed.AdvanceTo(new DateOnly(2027,6,14));
        store.Save(copy,file,compress:true);
        Assert.Equal(visit.Receipt,Assert.Single(store.Load(file).Career!.CityVisits!).Receipt);
    }

    [Theory]
    [InlineData("terrace-rhine", false)]
    [InlineData("terrace-rhine", true)]
    [InlineData("terrace-danube", false)]
    [InlineData("terrace-danube", true)]
    public void NamedArtworkCannotHideMissingBookingOrVisitReceipts(string key, bool npcBookings)
    {
        var world = CircuitStarts.CreateCountry(key,101,null);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = npcBookings ? CampaignSimulator.ForLivePilot(world) : new CampaignSimulator(world);
        var club = world.Organizations[owner].ClubId;
        var layer = new DesignElement(DesignElementKind.Cards,0,0,2,3,DesignColour.White,DesignMaterial.Card)
        {
            LayerId = Guid.Parse("ccc1ec20-31f4-4dee-8149-9441db6a4ff8"), LayerName = "Край / North"
        };
        sim.SaveStandDesign(owner,null,"First edition",StandDesignCatalog.LowerBlock,[layer]);
        var visitor = world.Organizations[owner].Members.Keys.Skip(1).First();
        sim.BeginPersonalCareer(visitor);
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        var fixture = sim.UpcomingPersonalFixtures().First(f=>f.AwayClubId==club);
        if (fixture.Date.DayNumber - world.CurrentDate.DayNumber > PersonalAwayDay.NoticeDays)
            Assert.Empty(sim.PersonalAwayOffers(fixture.Id));
        sim.AdvanceTo(fixture.Date.AddDays(-6));
        Assert.Contains(sim.PersonalAwayOffers(fixture.Id),o=>o.Group==owner && o.Block==null && o.Journey!=null);
        sim.CommitPersonalAwayDay(fixture.Id,AwayDayChoice.WithGroup,owner);
        var file = Path.Combine(Directory.CreateTempSubdirectory("terrace-layer-origin-").FullName, "save.json");
        var store = new JsonCampaignStore();
        store.Save(world,file);
        var raw = File.ReadAllText(file);
        var copy = store.Load(file);
        Assert.Equal(npcBookings ? 51 : 47,(int)JsonNode.Parse(raw)!["FormatVersion"]!);
        Assert.Equal(npcBookings,copy.GuestSectors.Count > 0);
        Assert.Equal(world.CircuitOrigin,copy.CircuitOrigin);
        Assert.Equal(visit.Receipt,Assert.Single(copy.Career!.CityVisits!).Receipt);
        Assert.Equal(fixture.Id,Assert.Single(copy.Career!.AwayDays!).Fixture);
        Assert.Equal(layer.LayerName,copy.StandDesigns.Single().Revisions.Single().Layers.Single().LayerName);
        foreach (var missing in new [] { "AwayDays","CityVisits","CircuitOrigin",npcBookings ? "GuestSectors" : "LayerName" })
        {
            var json = JsonNode.Parse(raw)!;
            if (missing == "LayerName") json["StandDesigns"]![0]!["Revisions"]![0]!["Layers"]![0]!.AsObject().Remove(missing);
            else (missing is "CircuitOrigin" or "GuestSectors" ? json : json["PersonalCareer"]!).AsObject().Remove(missing);
            File.WriteAllText(file,json.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(file));
        }
    }

    [Theory]
    [InlineData(true, 43)]
    [InlineData(false, 42)]
    public void KeepIndependentReceiptsWhenNewerDataIsPresent(bool registered, int format)
    {
        var pilot = CampaignFactory.CreateNewCampaign();
        var group = pilot.SelectedOrganizationId!.Value;
        var world = registered ? CircuitStarts.Create(99, true, CircuitStarts.Options(true).Last().Group) : pilot;
        world.SelectOrganization(group);
        var sim = CampaignSimulator.ForLivePilot(world);
        var author = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        sim.BeginPersonalCareer(author);
        var match = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(match.Id, PersonalTravel.HomeTicket);
        sim.AdvanceTo(match.Date.AddDays(1));
        sim.DraftDispatch(match.Id, PressDesk.InTheEnd, "A different view from the stand.");
        sim.PublishDispatch(match.Id);
        sim.SetPersonalMode(false);
        var transition = sim.FollowClubTransition(group);
        var hearing = transition.AccessReviews!.Single();
        var store = new JsonCampaignStore();
        var path = Path.Combine(Directory.CreateTempSubdirectory("terrace-overlap-").FullName, "save.json");
        store.Save(world, path);
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(format, (int)json["FormatVersion"]!);
        var loaded = store.Load(path);
        Assert.Equal(world.PersonalBalance(author), loaded.PersonalBalance(author));
        Assert.Equal(world.CircuitOrigin, loaded.CircuitOrigin);
        Assert.Equal(hearing.OpenedOn, loaded.ClubTransitions.Single().AccessReviews!.Single().OpenedOn);
        var other = CampaignSimulator.ForLivePilot(loaded);
        sim.AdvanceTo(hearing.DecisionOn);
        other.AdvanceTo(hearing.DecisionOn);
        Assert.NotNull(loaded.ClubTransitions.Single().AccessReviews!.Single().Decision);
        Assert.Single(other.SignedReports());
        store.Save(loaded, path);
        store.Save(world, path + ".control");
        Assert.Equal(File.ReadAllBytes(path + ".control"), File.ReadAllBytes(path));
        json["FormatVersion"] = 41;
        File.WriteAllText(path, json.ToJsonString());
        Assert.Throws<InvalidDataException>(() => store.Load(path));
    }
}
