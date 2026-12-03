using Terrace.Core;

namespace Terrace.Application;

public static class CampaignFactory
{
    public static readonly CompetitionId PilotLeagueId = new(Guid.Parse("50000000-0000-0000-0000-000000000001"));
    public static readonly SeasonId PilotSeasonId = new(Guid.Parse("51000000-0000-0000-0000-000000000001"));
    public static readonly DateOnly PilotFirstRoundDate = new(2026, 7, 10);
    public const int PilotDaysBetweenRounds = 14;

    /// <summary>
    /// Fictional pilot league: a four-club paired-leg double round robin. The circle-method pairings of a single round robin are
    /// taken in order (A-B, C-D | A-C, B-D | A-D, B-C); each pairing's first leg is hosted by the first club and its return leg
    /// follows in the next round. That gives six fortnightly rounds (10 July to 18 September 2026), two fixtures per round, every
    /// club playing once per round, three times at home and three away, and every ordered pairing exactly once.
    /// Fixture IDs are 40000000-0000-0000-0000-0000000000NN, numbered by pairing then leg, so the original pilot fixtures
    /// (01: Red Stars v White Borough on 10 July; 02: the return on 24 July) keep their IDs, dates, and scores.
    /// </summary>
    private static void AddPilotLeagueSeason(WorldState world, IReadOnlyList<ClubId> clubs)
    {
        var (a, b, c, d) = (clubs[0], clubs[1], clubs[2], clubs[3]);
        var pairings = new[] { (a, b), (c, d), (a, c), (b, d), (a, d), (b, c) };
        var fixtureIds = new List<FixtureId>();
        for (var index = 0; index < pairings.Length; index++)
        {
            var (host, visitor) = pairings[index];
            var firstLegRound = index / 2 * 2;
            AddFixture(2 * index + 1, host, visitor, firstLegRound);
            AddFixture(2 * index + 2, visitor, host, firstLegRound + 1);
        }

        world.AddSeason(new LeagueSeason(PilotSeasonId, PilotLeagueId, "Pilot League", "2026", clubs.ToList(), fixtureIds)
        {
            Provenance = DataProvenance.Fictional
        });

        void AddFixture(int number, ClubId home, ClubId away, int round)
        {
            var id = new FixtureId(Guid.Parse($"40000000-0000-0000-0000-{number:x12}"));
            world.Fixtures.Add(new Fixture(id, home, away, PilotFirstRoundDate.AddDays(PilotDaysBetweenRounds * round))
            {
                Provenance = DataProvenance.Fictional
            });
            fixtureIds.Add(id);
        }
    }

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

        var volgaRovers = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000003")), "Volga Rovers", "Kazan")
        {
            Provenance = DataProvenance.Fictional
        };
        var uralFoundry = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000004")), "Ural Foundry", "Yekaterinburg")
        {
            Provenance = DataProvenance.Fictional
        };
        world.Clubs[volgaRovers.Id] = volgaRovers;
        world.Clubs[uralFoundry.Id] = uralFoundry;
        AddPilotLeagueSeason(world, new[] { redStars.Id, whiteBorough.Id, volgaRovers.Id, uralFoundry.Id });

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
