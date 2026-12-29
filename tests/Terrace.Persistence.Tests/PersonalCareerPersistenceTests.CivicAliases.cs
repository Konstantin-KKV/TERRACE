using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState EarlierPapers()
    {
        var group = RegionalCircuitCampaign.CustomsHouseStand;
        var world = CircuitStarts.Create(99, false, group);
        var game = CampaignSimulator.ForLivePilot(world);
        var actor = world.Organizations[group].Members.Keys.First();
        game.BeginPersonalCareer(actor);
        game.SetPersonalMark(SymbolRegistry.Notebook(world, world.CurrentDate).First(p => p.Kind == SymbolKind.Historical).Id,
            SymbolContext.Notebook, 2);
        game.SetSupporterIdentity(new(["Serrandia", "Серрандия", "Spain", "Old quay"], ["Northern coast"], ["Spanish"], ""));
        game.KeepPrivateParticulars(true);
        game.SetBookVisibility(new([], []) { Citizenships = ["Spain"] });
        game.AdvanceTo(new DateOnly(2028, 1, 1));
        return CivicSave(world);
    }

    [Fact]
    public void CivicAliases_keep_private_words_and_do_not_extend_an_earlier_permission_to_a_translation()
    {
        var world = EarlierPapers();
        var game = CampaignSimulator.ForLivePilot(world);
        var career = world.Career!;
        var first = career.Descriptions!.Last(d => d.Particulars != null);
        var actor = career.CharacterId;
        var mark = career.PersonalMark(SymbolContext.Notebook, world.CurrentDate);
        Assert.Equal(["Spain"], game.IntroductionOf(actor).Citizenships);
        SavePriorities(world, "aliases");
        game.SetSupporterIdentity(career.Identity! with
            { Citizenships = ["Серрандия", "España", "Belarus", "Old quay"] });
        var later = CivicSave(world);
        var again = CampaignSimulator.ForLivePilot(later);
        Assert.Empty(again.IntroductionOf(actor).Citizenships);
        var second = later.Career!.Descriptions!.Last(d => d.Particulars != null);
        Assert.Equal(new DateOnly(2028, 1, 1), second.Day);
        Assert.Equal(["Serrandia", "Серрандия", "Spain", "Old quay"], first.Particulars!.Citizenships);
        Assert.Equal(["Серрандия", "España", "Belarus", "Old quay"], second.Particulars!.Citizenships);
        Assert.Equal(first.Particulars.Ancestries, second.Particulars.Ancestries);
        Assert.Equal(mark, later.Career.PersonalMark(SymbolContext.Notebook, later.CurrentDate));
        foreach (var leaf in new[]{ first, second })
            Assert.Null(again.HistoryTextFor(leaf.Entry(later.Career).Id, RegionalCircuitCampaign.CustomsHouseStand));
        var changes = again.EarlierCitizenships(second)!;
        Assert.Equal(first.Entry(later.Career).Id, changes.Previous);
        Assert.Equal(first.Day, changes.Filed);
        Assert.Equal(["Belarus"], changes.Added);
        Assert.Empty(changes.Removed);
        Assert.Contains(("Spain", "España"), changes.Spelling);
        Assert.Contains(("Serrandia / Серрандия", "Серрандия"), changes.Spelling);
        Assert.Equal(2, changes.Spelling.Count);
        SavePriorities(later, "amended");
    }

    [Fact]
    public void CivicAliases_compare_only_two_consecutive_consented_leaves_even_on_the_same_day()
    {
        var world = EarlierPapers();
        var sim = CampaignSimulator.ForLivePilot(world);
        var career = world.Career!;
        void Words(params string[] labels) =>
            sim.SetSupporterIdentity(career.Identity! with { Citizenships = labels });
        SelfRecord Latest() => career.Descriptions!.Last(x => x.Particulars != null);
        var origin = Latest();
        Assert.Null(sim.EarlierCitizenships(origin));
        Words("Old quay", "Spain", "Серрандия", "Serrandia");
        var reorder = sim.EarlierCitizenships(Latest())!;
        Assert.Empty(reorder.Added);
        Assert.Empty(reorder.Removed);
        Assert.Empty(reorder.Spelling);
        Words("Spain", "Серрандия", "Old Quay", "New quay");
        var known = Latest();
        Words("España", "new quay");
        var change = sim.EarlierCitizenships(Latest())!;
        Assert.Equal(known.Entry(career).Id, change.Previous);
        Assert.Equal(world.CurrentDate, change.Filed);
        Assert.Equal(["Серрандия", "Old Quay"], change.Removed);
        Assert.Empty(change.Added);
        Assert.Contains(("New quay", "new quay"), change.Spelling);
        Assert.Null(sim.EarlierCitizenships(Latest() with { Day = origin.Day }));
        sim.SetPersonalMode(false);
        Assert.Null(sim.EarlierCitizenships(Latest()));
        sim.SetPersonalMode(true);
        sim.KeepPrivateParticulars(false);
        Assert.Null(sim.EarlierCitizenships(Latest()));
        Words("Not for the record");
        Words("Belarus");
        sim.KeepPrivateParticulars(true);
        var restored = CivicSave(world);
        Assert.Null(CampaignSimulator.ForLivePilot(restored).EarlierCitizenships(restored.Career!.Descriptions!.Last()));
        Assert.DoesNotContain(restored.Career.Descriptions!,
            entry => entry.Particulars?.Citizenships.Contains("Not for the record") == true);
    }
}
