using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public static class VeylandCampaign
{
    public static WorldState Create(int seed = CampaignFactory.PilotRandomSeed)
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign(seed);
        using var pack = typeof(VeylandCampaign).Assembly.GetManifestResourceStream("Terrace.Content.veyland-league.json")
            ?? throw new InvalidOperationException("The bundled Veyland League pack is missing.");
        var additionalClubs = FootballContentImporter.Import(world, pack).OrderBy(id => id.Value).ToList();
        var clubs = additionalClubs.Prepend(InternationalExchangeCatalogue.BreakwaterClub).ToList();
        CampaignSimulator.OpenVeylandLeague(world, clubs);
        InternationalExchangeCatalogue.InviteBreakwater(world);

        AddGroup(world, additionalClubs[0], 1, "The Signal Box", 520m, GovernanceKind.CollectiveCouncil,
            "The retired signal box by Sidings Road", "Keep a seat for every traveller", "Eira Carrow", "Alec Fenwick", "Nell Brice");
        AddGroup(world, additionalClubs[1], 2, "Brow End", 370m, GovernanceKind.Democratic,
            "The old quarry store below Cutter's Brow", "Keep standing admission affordable", "Runa Vale", "Hugo Sewell", "Mina Aster");
        AddGroup(world, additionalClubs[2], 3, "The Drove", 640m, GovernanceKind.SingleLeader,
            "The rear hall of the market inn", "Bring the next generation", "Iona Toll", "Sam Grieve", "Ada March");

        world.SelectOrganization(InternationalExchangeCatalogue.BreakwaterUnion);
        return world;
    }

    private static void AddGroup(WorldState world, ClubId club, int slot, string name, decimal cash, GovernanceKind governance,
        string seat, string principle, string leaderName, string memberName, string newcomerName)
    {
        var id = new OrganizationId(Guid.Parse($"20000000-0000-0003-0000-{slot:x12}"));
        var leader = AddSupporter(world, club, slot * 3 - 2, leaderName, 1989, CharacterSkill.Strategy);
        var member = AddSupporter(world, club, slot * 3 - 1, memberName, 1996, CharacterSkill.Logistics);
        var newcomer = AddSupporter(world, club, slot * 3, newcomerName, 2006, CharacterSkill.CulturalWork);
        var group = new Organization(id, name, club, cash, governance)
        {
            Seat = seat, Principles = new List<string> { principle }, LeaderId = leader, Provenance = DataProvenance.Fictional
        };
        group.Members.Add(leader, MembershipStatus.Organizer);
        group.Members.Add(member, MembershipStatus.ActiveMember);
        group.Members.Add(newcomer, MembershipStatus.NewMember);
        world.Organizations.Add(id, group);
    }

    private static CharacterId AddSupporter(WorldState world, ClubId club, int slot, string name, int born, CharacterSkill skill)
    {
        var id = new CharacterId(Guid.Parse($"30000000-0000-0003-0000-{slot:x12}"));
        world.Characters.Add(id, new Character(id, name, new DateOnly(born, 2, slot), club)
        { Skills = new HashSet<CharacterSkill> { skill }, Provenance = DataProvenance.Fictional });
        return id;
    }
}
