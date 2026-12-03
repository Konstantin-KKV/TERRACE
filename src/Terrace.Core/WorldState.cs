using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public sealed class WorldState
{
    public DateOnly CurrentDate { get; private set; }
    public int RandomSeed { get; }
    public OrganizationId? SelectedOrganizationId { get; private set; }
    public Dictionary<OrganizationId, Organization> Organizations { get; } = new();
    public Dictionary<CharacterId, Character> Characters { get; } = new();
    public Dictionary<ClubId, FootballClub> Clubs { get; } = new();
    public List<Fixture> Fixtures { get; } = new();
    public List<Relationship> Relationships { get; } = new();
    public List<PersonalMemory> Memories { get; } = new();
    public List<HistoricalEvent> History { get; } = new();
    public List<FinancialTransaction> Transactions { get; } = new();
    public Dictionary<EventDefinitionId, EventDefinition> EventDefinitions { get; } = new();
    public List<TriggeredEvent> TriggeredEvents { get; } = new();
    public List<MatchdayPlan> MatchdayPlans { get; } = new();
    public long IdentifierSequence { get; private set; }

    public WorldState(DateOnly startDate, int randomSeed)
    {
        CurrentDate = startDate;
        RandomSeed = randomSeed;
    }

    public void AdvanceDate(DateOnly date)
    {
        if (date < CurrentDate) throw new ArgumentOutOfRangeException(nameof(date));
        CurrentDate = date;
    }

    public void SelectOrganization(OrganizationId organizationId)
    {
        if (!Organizations.ContainsKey(organizationId))
            throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");

        SelectedOrganizationId = organizationId;
    }

    public Guid NextDeterministicGuid()
    {
        var material = Encoding.UTF8.GetBytes($"{RandomSeed}:{IdentifierSequence++}");
        return new Guid(SHA256.HashData(material).AsSpan(0, 16));
    }

    public void RestoreIdentifierSequence(long sequence)
    {
        if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        IdentifierSequence = sequence;
    }

    public IReadOnlyList<OrganizationFaction> DeriveFactions(OrganizationId organizationId)
    {
        if (!Organizations.TryGetValue(organizationId, out var organization))
            throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");

        var factions = new List<OrganizationFaction>();
        foreach (var skill in Enum.GetValues<CharacterSkill>())
        {
            var members = organization.Members
                .Where(entry => IsCurrentMember(entry.Value)
                    && Characters.TryGetValue(entry.Key, out var character)
                    && character.Skills.Contains(skill))
                .Select(entry => entry.Key)
                .OrderBy(id => id.Value)
                .ToArray();
            if (members.Length >= 2)
                factions.Add(new OrganizationFaction(organizationId, OrganizationFactionKind.Skill, skill, members));
        }

        AddRoleFaction(MembershipStatus.Organizer, OrganizationFactionKind.Organizers);
        AddRoleFaction(MembershipStatus.Veteran, OrganizationFactionKind.Veterans);
        return factions;

        void AddRoleFaction(MembershipStatus status, OrganizationFactionKind kind)
        {
            var members = organization.Members
                .Where(entry => entry.Value == status)
                .Select(entry => entry.Key)
                .OrderBy(id => id.Value)
                .ToArray();
            if (members.Length >= 2)
                factions.Add(new OrganizationFaction(organizationId, kind, null, members));
        }
    }

    public static bool IsCurrentMember(MembershipStatus status) =>
        status is MembershipStatus.Candidate or MembershipStatus.NewMember or MembershipStatus.RegularMember
            or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran
            or MembershipStatus.InactiveMember;
}
