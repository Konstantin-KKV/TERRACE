using Terrace.Application;
using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed class RegionalEditionTests
{
    [Theory]
    [InlineData(CircuitStarts.Serbia)]
    [InlineData(CircuitStarts.Germany)]
    [InlineData(CircuitStarts.Belarus)]
    [InlineData(CircuitStarts.Bosnia)]
    [InlineData(CircuitStarts.Spain)]
    [InlineData(CircuitStarts.Scotland)]
    [InlineData(CircuitStarts.NorthernIreland)]
    [InlineData(CircuitStarts.Kosovo)]
    [InlineData(CircuitStarts.Albania)]
    [InlineData(CircuitStarts.Cyprus)]
    [InlineData(CircuitStarts.Turkiye)]
    [InlineData(CircuitStarts.Ukraine)]
    [InlineData(CircuitStarts.Italy)]
    [InlineData(CircuitStarts.Israel)]
    [InlineData(CircuitStarts.Brazil)]
    [InlineData(CircuitStarts.Morocco)]
    public void Summary_uses_actual_opening_register_and_shortlist(string key)
    {
        var entry=RegionalEdition.Read(key);
        var starts=CircuitStarts.CountryOptions(key);
        Assert.NotEmpty(starts);
        Assert.Equal(key,entry.Key);
        Assert.Equal(starts.Select(s=>s.Club.Id).Distinct().Count(),entry.Clubs);
        Assert.Equal(starts.Select(s=>s.City.Id).Distinct().Count(),entry.Cities);
        Assert.All(starts,s=>
        {
            Assert.Equal(s.Region.CountryRu,entry.CountryRu);
            Assert.InRange(s.FirstMatch,entry.FirstRound,entry.LastRound);
            Assert.Contains(s.Division, new[]{entry.Top,entry.Feeder});
        });
        Assert.Equal(starts.Min(s=>s.FirstMatch),entry.FirstRound);
        Assert.True(entry.FirstRound<entry.LastRound);
    }

    [Theory]
    [InlineData("terrace-circuits")]
    [InlineData("Portugal")]
    [InlineData("Liverpool FC")]
    [InlineData("terrace-linked")]
    public void Other_identifiers_cannot_resolve_to_a_local_league(string name) =>
        Assert.Throws<InvalidDataException>(()=>RegionalEdition.Read(name));
}
