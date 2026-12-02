using System.Security.Cryptography;
using Terrace.Core;

namespace Terrace.Simulation;

public sealed class CampaignSimulationResult
{
    public DateOnly FinalDate { get; init; }
    public int DaysAdvanced { get; init; }
    public int FixturesResolved { get; init; }
    public decimal TotalMembershipIncome { get; init; }
}

public sealed class CampaignSimulator
{
    private readonly WorldState _world;

    public CampaignSimulator(WorldState world) => _world = world;

    public CampaignSimulationResult AdvanceTo(DateOnly targetDate)
    {
        if (targetDate < _world.CurrentDate) throw new ArgumentOutOfRangeException(nameof(targetDate));

        var start = _world.CurrentDate;
        var fixturesResolved = 0;
        decimal membershipIncome = 0;

        for (var date = start; date < targetDate;)
        {
            date = date.AddDays(1);
            _world.AdvanceDate(date);
            foreach (var fixture in _world.Fixtures.Where(f => f.Date == date && f.Result is null).ToList())
            {
                var resolved = ResolveFixture(fixture);
                var index = _world.Fixtures.IndexOf(fixture);
                _world.Fixtures[index] = resolved;
                _world.History.Add(new HistoricalEvent(EventId.New(), date, "FixtureResult",
                    $"{ClubName(resolved.HomeClubId)} v {ClubName(resolved.AwayClubId)}: {resolved.Result!.Value.HomeGoals}-{resolved.Result!.Value.AwayGoals}",
                    new[] { resolved.Id.Value, resolved.HomeClubId.Value, resolved.AwayClubId.Value }));
                fixturesResolved++;
            }

            if (date.Day == 1)
            {
                foreach (var organization in _world.Organizations.Values.ToList())
                {
                    var members = organization.Members.Count(status => status.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.RegularMember);
                    var income = members * 10m;
                    if (income == 0) continue;

                    var credited = organization with { Cash = organization.Cash + income };
                    _world.Organizations[organization.Id] = credited;
                    _world.Transactions.Add(new FinancialTransaction(Guid.NewGuid(), date, income, "Members", organization.Id.Value.ToString(), "Membership dues"));
                    _world.History.Add(new HistoricalEvent(EventId.New(), date, "MembershipIncome",
                        $"{organization.Name} received {income:0.00} in membership dues.",
                        new[] { organization.Id.Value }));
                    membershipIncome += income;
                }
            }
        }

        _world.AdvanceDate(targetDate);
        return new CampaignSimulationResult
        {
            FinalDate = targetDate,
            DaysAdvanced = targetDate.DayNumber - start.DayNumber,
            FixturesResolved = fixturesResolved,
            TotalMembershipIncome = membershipIncome
        };
    }

    public void RecruitMember(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = GetOrganization(organizationId);
        if (!_world.Characters.TryGetValue(characterId, out var character))
            throw new KeyNotFoundException($"Character {characterId.Value} does not exist.");
        if (character.ClubAffinity != organization.ClubId)
            throw new InvalidOperationException("The character does not support this organization's club.");
        if (_world.Organizations.Values.Any(other => other.Id != organizationId && other.Members.ContainsKey(characterId)))
            throw new InvalidOperationException($"{character.Name} already belongs to another organization.");
        if (organization.Members.ContainsKey(characterId))
            throw new InvalidOperationException($"{character.Name} is already a member of {organization.Name}.");

        organization.Members[characterId] = MembershipStatus.RegularMember;
        _world.History.Add(new HistoricalEvent(EventId.New(), _world.CurrentDate, "MemberRecruited",
            $"{character.Name} joined {organization.Name}.", new[] { characterId.Value, organizationId.Value }));
    }

    public void DecideGovernance(OrganizationId organizationId, GovernanceKind governance)
    {
        if (!Enum.IsDefined(governance)) throw new ArgumentOutOfRangeException(nameof(governance));

        var organization = GetOrganization(organizationId);
        if (organization.Governance == governance)
            throw new InvalidOperationException($"{organization.Name} already uses {governance} governance.");

        _world.Organizations[organizationId] = organization with { Governance = governance };
        _world.History.Add(new HistoricalEvent(EventId.New(), _world.CurrentDate, "GovernanceDecision",
            $"{organization.Name} adopted {governance} governance.", new[] { organizationId.Value }));
    }

    public void Spend(OrganizationId organizationId, decimal amount, string purpose)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Spending amount must be positive.");
        if (string.IsNullOrWhiteSpace(purpose)) throw new ArgumentException("A spending purpose is required.", nameof(purpose));

        var organization = GetOrganization(organizationId);
        if (amount > organization.Cash)
            throw new InvalidOperationException($"{organization.Name} does not have enough funds.");

        _world.Organizations[organizationId] = organization with { Cash = organization.Cash - amount };
        _world.Transactions.Add(new FinancialTransaction(Guid.NewGuid(), _world.CurrentDate, -amount,
            organizationId.Value.ToString(), purpose.Trim(), "Organizational expense"));
        _world.History.Add(new HistoricalEvent(EventId.New(), _world.CurrentDate, "OrganizationalExpense",
            $"{organization.Name} spent {amount:0.00} on {purpose.Trim()}.", new[] { organizationId.Value }));
    }

    private Fixture ResolveFixture(Fixture fixture)
    {
        var seedBytes = SHA256.HashData(BitConverter.GetBytes(_world.RandomSeed).Concat(fixture.Id.Value.ToByteArray()).ToArray());
        var random = new Random(BitConverter.ToInt32(seedBytes, 0));
        return fixture with { Result = (random.Next(0, 5), random.Next(0, 5)) };
    }

    private Organization GetOrganization(OrganizationId organizationId)
    {
        return _world.Organizations.TryGetValue(organizationId, out var organization)
            ? organization
            : throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");
    }

    private string ClubName(ClubId id) => _world.Clubs.TryGetValue(id, out var club) ? club.Name : id.Value.ToString();
}
