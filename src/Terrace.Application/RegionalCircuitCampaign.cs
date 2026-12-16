using System.Text.Json;
using System.Text.Json.Serialization;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public static class RegionalCircuitCampaign
{
    public static readonly OrganizationId CustomsHouseStand = GroupId(1);

    private static readonly (string Person, int Value, bool Declared)[] InitialOpinions =
    [
        ("30000000-0000-0005-0000-000000000064", -55, true),  // Ileana
        ("30000000-0000-0005-0000-000000000065", 48, true),   // Damián
        ("30000000-0000-0005-0000-000000000066", -46, false), // Inés
        ("30000000-0000-0005-0000-000000000067", 58, false)   // Tomás
    ];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static WorldState Create(int seed = CampaignFactory.PilotRandomSeed, bool includeSerrandiaPyramid = false)
    {
        var world = NorthernCircuitCampaign.Create(seed);
        if (RegionalLeagueCatalog.Installed.Count == 0)
            throw new InvalidDataException("The bundled regional league catalog is empty.");
        foreach (var league in RegionalLeagueCatalog.Installed)
        {
            if (!includeSerrandiaPyramid && league.Competition == SerrandiaPyramid.Lower) continue;
            using var pack = Resource(league.ContentPack);
            var imported = FootballContentImporter.Import(world, pack);
            if (!imported.ToHashSet().SetEquals(league.Clubs))
                throw new InvalidDataException($"The clubs in '{league.ContentPack}' do not match {league.Name}.");
            CampaignSimulator.OpenRegionalLeague(world, league.Competition, league.Clubs);
        }
        AddCohort(world,"regional-groups");
        // Fictional individual positions at the start of a new campaign. Never backfill
        // old saves or attach views to later members of the same stand.
        foreach (var (person, value, declared) in InitialOpinions)
        {
            var id = new CharacterId(Guid.Parse(person));
            if (!world.Characters.ContainsKey(id)) throw new InvalidDataException("Unknown founding supporter.");
            world.CharacterBeliefs.Add(new(id, BeliefDimension.PoliticalActivism, value, declared));
        }
        if (includeSerrandiaPyramid) AddCohort(world,"regional-inland-groups");
        world.SelectOrganization(includeSerrandiaPyramid ? GroupId(9) : CustomsHouseStand);

        return world;

    }

    internal static void AddCohort(WorldState world, string pack, IReadOnlySet<ClubId>? rosterClubs = null)
    {
        using var groups = Resource(pack);
        var roster = JsonSerializer.Deserialize<List<GroupEntry>>(groups, Options) ?? throw new InvalidDataException("Regional supporter groups are missing.");
        foreach (var entry in roster) AddGroup(world, entry, rosterClubs);
    }

    private static Stream Resource(string name) =>
        typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream($"Terrace.Content.{name}.json")
        ?? throw new InvalidDataException($"The bundled regional content '{name}' is missing.");

    private static OrganizationId GroupId(int slot) => new(Guid.Parse($"20000000-0000-0005-0000-{slot:x12}"));

    private static void AddGroup(WorldState world, GroupEntry entry, IReadOnlySet<ClubId>? rosterClubs)
    {
        var club = new ClubId(entry.ClubId);
        if (entry.Slot is < 1 or > 9999 || !(rosterClubs?.Contains(club) ?? RegionalLeagueCatalog.Installed.Any(item => item.Clubs.Contains(club)))
            || entry.Members is not { Count: >= 2 and <= 99 } || entry.Cash < 0 || !Enum.IsDefined(entry.Governance)
            || string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.Principle) || string.IsNullOrWhiteSpace(entry.Seat))
            throw new InvalidDataException($"Invalid regional supporter group '{entry.Name}'.");
        CharacterId MemberId(int index) => new(Guid.Parse($"30000000-0000-0005-0000-{entry.Slot * 100 + index:x12}"));
        var group = new Organization(GroupId(entry.Slot), entry.Name, club, entry.Cash, entry.Governance)
        {
            LeaderId = MemberId(0), Locality = world.Clubs[club].City, Seat = entry.Seat,
            Principles = new List<string> { entry.Principle }, Provenance = DataProvenance.Fictional
        };
        for (var index = 0; index < entry.Members.Count; index++)
        {
            var member = entry.Members[index];
            if (string.IsNullOrWhiteSpace(member.Name) || member.Born >= world.CurrentDate || member.Born == default
                || !WorldState.IsCurrentMember(member.Status) || !Enum.IsDefined(member.Skill)
                || index == 0 && member.Status != MembershipStatus.Organizer)
                throw new InvalidDataException($"Invalid founding member of {group.Name}.");
            var id = MemberId(index);
            var character = new Character(id, member.Name, member.Born, club)
            {
                Locality = group.Locality, Skills = new HashSet<CharacterSkill> { member.Skill }, Provenance = DataProvenance.Fictional
            };
            world.Characters.Add(id, character);
            group.Members.Add(id, member.Status);
        }
        world.Organizations.Add(group.Id, group);
    }

    private sealed record GroupEntry(int Slot, Guid ClubId, string Name, decimal Cash, GovernanceKind Governance,
        string Seat, string Principle, List<MemberEntry> Members);
    private sealed record MemberEntry(string Name, DateOnly Born, MembershipStatus Status, CharacterSkill Skill);
}
