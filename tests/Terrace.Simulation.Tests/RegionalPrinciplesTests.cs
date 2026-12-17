using System.Text.Json;
using Terrace.Application;

namespace Terrace.Simulation.Tests;

public sealed class RegionalPrinciplesTests
{
    [Fact]
    public void Every_installed_group_has_a_localized_charter_in_the_book_and_dossier()
    {
        var assembly=typeof(RegionalCircuitCampaign).Assembly;
        var files=assembly.GetManifestResourceNames().Where(n=>n.StartsWith("Terrace.Content.regional",StringComparison.Ordinal)
            && n.EndsWith("-groups.json",StringComparison.Ordinal)).ToArray();
        Assert.True(files.Length>=11);
        var seen=0;
        foreach(var file in files)
        {
            using var stream=assembly.GetManifestResourceStream(file);
            using var json=JsonDocument.Parse(stream!);
            foreach(var group in json.RootElement.EnumerateArray())
            {
                string term=group.GetProperty("principle").GetString()!;
                var ru=RegionalPrinciples.Render(term,true);
                Assert.Contains(ru,c=>c is >= 'А' and <= 'я');
                Assert.Equal(term,RegionalPrinciples.Render(term,false));
                Assert.Equal(ru,RegionalPrinciples.RenderList(term,true));
                Assert.Equal(ru+", Взаимопомощь",RegionalPrinciples.RenderList(term+", Mutual support",true));
                seen++;
            }
        }
        Assert.True(seen>=181);
    }

    [Fact]
    public void Custom_principles_keep_the_original_sentence_and_punctuation()
    {
        const string custom="Keep the last train affordable, even in June";
        Assert.Equal(custom,RegionalPrinciples.Render(custom,true));
        Assert.Equal(custom,RegionalPrinciples.RenderList(custom,true));
        Assert.Equal("Local participation, Mutual support",
            RegionalPrinciples.RenderList("Local participation, Mutual support",false));
    }
}
