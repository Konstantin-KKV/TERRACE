using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class SupporterRegisterTests
{
    [Fact]
    public void Editorial_retakes_leave_other_campaigns_and_all_original_coordinates_intact()
    {
        var lead = SupporterIntake.CharacterIdFor(2068, 6);
        Assert.Equal(2068, SupporterRegister.IntakeYear(lead));
        Assert.Equal(new SupporterRegister(8, 29), SupporterRegister.Find(lead));
        Assert.Equal(new SupporterRegister(15, 8), SupporterRegister.FilePhoto(lead, CampaignFactory.PilotRandomSeed));
        var unique = new HashSet<SupporterRegister>();
        int replacements = 0;
        for (int year = 2027; year <= 2076; year++)
        for (int slot = 1; slot <= 16; slot++)
        {
            var id = SupporterIntake.CharacterIdFor(year, slot);
            Assert.Equal(year, SupporterRegister.IntakeYear(id));
            var original = SupporterRegister.Find(id);
            var assigned = Assert.IsType<SupporterRegister>(SupporterRegister.FilePhoto(id, CampaignFactory.PilotRandomSeed));
            Assert.True(unique.Add(assigned));
            Assert.Equal(original, SupporterRegister.FilePhoto(id, 99));
            if (assigned == original) continue;
            replacements++;
            Assert.Equal(15, assigned.Sheet);
            Assert.InRange(assigned.Cell, 5, 63);
        }
        Assert.Equal(22, replacements);
        var founder = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000001"));
        Assert.Null(SupporterRegister.IntakeYear(founder));
        Assert.Equal(SupporterRegister.Find(founder), SupporterRegister.FilePhoto(founder, CampaignFactory.PilotRandomSeed));
    }

    [Fact]
    public void Reserved_portraits_are_one_to_one_across_original_and_expanded_cast_and_fifty_intakes()
    {
        var assigned = new HashSet<SupporterRegister>();
        void Verify(CharacterId id)
        {
            var entry = Assert.IsType<SupporterRegister>(SupporterRegister.Find(id));
            Assert.Equal(entry, SupporterRegister.Find(new CharacterId(Guid.Parse(id.Value.ToString()))));
            Assert.InRange(entry.Sheet, 1, 15);
            Assert.InRange(entry.Cell, 0, entry.Sheet == 1 ? 7 : 63);
            Assert.True(assigned.Add(entry), id.ToString());
        }
        foreach (var (group, count) in new[] { (0, 13), (1, 14), (2, 3), (3, 9), (4, 6) })
            for (int n = 1; n <= count; n++)
                Verify(new CharacterId(Guid.Parse($"30000000-0000-{group:x4}-0000-{n:x12}")));
        for (int year = 2027; year <= 2076; year++)
            for (int slot = 1; slot <= 16; slot++)
                Verify(SupporterIntake.CharacterIdFor(year, slot));
        Assert.Equal(845, assigned.Count);
        Assert.Equal(264, assigned.Count(entry => entry.Sheet <= 5));
        Assert.Equal(5, assigned.Count(entry => entry.Sheet == 15));
        Assert.Equal(new SupporterRegister(5,63), SupporterRegister.Find(SupporterIntake.CharacterIdFor(2076,4)));
        Assert.Equal(new SupporterRegister(2,63), SupporterRegister.Find(SupporterIntake.CharacterIdFor(2028,11)));
    }

    [Fact]
    public void Unknown_identifiers_never_wrap_or_borrow_a_portrait()
    {
        Assert.Null(SupporterRegister.Find(SupporterIntake.CharacterIdFor(2077, 1)));
        Assert.Null(SupporterRegister.Find(SupporterIntake.CharacterIdFor(2029, 17)));
        Assert.Null(SupporterRegister.Find(SupporterIntake.CharacterIdFor(2026, 12)));
        Assert.Null(SupporterRegister.Find(new CharacterId(Guid.Parse("31000000-0000-0000-202a-000000000001"))));
        Assert.Null(SupporterRegister.Find(new CharacterId(Guid.Parse("30000000-0000-0000-0000-00000000000e"))));
        Assert.Null(SupporterRegister.Find(new CharacterId(Guid.Parse("30000000-0001-0000-0000-000000000001"))));
    }
}
