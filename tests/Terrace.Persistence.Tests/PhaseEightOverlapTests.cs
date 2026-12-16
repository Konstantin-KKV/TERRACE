using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PhaseEightOverlapTests
{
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
