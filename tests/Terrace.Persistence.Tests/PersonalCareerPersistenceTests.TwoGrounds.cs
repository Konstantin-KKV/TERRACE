using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Circle, CharacterId Contact) TwoGrounds(string team, int seed)
    {
        var (world, sim, _) = QuaySociety(seed, team);
        var me = world.Career!.CharacterId;
        var ownClub = world.PrimaryClub(me);
        var peer = world.Characters.Values.Single(c => c.Name == (team == "Šest Lukova" ? "Ivan Radić" : "Jelena Dukić")).Id;
        var pass = sim.BuySocietyTicket(sim.SocietyCalendar().First());
        sim.AdvanceTo(pass.Day);
        var invited = sim.SectionContacts(pass.Match).Single(x => x.Contact == peer);
        sim.AcceptSectionContact(invited);
        var home = world.Fixtures.Where(f => f.HomeClubId == ownClub).MinBy(f => f.Date)!;
        sim.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        sim.AdvanceTo(home.Date.AddDays(1));
        return (CivicSave(world), invited.Circle, peer);
    }

    [Theory]
    [InlineData("Šest Lukova",99)]
    [InlineData("Crveni Tramvaj",99)]
    public void Two_grounds_after_the_same_Saturday(string team, int seed)
    {
        var (world, group, peer) = TwoGrounds(team, seed);
        Assert.Contains(world.PassportStamps, s => s.CharacterId == peer && s.OrganizationId == group);
        var game = CampaignSimulator.ForLivePilot(world);
        var me = world.Career!.CharacterId;
        var offer = Assert.Single(game.ProgrammeSwaps());
        Assert.Equal(peer, offer.Meeting.Friend);
        Assert.NotEqual(offer.MyEnd.Ground, offer.OtherEnd.Ground);
        Assert.True(world.PassportStamps.Count(s => s.HistoryId == offer.OtherEnd.HistoryId) > 1);
        var count = world.PassportStamps.Count;
        var hours = game.PersonalFreeHours(world.CurrentDate);
        var money = world.PersonalBalance(me);
        var ties = world.Relationships.Single(t => t.From == peer && t.To == me).Trust;
        Assert.Throws<InvalidOperationException>(() => game.SwapProgrammes(offer with { MyEnd = offer.OtherEnd }));
        SavePriorities(world, team == "Šest Lukova" ? "lukova" : "tramway");
        var done = game.SwapProgrammes(offer);
        Assert.Equal(hours - 2, game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(money, world.PersonalBalance(me));
        Assert.Equal(count, world.PassportStamps.Count);
        Assert.Equal(ties + 2, world.Relationships.Single(t => t.From == peer && t.To == me).Trust);
        Assert.Throws<InvalidOperationException>(() => game.SwapProgrammes(offer));
        Assert.Empty(game.PersonalProgressionChoices(group));
        Assert.Empty(world.History.Single(e => e.Id == done.Action).RestrictedTo!);
        Assert.Empty(world.History.Single(e => e.Id == done.Receipt).RestrictedTo!);
        var copy = CivicSave(world);
        Assert.Equal(done, Assert.Single(copy.Career!.CityExchanges!));
        var later = CampaignSimulator.ForLivePilot(copy);
        later.AdvanceTo(copy.CurrentDate.AddDays(1));
        Assert.Empty(later.ProgrammeSwaps());
        later.AdvanceTo(copy.CurrentDate.AddYears(5));
        Assert.Equal(done, Assert.Single(CivicSave(copy).Career!.CityExchanges!));
    }

    [Fact]
    public void Two_grounds_require_the_actual_earlier_meeting_and_a_free_local_week()
    {
        var (world, group, peer) = TwoGrounds("Šest Lukova", 99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var offer = Assert.Single(sim.ProgrammeSwaps());
        var resentful = CivicSave(world);
        var other = CampaignSimulator.ForLivePilot(resentful);
        other.SetRelationship(new(peer, resentful.Career!.CharacterId, -10, 0, true));
        Assert.Empty(other.ProgrammeSwaps());
        Assert.Throws<InvalidOperationException>(() => other.SwapProgrammes(offer));
        sim.AdvanceTo(offer.Meeting.Played.AddDays(8));
        Assert.Empty(sim.ProgrammeSwaps());
        Assert.Throws<InvalidOperationException>(() => sim.SwapProgrammes(offer));
        Assert.Null(CivicSave(world).Career!.CityExchanges);
    }

    [Fact]
    public void Two_grounds_reject_substituted_stamps_introduction_city_and_shared_action()
    {
        var (world, _, _) = TwoGrounds("Šest Lukova", 99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.SwapProgrammes(Assert.Single(sim.ProgrammeSwaps()));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original = File.ReadAllText(path);
            foreach (var change in new[] {"Action", "Stamp", "Intro", "City", "Version", "Remove", "Duplicate"})
            {
                var j = JsonNode.Parse(original)!;
                Assert.Equal(272,j["FormatVersion"]!.GetValue<int>());
                var career = j["PersonalCareer"]!;
                var list = career["CityExchanges"]!.AsArray();
                var row = list[0]!;
                switch (change)
                {
                    case "Action": row["Action"] = career["SectionFriends"]![0]!["Action"]!.DeepClone(); break;
                    case "Stamp": row["Theirs"] = row["Mine"]!.DeepClone(); break;
                    case "Intro": row["Introduction"] = row["Mine"]!.DeepClone(); break;
                    case "City": row["City"] = row["Circle"]!.DeepClone(); break;
                    case "Version": j["FormatVersion"] = 271; break;
                    case "Remove": career["CityExchanges"] = null; break;
                    default: list.Add(row.DeepClone()); break;
                }
                File.WriteAllText(path, j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
