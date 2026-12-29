using Terrace.Application;
using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("Sao Paulo")]
    [InlineData("Порту-Алегри")]
    public void Shortlist_random_preview_respects_the_filtered_pair_and_every_undo(string city)
    {
        var all = CircuitStarts.CountryOptions(CircuitStarts.Brazil);
        var filtered = CircuitStarts.FindStarts(all,city);
        var desk = new CircuitShortlist(all,city,filtered.Last().Group);
        var menu = new Random(99);
        Assert.Equal(2,desk.Entries.Count);
        Assert.Equal(1,desk.Position);
        for (int i=0;i<5;i++)
        {
            desk.Suggest(menu);
            Assert.Equal(filtered[i%2].Group,desk.Current!.Group);
        }
        for (int i=0;i<5;i++)
        {
            desk.Undo();
            Assert.Equal(filtered[1-i%2].Group,desk.Current!.Group);
        }
        Assert.False(desk.CanUndo);
        desk.Undo();
        Assert.Equal(filtered.Last().Group,desk.Current!.Group);
    }

    [Fact]
    public void Shortlist_empty_and_single_matches_are_stable_and_manual_selection_starts_a_new_history()
    {
        var all = CircuitStarts.CountryOptions(CircuitStarts.Kosovo);
        var desk = new CircuitShortlist(all,"Gnjilane",null);
        var menu = new Random(2026);
        Assert.Single(desk.Entries);
        Assert.False(desk.CanSuggest);
        desk.Suggest(menu);
        Assert.False(desk.CanUndo);
        var empty = new CircuitShortlist(all,"zzzz",desk.Current!.Group);
        empty.Suggest(menu);
        empty.Undo();
        Assert.Null(empty.Current);
        Assert.False(empty.CanSuggest);
        Assert.Throws<ArgumentOutOfRangeException>(()=>empty.Browse(0));

        var full = new CircuitShortlist(all,"",desk.Current.Group);
        full.Suggest(menu);
        Assert.NotEqual(desk.Current.Group,full.Current!.Group);
        full.Browse((full.Position+1)%full.Entries.Count);
        Assert.False(full.CanUndo);
    }

    [Fact]
    public void Shortlist_preview_and_undo_preserve_identical_campaign_bytes()
    {
        var all = CircuitStarts.CountryOptions(CircuitStarts.Brazil);
        var desk = new CircuitShortlist(all,"",all[1].Group);
        var direct = CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,desk.Current!.Group);
        var menu = new Random(171);
        for (int k=0;k<8;k++) desk.Suggest(menu);
        while (desk.CanUndo) desk.Undo();
        var restored = CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,desk.Current!.Group);
        var store = new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(direct,path);
            var baseline=File.ReadAllBytes(path);
            store.Save(restored,path);
            Assert.Equal(baseline,File.ReadAllBytes(path));
            Assert.Equal(all[1].Group,store.Load(path).SelectedOrganizationId);
        });
    }
}
