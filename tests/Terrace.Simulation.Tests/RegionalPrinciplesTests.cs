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
        Assert.True(files.Length>=18);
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
        Assert.True(seen>=413);
    }

    [Fact]
    public void Founded_branches_translate_the_room_and_the_local_charter_line()
    {
        foreach(var site in BranchPolicy.PilotSites.Append(BranchPolicy.ReadingRoom).Append(BranchPolicy.BerlinDesk))
        {
            var line="Local traditions of "+site.Locality;
            Assert.NotEqual(site.Venue,RegionalPrinciples.MeetingPlace(site.Venue,true));
            Assert.NotEqual(line,RegionalPrinciples.Render(line,true));
            Assert.Equal(line,RegionalPrinciples.Render(line,false));
        }
    }

    [Fact]
    public void City_descriptions_translate_without_renaming_meeting_places()
    {
        var assembly=typeof(RegionalCircuitCampaign).Assembly;
        int translated=0, named=0;
        foreach(var file in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("Terrace.Content.regional",StringComparison.Ordinal)
            && n.EndsWith("-groups.json",StringComparison.Ordinal)))
        {
            using var stream=assembly.GetManifestResourceStream(file);
            using var json=JsonDocument.Parse(stream!);
            foreach(var group in json.RootElement.EnumerateArray())
            {
                string seat=group.GetProperty("seat").GetString()!;
                var ru=RegionalPrinciples.MeetingPlace(seat,true);
                Assert.Equal(seat,RegionalPrinciples.MeetingPlace(seat,false));
                if(char.IsLower(seat[0]))
                {
                    Assert.Contains(ru,c=>c is >= 'А' and <= 'я');
                    translated++;
                }
                else
                {
                    Assert.Equal(seat,ru);
                    named++;
                }
            }
        }
        Assert.True(translated>=323 && named>=90);
        const string custom="the last stop kiosk, downstairs";
        Assert.Equal(custom,RegionalPrinciples.MeetingPlace(custom,true));
        Assert.Equal("Киоск на конечной",RegionalPrinciples.MeetingPlace("the last stop kiosk",true));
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
