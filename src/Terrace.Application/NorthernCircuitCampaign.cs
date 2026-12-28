using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public static class NorthernCircuitCampaign
{
    public static WorldState Charter(int seed)
    {
        var world=Create(seed);
        world.NorthernFile=NorhavenRegister.Opening;
        world.NorthernFile.Publish(world,world.CurrentDate);
        world.SelectOrganization(new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000001")));
        return world;
    }

    public static WorldState Create(int seed = CampaignFactory.PilotRandomSeed)
    {
        var world = VeylandCampaign.Create(seed);
        PilotWorldGeography.InviteNorthport(world);
        using var pack = typeof(NorthernCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.norhaven-league.json")
            ?? throw new InvalidOperationException("The bundled Norhaven League pack is missing.");
        var clubs = FootballContentImporter.Import(world, pack).OrderBy(id => id.Value).ToList();
        CampaignSimulator.OpenNorhavenLeague(world, clubs.Prepend(PilotWorldGeography.NorthportClub).ToList());

        AddGroup(world, clubs[0], 1, "The Quayside Committee", 460m, GovernanceKind.CollectiveCouncil,
            "the upstairs room above the ferry office", "Keep the last ferry affordable", "Maren Solvik", "Ida Nystad");
        AddGroup(world, clubs[1], 2, "Lantern Stand", 390m, GovernanceKind.Democratic,
            "the netmakers' workroom", "Bring the next generation", "Elias Hov", "Signe Holm");
        AddGroup(world, clubs[2], 3, "Millbridge End", 580m, GovernanceKind.SingleLeader,
            "the meeting room by Millbridge Park", "Pay fairly for shared travel", "Liv Dahl", "Tomas Rune");
        world.SelectOrganization(PilotWorldGeography.NorthportAssembly);
        return world;
    }

    private static void AddGroup(WorldState world, ClubId club, int slot, string name, decimal cash, GovernanceKind governance,
        string seat, string principle, string leaderName, string memberName)
    {
        var id = new OrganizationId(Guid.Parse($"20000000-0000-0004-0000-{slot:x12}"));
        var leader = AddSupporter(world, club, slot * 2 - 1, leaderName, 1989, CharacterSkill.Strategy);
        var member = AddSupporter(world, club, slot * 2, memberName, 2002, CharacterSkill.Logistics);
        var group = new Organization(id, name, club, cash, governance)
        {
            Seat = seat, Principles = new List<string> { principle }, LeaderId = leader, Provenance = DataProvenance.Fictional
        };
        group.Members.Add(leader, MembershipStatus.Organizer);
        group.Members.Add(member, MembershipStatus.ActiveMember);
        world.Organizations.Add(id, group);
    }

    private static CharacterId AddSupporter(WorldState world, ClubId club, int slot, string name, int born, CharacterSkill skill)
    {
        var id = new CharacterId(Guid.Parse($"30000000-0000-0004-0000-{slot:x12}"));
        world.Characters.Add(id, new Character(id, name, new DateOnly(born, 2, slot), club)
        { Skills = new HashSet<CharacterSkill> { skill }, Provenance = DataProvenance.Fictional });
        return id;
    }
}
