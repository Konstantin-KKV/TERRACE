using Terrace.Core;
using Terrace.Simulation;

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

    public static readonly HiddenMotiveId PilotFinancialPressureMotiveId = new(Guid.Parse("61000000-0000-0000-0000-000000000001"));
    public static readonly RelationshipFactId PilotPrivateCommitmentId = new(Guid.Parse("60000000-0000-0000-0000-000000000002"));
    public static readonly InformationLeadId PilotFinancesLeadId = new(Guid.Parse("62000000-0000-0000-0000-000000000001"));
    public static readonly InformationLeadId PilotMergerRumorLeadId = new(Guid.Parse("62000000-0000-0000-0000-000000000002"));
    public static readonly InformationLeadId PilotStandRumorLeadId = new(Guid.Parse("62000000-0000-0000-0000-000000000003"));

    /// <summary>
    /// Fictional Relationship Iceberg background for the pilot campaign. Fixed IDs are used so the world identifier sequence, and
    /// therefore every seeded outcome of a campaign in which these are never touched, is unchanged.
    /// <list type="bullet">
    /// <item>Public statements by both groups (visible to everyone).</item>
    /// <item>A private commitment of Railway Terrace Group (700 units pledged toward a member's legal defence), known only to it.</item>
    /// <item>A hidden financial-pressure motive held by its leader, Pavel Morozov, contradicting the group's public statement.
    /// While it is active, the group asks hosts of an open meeting for an advance and gives its private commitment priority
    /// over repaying other organizations.</item>
    /// <item>Three leads: a true one about Railway Terrace's finances (backed by the motive), an unfounded merger rumour about
    /// Railway Terrace, and an unfounded rumour about North Stand Collective (for the second viewpoint).</item>
    /// </list>
    /// </summary>
    private static void AddPilotIceberg(WorldState world, Organization northStand, Organization railwayTerrace, IReadOnlyList<Character> characters)
    {
        var start = world.CurrentDate;
        world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(Guid.Parse("60000000-0000-0000-0000-000000000001")),
            RelationshipFactKind.PublicStatement, railwayTerrace.Id, null,
            "Railway Terrace Group: \"Our treasury is healthy, and we welcome joint projects with every group in the Red Stars home stand.\"",
            start, FactVisibility.Public) { Provenance = DataProvenance.Fictional });
        world.RelationshipFacts.Add(new RelationshipFact(PilotPrivateCommitmentId, RelationshipFactKind.Obligation, railwayTerrace.Id, null,
            "Railway Terrace Group has pledged 700 units from its reserve toward a member's legal defence, payable when the case concludes.",
            start, FactVisibility.Private) { Amount = 700m, Provenance = DataProvenance.Fictional });
        world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(Guid.Parse("60000000-0000-0000-0000-000000000003")),
            RelationshipFactKind.PublicStatement, northStand.Id, null,
            "North Stand Collective: \"Members decide together, and the stand is big enough for every group that respects it.\"",
            start, FactVisibility.Public) { Provenance = DataProvenance.Fictional });

        world.HiddenMotives.Add(new HiddenMotive(PilotFinancialPressureMotiveId, characters[2].Id, railwayTerrace.Id, MotiveKind.FinancialPressure,
            "Says the group's finances are healthy.",
            "Has quietly committed most of the reserve to a member's legal defence and needs outside money to keep up appearances.",
            new DateOnly(2026, 6, 1)) { Provenance = DataProvenance.Fictional });

        world.InformationLeads.Add(new InformationLead(PilotFinancesLeadId, railwayTerrace.Id, ClaimTopic.Finances,
            "Railway Terrace's reserve is quietly committed to a member's legal defence; the group is shorter of money than it says.",
            LeadBasisKind.HiddenMotive, PilotFinancialPressureMotiveId.Value,
            characters[3].Id, "let it slip to a North Stand member after a home match",
            characters[7].Id, "keeps the books of the supporters' cafe where Railway Terrace meets", 1)
        {
            ImpliedReliability = -25,
            Provenance = DataProvenance.Fictional
        });
        world.InformationLeads.Add(new InformationLead(PilotMergerRumorLeadId, railwayTerrace.Id, ClaimTopic.Leadership,
            "Pavel Morozov wants to merge both groups under his own leadership.",
            LeadBasisKind.None, null,
            characters[4].Id, "repeated it from terrace gossip",
            characters[5].Id, "knows Railway Terrace's members well", 2)
        {
            ImpliedTrust = -20,
            Provenance = DataProvenance.Fictional
        });
        world.InformationLeads.Add(new InformationLead(PilotStandRumorLeadId, northStand.Id, ClaimTopic.StandPlans,
            "North Stand Collective intends to stop sharing the home stand with other groups.",
            LeadBasisKind.None, null,
            characters[6].Id, "heard it at a supporters' bar",
            characters[7].Id, "sits near North Stand Collective at every home match", 1)
        {
            ImpliedAffinity = -20,
            Provenance = DataProvenance.Fictional
        });
    }

    public static readonly HiddenMotiveId PilotAmbitionMotiveId = new(Guid.Parse("61000000-0000-0000-0000-000000000002"));

    /// <summary>
    /// Fictional recruitment and belief background for the pilot campaign. Nothing here draws an identifier or adds a
    /// relationship edge, a member, or a record, so a campaign in which nobody is nominated and no policy question is raised
    /// plays out exactly as before.
    /// <list type="bullet">
    /// <item>Every pilot character has a view on supporter independence and on tradition. Some views are openly held; the rest are
    /// private until the character is asked.</item>
    /// <item>The four unaffiliated Red Stars supporters each have a public record, a stated motivation, and ties that predate the
    /// campaign. A tie enters the relationship graph only when its supporter is nominated.</item>
    /// <item>Private signals: Sofia Volkov privately resents Mikhail Orlov although he thinks well of her; Dmitri Fedorov is privately
    /// close to Pavel Morozov; Irina Belova privately intends to lead North Stand Collective (a hidden personal-ambition motive).
    /// None of these is shown to any organization; they act only through votes, consent, and what members say when consulted.</item>
    /// </list>
    /// </summary>
    private static void AddPilotSociety(WorldState world, Organization northStand, IReadOnlyList<Character> characters)
    {
        var (mikhail, aida, pavel, elena) = (characters[0].Id, characters[1].Id, characters[2].Id, characters[3].Id);
        var (nikita, sofia, dmitri, irina) = (characters[4].Id, characters[5].Id, characters[6].Id, characters[7].Id);

        void Believes(CharacterId id, int independence, bool independenceDeclared, int tradition, bool traditionDeclared)
        {
            world.CharacterBeliefs.Add(new CharacterBelief(id, BeliefDimension.SupporterIndependence, independence, independenceDeclared));
            world.CharacterBeliefs.Add(new CharacterBelief(id, BeliefDimension.Traditionalism, tradition, traditionDeclared));
        }

        Believes(mikhail, 60, true, 40, true);
        Believes(aida, -35, false, -20, false);
        Believes(pavel, 70, true, 20, false);
        Believes(elena, -30, false, -50, true);
        Believes(nikita, -50, true, -60, true);
        Believes(sofia, -45, false, 30, false);
        Believes(dmitri, 55, true, 50, true);
        Believes(irina, 10, false, -40, false);

        world.SupporterBackgrounds.Add(new SupporterBackground(nikita, RecruitmentSource.FriendOfMember,
            "Has stood in the home stand since 2022 and travelled to two away matches last season.",
            "\"Aida keeps telling me to stop watching from the side. I can help organise the away travel.\"")
        {
            Ties = new[] { new BackgroundTie(aida, nikita, 45, 40, true), new BackgroundTie(nikita, aida, 50, 45, true) }
        });
        world.SupporterBackgrounds.Add(new SupporterBackground(sofia, RecruitmentSource.CommunityActivity,
            "Runs the supporters' food collection outside the ground on matchdays.",
            "\"The collection needs a group behind it, and the group could use what it brings in.\"")
        {
            Ties = new[] { new BackgroundTie(mikhail, sofia, 30, 15, true), new BackgroundTie(sofia, mikhail, -30, -10, false) }
        });
        world.SupporterBackgrounds.Add(new SupporterBackground(dmitri, RecruitmentSource.MatchGoingSupporter,
            "A season-ticket holder who paints banners at home; nobody in the groups knows him well.",
            "\"The stand deserves better displays than it gets.\"")
        {
            Ties = new[] { new BackgroundTie(pavel, dmitri, 35, 20, true), new BackgroundTie(dmitri, pavel, 40, 30, false) }
        });
        world.SupporterBackgrounds.Add(new SupporterBackground(irina, RecruitmentSource.UniversityNetwork,
            "Keeps the accounts of a student supporters' society.",
            "\"I only want to put a group's books in order.\"")
        {
            Ties = new[] { new BackgroundTie(aida, irina, 10, 10, true), new BackgroundTie(elena, irina, 30, 20, true) }
        });

        world.HiddenMotives.Add(new HiddenMotive(PilotAmbitionMotiveId, irina, northStand.Id, MotiveKind.PersonalAmbition,
            "Says she only wants to keep the books.",
            "Intends to lead North Stand Collective within a season, and keeps her own counsel until she can.",
            new DateOnly(2026, 6, 1)) { Provenance = DataProvenance.Fictional });
    }

    public static readonly CharacterId PilotVeraId = new(Guid.Parse("30000000-0000-0000-0000-000000000009"));
    public static readonly CharacterId PilotYuriId = new(Guid.Parse("30000000-0000-0000-0000-00000000000a"));
    public static readonly CharacterId PilotTimurId = new(Guid.Parse("30000000-0000-0000-0000-00000000000b"));

    /// <summary>
    /// Fictional Red Stars supporters in Kalinovka, a fictional rail town away from the club's city, for the regional-branch pilot.
    /// They belong to no organization. Like the rest of the pilot background, nothing here draws an identifier or adds a member,
    /// relationship edge, or record, so a campaign in which nobody founds a branch plays out exactly as before.
    /// <list type="bullet">
    /// <item>Vera Antonova is known to Aida Karimova (a known, warm tie), so North Stand Collective can admit her on Aida's word and she
    /// can then lead a local branch. She openly favours supporter independence.</item>
    /// <item>Yuri Gromov and Timur Rakhimov get on with Vera. Yuri privately leans slightly toward independence; Timur openly does not.
    /// Timur keeps accounts (finance skill).</item>
    /// </list>
    /// </summary>
    private static void AddPilotKalinovka(WorldState world, ClubId redStars, IReadOnlyList<Character> characters)
    {
        const string kalinovka = "Kalinovka";
        var aida = characters[1].Id;
        world.Characters[PilotVeraId] = new Character(PilotVeraId, "Vera Antonova", new DateOnly(1994, 3, 14), redStars)
        {
            Skills = new() { CharacterSkill.Strategy, CharacterSkill.CommunityWork }, Provenance = DataProvenance.Fictional, Locality = kalinovka
        };
        world.Characters[PilotYuriId] = new Character(PilotYuriId, "Yuri Gromov", new DateOnly(1989, 10, 2), redStars)
        {
            Skills = new() { CharacterSkill.CulturalWork }, Provenance = DataProvenance.Fictional, Locality = kalinovka
        };
        world.Characters[PilotTimurId] = new Character(PilotTimurId, "Timur Rakhimov", new DateOnly(2004, 6, 21), redStars)
        {
            Skills = new() { CharacterSkill.Finance, CharacterSkill.Logistics }, Provenance = DataProvenance.Fictional, Locality = kalinovka
        };

        world.CharacterBeliefs.Add(new CharacterBelief(PilotVeraId, BeliefDimension.SupporterIndependence, 55, true));
        world.CharacterBeliefs.Add(new CharacterBelief(PilotVeraId, BeliefDimension.Traditionalism, -10, false));
        world.CharacterBeliefs.Add(new CharacterBelief(PilotYuriId, BeliefDimension.SupporterIndependence, 15, false));
        world.CharacterBeliefs.Add(new CharacterBelief(PilotYuriId, BeliefDimension.Traditionalism, 20, false));
        world.CharacterBeliefs.Add(new CharacterBelief(PilotTimurId, BeliefDimension.SupporterIndependence, -30, true));
        world.CharacterBeliefs.Add(new CharacterBelief(PilotTimurId, BeliefDimension.Traditionalism, -20, false));

        world.SupporterBackgrounds.Add(new SupporterBackground(PilotVeraId, RecruitmentSource.CommunityActivity,
            "Drives the Kalinovka supporters' minibus to every home match and runs a youth football session at the rail depot.",
            "\"Kalinovka has enough of us now for a group of its own, if North Stand will have us.\"")
        {
            Ties = new[] { new BackgroundTie(aida, PilotVeraId, 35, 25, true), new BackgroundTie(PilotVeraId, aida, 30, 20, true) }
        });
        world.SupporterBackgrounds.Add(new SupporterBackground(PilotYuriId, RecruitmentSource.MatchGoingSupporter,
            "Has travelled in from Kalinovka for home matches for fifteen years; paints the minibus flags.",
            "\"I go where Vera's minibus goes.\"")
        {
            Ties = new[] { new BackgroundTie(PilotYuriId, PilotVeraId, 30, 25, true) }
        });
        world.SupporterBackgrounds.Add(new SupporterBackground(PilotTimurId, RecruitmentSource.YoungSupporter,
            "Keeps the minibus kitty in a school exercise book that balances to the kopeck.",
            "\"Someone has to count the money.\"")
        {
            Ties = new[] { new BackgroundTie(PilotTimurId, PilotVeraId, 20, 15, true) }
        });
    }

    public const int PilotRandomSeed = 2026;

    public static WorldState CreateNewCampaign() => CreateNewCampaign(PilotRandomSeed);

    /// <summary>The same pilot campaign with an explicit random seed (used by the long-horizon diagnostic harness).</summary>
    public static WorldState CreateNewCampaign(int randomSeed)
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), randomSeed);
        var redStars = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000001")), "Red Stars", "Moscow")
        {
            Provenance = DataProvenance.Fictional,
            Ground = "North Bank Ground"
        };
        var whiteBorough = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000002")), "White Borough", "Saint Petersburg")
        {
            Provenance = DataProvenance.Fictional,
            Ground = "White Borough Oval"
        };
        world.Clubs[redStars.Id] = redStars;
        world.Clubs[whiteBorough.Id] = whiteBorough;

        var northStand = new Organization(
            new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000001")),
            "North Stand Collective", redStars.Id, 1000m, GovernanceKind.Democratic)
        {
            Principles = new() { "Mutual support", "Member accountability" },
            Provenance = DataProvenance.Fictional,
            Seat = "the supporters' room under the north stand"
        };
        var railwayTerrace = new Organization(
            new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002")),
            "Railway Terrace Group", redStars.Id, 620m, GovernanceKind.CollectiveCouncil)
        {
            Principles = new() { "Independent organization", "Shared responsibility" },
            Provenance = DataProvenance.Fictional,
            Seat = "a back room of the station cafe"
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
            Provenance = DataProvenance.Fictional,
            Ground = "River Meadow Ground"
        };
        var uralFoundry = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000004")), "Ural Foundry", "Yekaterinburg")
        {
            Provenance = DataProvenance.Fictional,
            Ground = "Foundry Park"
        };
        world.Clubs[volgaRovers.Id] = volgaRovers;
        world.Clubs[uralFoundry.Id] = uralFoundry;
        AddPilotLeagueSeason(world, new[] { redStars.Id, whiteBorough.Id, volgaRovers.Id, uralFoundry.Id });

        AddPilotIceberg(world, northStand, railwayTerrace, characters);
        AddPilotSociety(world, northStand, characters);
        AddPilotKalinovka(world, redStars.Id, characters);
        PilotWorldGeography.Populate(world);
        world.SelectOrganization(northStand.Id);
        world.History.Add(new HistoricalEvent(new EventId(world.NextDeterministicGuid()), world.CurrentDate, "CampaignStarted",
            "A new campaign began with fictional pilot organizations, characters, and clubs.",
            new[] { northStand.Id.Value, railwayTerrace.Id.Value })
        {
            Provenance = DataProvenance.Fictional
        });
        return world;
    }

    public const string FoundryDivisionName = "Foundry Division";

    // Fixed lower-tier identifiers. Club suffixes 05-07 and venue suffixes 06-07 are taken by the lazily added international
    // sides and grounds (PilotWorldGeography), so the Foundry Division uses suffixes 08-0b in both namespaces.
    public static readonly ClubId LamplightersTownClubId = new(Guid.Parse("10000000-0000-0000-0000-000000000008"));
    public static readonly ClubId DrawbridgeMarinersClubId = new(Guid.Parse("10000000-0000-0000-0000-000000000009"));
    public static readonly ClubId KettleHillRangersClubId = new(Guid.Parse("10000000-0000-0000-0000-00000000000a"));
    public static readonly ClubId AnvilWanderersClubId = new(Guid.Parse("10000000-0000-0000-0000-00000000000b"));
    public static readonly VenueId LanternYardVenueId = new(Guid.Parse("73000000-0000-0000-0000-000000000008"));
    public static readonly VenueId TidegateLaneVenueId = new(Guid.Parse("73000000-0000-0000-0000-000000000009"));
    public static readonly VenueId TanneryCloseVenueId = new(Guid.Parse("73000000-0000-0000-0000-00000000000a"));
    public static readonly VenueId BellowsRoadVenueId = new(Guid.Parse("73000000-0000-0000-0000-00000000000b"));

    /// <summary>The two-division pilot campaign with the normal pilot seed, <see cref="PilotRandomSeed"/>.</summary>
    public static WorldState CreateTwoDivisionCampaign() => CreateTwoDivisionCampaign(PilotRandomSeed);

    /// <summary>
    /// The pilot campaign exactly as <see cref="CreateNewCampaign(int)"/> builds it, plus a fictional lower tier, the Foundry Division,
    /// and one supporter group for each of its clubs. Nothing already in the world is changed, and North Stand Collective stays
    /// selected. See <see cref="AddFoundryDivision"/> for the clubs, grounds, and fixtures, and <see cref="AddFoundryDivisionGroups"/>
    /// for the groups.
    /// </summary>
    public static WorldState CreateTwoDivisionCampaign(int randomSeed)
    {
        var world = CreateNewCampaign(randomSeed);
        AddFoundryDivision(world);
        AddFoundryDivisionGroups(world);
        return world;
    }

    // Fixed Foundry Division group identifiers. The third GUID group 0001 is reserved for them, so they cannot meet the pilot
    // organizations (20000000-0000-0000-0000-…01/02), the lazily added Northport Stand Assembly (…03), the pilot and Northport
    // characters (30000000-0000-0000-0000-…01 to …0d), the yearly intake (31000000-…), or world-drawn identifiers.
    public static readonly OrganizationId LamplightCornerSocietyId = new(Guid.Parse("20000000-0000-0001-0000-000000000001"));
    public static readonly OrganizationId TidegateRopeCrewId = new(Guid.Parse("20000000-0000-0001-0000-000000000002"));
    public static readonly OrganizationId TanneryCloseDrummersId = new(Guid.Parse("20000000-0000-0001-0000-000000000003"));
    public static readonly OrganizationId BellowsRoadTravellersId = new(Guid.Parse("20000000-0000-0001-0000-000000000004"));

    private static CharacterId FoundryCharacterId(int number) => new(Guid.Parse($"30000000-0000-0001-0000-{number:x12}"));

    /// <summary>
    /// One fictional supporter group for each Foundry Division club, so any of them can be selected and played. Each group is
    /// based in its club's city (no locality override), has a named roster with a leader, and reuses governance kinds and
    /// principles already used by pilot organizations. Opening cash sits within the range of the pilot groups (520 to 1000 units).
    /// <list type="bullet">
    /// <item>Lamplight Corner Society (Lamplighters Town): democratic, 540 units. Oksana Merkulova (leader, active member),
    /// Boris Tkachenko (regular member), Zoya Prokhorova (new member).</item>
    /// <item>Tidegate Rope Crew (Drawbridge Mariners): collective council, 760 units. Arseny Kovalchuk (leader, organizer),
    /// Marina Polyakova (veteran), Fyodor Lukin (active member), Nadezhda Orekhova (regular member).</item>
    /// <item>Tannery Close Drummers (Kettle Hill Rangers): single leader, 560 units. Ruslan Gaynullin (leader, organizer),
    /// Alsu Mingazova (regular member), Ilnur Safin (new member).</item>
    /// <item>Bellows Road Travellers (Anvil Wanderers): collective council, 680 units. Valentina Shestakova (leader, organizer),
    /// Gennady Ponomarev (veteran), Anton Rybakov (active member), Liliya Osipova (new member).</item>
    /// </list>
    /// Like <see cref="AddFoundryDivision"/>, nothing here draws a world identifier, adds a relationship edge, belief, background, or
    /// history record, or changes the selected organization. Every identifier and name is checked before anything is added.
    /// </summary>
    private static void AddFoundryDivisionGroups(WorldState world)
    {
        var groups = new[]
        {
            new FoundryGroup(LamplightCornerSocietyId, "Lamplight Corner Society", LamplightersTownClubId, 540m, GovernanceKind.Democratic,
                new[] { "Mutual support", "Local participation" }, "the old lamp-repair workshop behind Lantern Yard", new[]
                {
                    new FoundryMember(1, "Oksana Merkulova", new DateOnly(1993, 11, 4), MembershipStatus.ActiveMember,
                        new[] { CharacterSkill.CommunityWork, CharacterSkill.Strategy }),
                    new FoundryMember(2, "Boris Tkachenko", new DateOnly(1987, 3, 22), MembershipStatus.RegularMember,
                        new[] { CharacterSkill.Logistics }),
                    new FoundryMember(3, "Zoya Prokhorova", new DateOnly(2005, 8, 30), MembershipStatus.NewMember,
                        new[] { CharacterSkill.CulturalWork })
                }),
            new FoundryGroup(TidegateRopeCrewId, "Tidegate Rope Crew", DrawbridgeMarinersClubId, 760m, GovernanceKind.CollectiveCouncil,
                new[] { "Shared responsibility", "Reciprocal hospitality" }, "a boathouse loft on the canal below Tidegate Lane", new[]
                {
                    new FoundryMember(4, "Arseny Kovalchuk", new DateOnly(1990, 6, 9), MembershipStatus.Organizer,
                        new[] { CharacterSkill.Logistics, CharacterSkill.Strategy }),
                    new FoundryMember(5, "Marina Polyakova", new DateOnly(1981, 1, 17), MembershipStatus.Veteran,
                        new[] { CharacterSkill.Mentorship }),
                    new FoundryMember(6, "Fyodor Lukin", new DateOnly(1999, 12, 2), MembershipStatus.ActiveMember,
                        new[] { CharacterSkill.Finance }),
                    new FoundryMember(7, "Nadezhda Orekhova", new DateOnly(2002, 4, 15), MembershipStatus.RegularMember,
                        new[] { CharacterSkill.CulturalWork, CharacterSkill.CommunityWork })
                }),
            new FoundryGroup(TanneryCloseDrummersId, "Tannery Close Drummers", KettleHillRangersClubId, 560m, GovernanceKind.SingleLeader,
                new[] { "Member accountability", "Local participation" }, "the drum store in a former tannery shed off Tannery Close", new[]
                {
                    new FoundryMember(8, "Ruslan Gaynullin", new DateOnly(1988, 9, 26), MembershipStatus.Organizer,
                        new[] { CharacterSkill.CulturalWork, CharacterSkill.Strategy }),
                    new FoundryMember(9, "Alsu Mingazova", new DateOnly(1998, 2, 11), MembershipStatus.RegularMember,
                        new[] { CharacterSkill.Finance }),
                    new FoundryMember(10, "Ilnur Safin", new DateOnly(2004, 10, 19), MembershipStatus.NewMember,
                        new[] { CharacterSkill.Logistics })
                }),
            new FoundryGroup(BellowsRoadTravellersId, "Bellows Road Travellers", AnvilWanderersClubId, 680m, GovernanceKind.CollectiveCouncil,
                new[] { "Independent organization", "Mutual support" }, "the back room of a smithy cafe on Bellows Road", new[]
                {
                    new FoundryMember(11, "Valentina Shestakova", new DateOnly(1985, 5, 7), MembershipStatus.Organizer,
                        new[] { CharacterSkill.Logistics, CharacterSkill.Mentorship }),
                    new FoundryMember(12, "Gennady Ponomarev", new DateOnly(1976, 7, 28), MembershipStatus.Veteran,
                        new[] { CharacterSkill.Strategy }),
                    new FoundryMember(13, "Anton Rybakov", new DateOnly(1996, 3, 3), MembershipStatus.ActiveMember,
                        new[] { CharacterSkill.Finance, CharacterSkill.CommunityWork }),
                    new FoundryMember(14, "Liliya Osipova", new DateOnly(2003, 12, 21), MembershipStatus.NewMember,
                        new[] { CharacterSkill.CulturalWork })
                })
        };

        if (groups.Any(group => !world.Clubs.ContainsKey(group.ClubId)))
            throw new InvalidOperationException("A Foundry Division supporter group needs its club to be added first.");

        var added = groups.Select(group => group.Id.Value)
            .Concat(groups.SelectMany(group => group.Roster).Select(member => FoundryCharacterId(member.Number).Value))
            .ToList();
        var taken = world.Clubs.Keys.Select(id => id.Value)
            .Concat(world.Venues.Keys.Select(id => id.Value))
            .Concat(world.Cities.Keys.Select(id => id.Value))
            .Concat(world.Countries.Keys.Select(id => id.Value))
            .Concat(world.Organizations.Keys.Select(id => id.Value))
            .Concat(world.Characters.Keys.Select(id => id.Value))
            .Concat(world.Fixtures.Select(fixture => fixture.Id.Value))
            .Concat(world.Seasons.Select(season => season.Id.Value))
            .Concat(world.Seasons.Select(season => season.CompetitionId.Value))
            .Append(PilotWorldGeography.NorthportAssembly.Value)
            .ToHashSet();
        if (added.Contains(Guid.Empty) || added.Distinct().Count() != added.Count || added.Any(taken.Contains))
            throw new InvalidOperationException("A Foundry Division group or supporter identifier is empty, repeated, or already in use.");

        var groupNames = new HashSet<string>(world.Organizations.Values.Select(organization => organization.Name), StringComparer.OrdinalIgnoreCase);
        var characterNames = new HashSet<string>(world.Characters.Values.Select(character => character.Name), StringComparer.OrdinalIgnoreCase);
        if (groups.Any(group => !groupNames.Add(group.Name)) || groups.SelectMany(group => group.Roster).Any(member => !characterNames.Add(member.Name)))
            throw new InvalidOperationException("A Foundry Division group or supporter name is already in use.");

        foreach (var group in groups)
        {
            var organization = new Organization(group.Id, group.Name, group.ClubId, group.Cash, group.Governance)
            {
                Principles = group.Principles.ToList(),
                Provenance = DataProvenance.Fictional,
                Seat = group.Seat
            };
            foreach (var member in group.Roster)
            {
                var id = FoundryCharacterId(member.Number);
                world.Characters.Add(id, new Character(id, member.Name, member.BirthDate, group.ClubId)
                {
                    Skills = member.Skills.ToHashSet(),
                    Provenance = DataProvenance.Fictional
                });
                organization.Members[id] = member.Status;
            }
            world.Organizations.Add(organization.Id, organization with { LeaderId = FoundryCharacterId(group.Roster[0].Number) });
        }
    }

    private sealed record FoundryGroup(OrganizationId Id, string Name, ClubId ClubId, decimal Cash, GovernanceKind Governance,
        IReadOnlyList<string> Principles, string Seat, IReadOnlyList<FoundryMember> Roster);

    private sealed record FoundryMember(int Number, string Name, DateOnly BirthDate, MembershipStatus Status, IReadOnlyList<CharacterSkill> Skills);

    /// <summary>
    /// Fictional lower tier for the two-division pilot. It has one club in each of the existing host cities of the four pilot league
    /// clubs, taken in pilot league participant order. Each city is read from that club's recorded home venue, and each new
    /// club gets its own ground in the same city:
    /// <list type="bullet">
    /// <item>Lamplighters Town (…0008), Lantern Yard (venue …0008): Red Stars' city.</item>
    /// <item>Drawbridge Mariners (…0009), Tidegate Lane (venue …0009): White Borough's city.</item>
    /// <item>Kettle Hill Rangers (…000a), Tannery Close (venue …000a): Volga Rovers' city.</item>
    /// <item>Anvil Wanderers (…000b), Bellows Road (venue …000b): Ural Foundry's city.</item>
    /// </list>
    /// The founding season (<see cref="PilotPyramid.SecondFoundingSeasonId"/>, competition <see cref="PilotPyramid.SecondCompetitionId"/>)
    /// has the same name as the pilot league season, so the two seasons share boundaries. It uses the pilot league's own pattern:
    /// the circle-method pairings A-B, C-D | A-C, B-D | A-D, B-C, each first leg hosted by the first club and its return in the
    /// next round. The rounds fall on the six dates of the pilot league's founding season, read from its fixtures, so every
    /// ordered pairing appears exactly once and every club plays once per round, three times at home and three away. Slot N is
    /// <see cref="PilotPyramid.SecondFixtureIdFor"/>(0, N), numbered by pairing then leg as in the pilot league, so slot N is played
    /// on the same date as pilot league fixture N. Fixtures carry no venue override, so the calendar and matchday views resolve
    /// the host club's home venue. No supporter organization, character, or history record is added, and no world identifier
    /// is drawn. Every identifier and name is checked before anything is added.
    /// </summary>
    private static void AddFoundryDivision(WorldState world)
    {
        var entrants = new[]
        {
            (Id: LamplightersTownClubId, Name: "Lamplighters Town", VenueId: LanternYardVenueId, Ground: "Lantern Yard"),
            (Id: DrawbridgeMarinersClubId, Name: "Drawbridge Mariners", VenueId: TidegateLaneVenueId, Ground: "Tidegate Lane"),
            (Id: KettleHillRangersClubId, Name: "Kettle Hill Rangers", VenueId: TanneryCloseVenueId, Ground: "Tannery Close"),
            (Id: AnvilWanderersClubId, Name: "Anvil Wanderers", VenueId: BellowsRoadVenueId, Ground: "Bellows Road")
        };

        var upper = world.Seasons.SingleOrDefault(season => season.Id == PilotSeasonId && season.CompetitionId == PilotLeagueId)
            ?? throw new InvalidOperationException("The Foundry Division needs the pilot league's founding season.");
        if (upper.Participants.Count != entrants.Length)
            throw new InvalidOperationException($"The Foundry Division needs exactly {entrants.Length} pilot league host clubs.");
        var roundDates = upper.FixtureIds
            .Select(id => world.Fixtures.Single(fixture => fixture.Id == id).Date)
            .Distinct()
            .OrderBy(date => date)
            .ToList();
        const int roundCount = 6;
        if (roundDates.Count != roundCount)
            throw new InvalidOperationException($"The Foundry Division needs the pilot league's {roundCount} round dates.");

        var cities = new List<WorldCity>();
        foreach (var hostId in upper.Participants)
        {
            var host = world.Clubs[hostId];
            if (host.HomeVenueId is not { } hostVenueId || !world.Venues.TryGetValue(hostVenueId, out var hostVenue)
                || !world.Cities.TryGetValue(hostVenue.CityId, out var city))
                throw new InvalidOperationException($"{host.Name} has no recorded home city for the Foundry Division.");
            cities.Add(city);
        }

        var (a, b, c, d) = (entrants[0].Id, entrants[1].Id, entrants[2].Id, entrants[3].Id);
        var pairings = new[] { (a, b), (c, d), (a, c), (b, d), (a, d), (b, c) };
        var planned = new List<Fixture>();
        for (var index = 0; index < pairings.Length; index++)
        {
            var (host, visitor) = pairings[index];
            var firstLegRound = index / 2 * 2;
            planned.Add(Planned(2 * index + 1, host, visitor, firstLegRound));
            planned.Add(Planned(2 * index + 2, visitor, host, firstLegRound + 1));
        }

        var added = entrants.Select(entrant => entrant.Id.Value)
            .Concat(entrants.Select(entrant => entrant.VenueId.Value))
            .Concat(planned.Select(fixture => fixture.Id.Value))
            .Append(PilotPyramid.SecondFoundingSeasonId.Value)
            .Append(PilotPyramid.SecondCompetitionId.Value)
            .ToList();
        var taken = world.Clubs.Keys.Select(id => id.Value)
            .Concat(world.Venues.Keys.Select(id => id.Value))
            .Concat(world.Cities.Keys.Select(id => id.Value))
            .Concat(world.Countries.Keys.Select(id => id.Value))
            .Concat(world.Organizations.Keys.Select(id => id.Value))
            .Concat(world.Characters.Keys.Select(id => id.Value))
            .Concat(world.Fixtures.Select(fixture => fixture.Id.Value))
            .Concat(world.Seasons.Select(season => season.Id.Value))
            .Concat(world.Seasons.Select(season => season.CompetitionId.Value))
            .ToHashSet();
        if (added.Contains(Guid.Empty) || added.Distinct().Count() != added.Count || added.Any(taken.Contains))
            throw new InvalidOperationException("A Foundry Division identifier is empty, repeated, or already in use.");

        var clubNames = new HashSet<string>(world.Clubs.Values.Select(club => club.Name), StringComparer.OrdinalIgnoreCase);
        var groundNames = new HashSet<string>(world.Venues.Values.Select(venue => venue.Name)
            .Concat(world.Clubs.Values.Select(club => club.Ground).OfType<string>()), StringComparer.OrdinalIgnoreCase);
        if (entrants.Any(entrant => !clubNames.Add(entrant.Name) || !groundNames.Add(entrant.Ground)))
            throw new InvalidOperationException("A Foundry Division club or ground name is already in use.");

        for (var index = 0; index < entrants.Length; index++)
        {
            var (id, name, venueId, ground) = entrants[index];
            var city = cities[index];
            world.Venues.Add(venueId, new WorldVenue(venueId, city.Id, ground, DataProvenance.Fictional));
            world.Clubs.Add(id, new FootballClub(id, name, city.Name)
            {
                Provenance = DataProvenance.Fictional,
                Ground = ground,
                HomeVenueId = venueId
            });
        }

        world.Fixtures.AddRange(planned);
        world.AddSeason(new LeagueSeason(PilotPyramid.SecondFoundingSeasonId, PilotPyramid.SecondCompetitionId, FoundryDivisionName,
            upper.Name, entrants.Select(entrant => entrant.Id).ToList(), planned.Select(fixture => fixture.Id).ToList())
        {
            Provenance = DataProvenance.Fictional
        });

        Fixture Planned(int slot, ClubId home, ClubId away, int round) =>
            new(PilotPyramid.SecondFixtureIdFor(0, slot), home, away, roundDates[round])
            {
                Kind = FootballFixtureKind.Club,
                Provenance = DataProvenance.Fictional
            };
    }
}
