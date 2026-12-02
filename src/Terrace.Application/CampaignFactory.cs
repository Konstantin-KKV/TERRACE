using Terrace.Core;

namespace Terrace.Application;

public static class CampaignFactory
{
    public static WorldState CreateNewCampaign()
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 2026);
        var redStars = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000001")), "Red Stars", "Moscow")
        {
            Provenance = DataProvenance.Fictional
        };
        var whiteBorough = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000002")), "White Borough", "Saint Petersburg")
        {
            Provenance = DataProvenance.Fictional
        };
        world.Clubs[redStars.Id] = redStars;
        world.Clubs[whiteBorough.Id] = whiteBorough;

        var northStand = new Organization(
            new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000001")),
            "North Stand Collective", redStars.Id, 1000m, GovernanceKind.Democratic)
        {
            Principles = new() { "Mutual support", "Member accountability" },
            Provenance = DataProvenance.Fictional
        };
        var railwayTerrace = new Organization(
            new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002")),
            "Railway Terrace Group", redStars.Id, 620m, GovernanceKind.CollectiveCouncil)
        {
            Principles = new() { "Independent organization", "Shared responsibility" },
            Provenance = DataProvenance.Fictional
        };
        world.Organizations[northStand.Id] = northStand;
        world.Organizations[railwayTerrace.Id] = railwayTerrace;

        var characters = new[]
        {
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000001")), "Mikhail Orlov", new DateOnly(1998, 4, 12), redStars.Id) { Skills = new() { CharacterSkill.Strategy, CharacterSkill.Mentorship }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000002")), "Aida Karimova", new DateOnly(2001, 9, 3), redStars.Id) { Skills = new() { CharacterSkill.CulturalWork, CharacterSkill.CommunityWork }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000003")), "Pavel Morozov", new DateOnly(1995, 2, 20), redStars.Id) { Skills = new() { CharacterSkill.Logistics, CharacterSkill.Strategy }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")), "Elena Sokolova", new DateOnly(2000, 7, 6), redStars.Id) { Skills = new() { CharacterSkill.CulturalWork, CharacterSkill.CommunityWork }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005")), "Nikita Lebedev", new DateOnly(2003, 11, 28), redStars.Id) { Skills = new() { CharacterSkill.Logistics, CharacterSkill.Finance }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")), "Sofia Volkov", new DateOnly(1999, 5, 17), redStars.Id) { Skills = new() { CharacterSkill.Finance, CharacterSkill.CommunityWork }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")), "Dmitri Fedorov", new DateOnly(2002, 1, 30), redStars.Id) { Skills = new() { CharacterSkill.CulturalWork, CharacterSkill.Mentorship }, Provenance = DataProvenance.Fictional },
            new Character(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000008")), "Irina Belova", new DateOnly(1997, 8, 9), redStars.Id) { Skills = new() { CharacterSkill.Finance, CharacterSkill.Logistics }, Provenance = DataProvenance.Fictional }
        };
        foreach (var character in characters)
            world.Characters[character.Id] = character;

        northStand.Members[characters[0].Id] = MembershipStatus.ActiveMember;
        northStand.Members[characters[1].Id] = MembershipStatus.RegularMember;
        var ledNorthStand = northStand with { LeaderId = characters[0].Id };
        world.Organizations[northStand.Id] = ledNorthStand;
        northStand = ledNorthStand;
        railwayTerrace.Members[characters[2].Id] = MembershipStatus.Organizer;
        railwayTerrace.Members[characters[3].Id] = MembershipStatus.ActiveMember;
        var ledRailwayTerrace = railwayTerrace with { LeaderId = characters[2].Id };
        world.Organizations[railwayTerrace.Id] = ledRailwayTerrace;
        railwayTerrace = ledRailwayTerrace;

        world.Fixtures.Add(new Fixture(
            new FixtureId(Guid.Parse("40000000-0000-0000-0000-000000000001")),
            redStars.Id, whiteBorough.Id, new DateOnly(2026, 7, 10))
        {
            Provenance = DataProvenance.Fictional
        });
        world.Fixtures.Add(new Fixture(
            new FixtureId(Guid.Parse("40000000-0000-0000-0000-000000000002")),
            whiteBorough.Id, redStars.Id, new DateOnly(2026, 7, 24))
        {
            Provenance = DataProvenance.Fictional
        });

        world.SelectOrganization(northStand.Id);
        world.History.Add(new HistoricalEvent(new EventId(world.NextDeterministicGuid()), world.CurrentDate, "CampaignStarted",
            "A new campaign began with fictional pilot organizations, characters, and clubs.",
            new[] { northStand.Id.Value, railwayTerrace.Id.Value })
        {
            Provenance = DataProvenance.Fictional
        });
        return world;
    }
}
