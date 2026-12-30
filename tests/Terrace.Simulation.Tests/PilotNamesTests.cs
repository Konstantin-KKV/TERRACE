using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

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
    public void Competition_labels_require_both_the_pilot_identifier_and_original_title()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var year = world.Seasons.Single(s => s.CompetitionId == CampaignFactory.PilotLeagueId);
        Assert.Equal("Пилотная лига", PilotNames.Competition(year).In(true));
        Assert.Equal("Pilot League", PilotNames.Competition(year).In(false));
        Assert.True(PilotNames.Competition(year).Matches("PILOT"));
        Assert.Null(PilotNames.Competition(year with { CompetitionId = new CompetitionId(Guid.NewGuid()) }).Russian);
        Assert.Null(PilotNames.Competition(year with { CompetitionName = "Liga del Sol" }).Russian);
        Assert.Equal("Pilot League 2026", year.DisplayName);
    }

    [Fact]
    public void Domestic_intake_has_both_forms_only_for_the_reserved_cohorts()
    {
        var seen = new HashSet<string>();
        var forms = new HashSet<string>();
        var sample = CampaignFactory.CreateNewCampaign().Characters.Values.First() with
        {
            Provenance = DataProvenance.Simulated, Id = SupporterIntake.CharacterIdFor(2076, 8)
        };
        for (var i = 0; i < SupporterIntake.NameCombinations; i++)
        {
            var name = SupporterIntake.NameFor((uint)i, seen);
            Assert.True(seen.Add(name));
            var spelling = PilotNames.Of(sample with { Name = name });
            Assert.True(forms.Add(Assert.IsType<string>(spelling.Russian)));
            Assert.Equal(name, spelling.In(false));
            Assert.True(spelling.Matches(name));
            Assert.True(spelling.Matches(spelling.In(true)));
        }
        Assert.Contains("Лидия Зайцева", forms);
        Assert.Contains("Ярослав Крылов", forms);
        var homonym = sample with { Name = "Yaroslav Krylov" };
        foreach (var slot in new[] { 9, 12, 16, 100001 })
            Assert.Null(PilotNames.Of(homonym with { Id = SupporterIntake.CharacterIdFor(2076, slot) }).Russian);
        Assert.Null(PilotNames.Of(homonym with { Provenance = DataProvenance.Fictional }).Russian);
        Assert.Null(PilotNames.Of(homonym with { Name = "Custom name" }).Russian);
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
