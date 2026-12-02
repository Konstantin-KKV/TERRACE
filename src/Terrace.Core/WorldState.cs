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
    public List<HistoricalEvent> History { get; } = new();
    public List<FinancialTransaction> Transactions { get; } = new();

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
}
