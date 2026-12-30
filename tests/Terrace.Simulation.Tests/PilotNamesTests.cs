using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public class PilotNamesTests
{
    [Fact]
    public void Search_recognizes_both_spellings_without_rewriting_the_pilot_or_its_history()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var before = world.History.ToArray();
        var person = world.Characters.Values.Single(c => c.Name == "Aida Karimova");
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var club = world.Clubs[group.ClubId];
        var name = PilotNames.Of(person);
        Assert.True(name.Matches("каримОВа"));
        Assert.True(name.Matches("KARIM"));
        Assert.Equal("Аида Каримова", name.In(true));
        Assert.Equal("Aida Karimova", name.In(false));
        Assert.Equal("Северная трибуна", PilotNames.Of(group).In(true));
        Assert.Equal("Красные звёзды", PilotNames.Of(club).In(true));
        Assert.Equal("Северный берег", PilotNames.Ground(club.HomeVenueId, club.Ground!).In(true));
        Assert.Equal(4, world.Clubs.Values.Count(c => PilotNames.Of(c).Russian != null));
        Assert.Equal(11, world.Characters.Values.Count(c => PilotNames.Of(c).Russian != null));
        Assert.Equal("Aida Karimova", world.Characters[person.Id].Name);
        Assert.Equal("North Stand Collective", world.Organizations[group.Id].Name);
        Assert.Equal(before, world.History.ToArray());
    }

    [Fact]
    public void A_homonym_rename_or_unidentified_ground_keeps_the_owners_spelling()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var person = world.Characters.Values.Single(c => c.Name == "Mikhail Orlov");
        var renamed = person with { Name = "Teodor Jović" };
        Assert.Equal("Teodor Jović", PilotNames.Of(renamed).In(true));
        Assert.False(PilotNames.Of(renamed).Matches("Орлов"));
        Assert.Equal(person.Name, PilotNames.Of(person with { Id = new CharacterId(Guid.Empty) }).In(true));
        Assert.Equal("North Bank Ground", PilotNames.Ground(null, "North Bank Ground").In(true));
        var club = world.Clubs[person.ClubAffinity];
        Assert.Equal("New Park", PilotNames.Ground(club.HomeVenueId, "New Park").In(true));
        Assert.Equal("Мой клуб", PilotNames.Of(club with { Name = "Мой клуб" }).In(false));
    }
}
