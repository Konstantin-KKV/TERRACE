using System.Security.Cryptography;
using Terrace.Core;

namespace Terrace.Simulation;

public sealed class CampaignSimulationResult
{
    public DateOnly FinalDate { get; init; }
    public int DaysAdvanced { get; init; }
    public int FixturesResolved { get; init; }
    public int MembersRecruited { get; init; }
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
        var recruited = 0;
        decimal membershipIncome = 0;

        for (var date = start; date < targetDate; date = date.AddDays(1))
        {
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
                foreach (var organization in _world.Organizations.Values)
                {
                    var members = organization.Members.Count(status => status.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.RegularMember);
                    var income = members * 10m;
                    _world.Transactions.Add(new FinancialTransaction(Guid.NewGuid(), date, income, "Members", organization.Id.Value.ToString(), "Membership dues"));
                    membershipIncome += income;
                }
            }

            if (date.DayOfWeek == DayOfWeek.Monday)
            {
                recruited += ProcessMemberOnboarding(date);
            }
        }

        _world.AdvanceDate(targetDate);
        return new CampaignSimulationResult
        {
            FinalDate = targetDate,
            DaysAdvanced = targetDate.DayNumber - start.DayNumber,
            FixturesResolved = fixturesResolved,
            MembersRecruited = recruited,
            TotalMembershipIncome = membershipIncome
        };
    }

    private Fixture ResolveFixture(Fixture fixture)
    {
        var seedBytes = SHA256.HashData(BitConverter.GetBytes(_world.RandomSeed).Concat(BitConverter.GetBytes(fixture.Id.Value.GetHashCode())).ToArray());
        var random = new Random(BitConverter.ToInt32(seedBytes, 0));
        return fixture with { Result = (random.Next(0, 5), random.Next(0, 5)) };
    }

    private int ProcessMemberOnboarding(DateOnly date)
    {
        var recruits = 0;
        foreach (var organization in _world.Organizations.Values.ToList())
        {
            var candidate = _world.Characters.Values.FirstOrDefault(c => !organization.Members.ContainsKey(c.Id));
            if (candidate is null) continue;
            organization.Members[candidate.Id] = MembershipStatus.RegularMember;
            _world.History.Add(new HistoricalEvent(EventId.New(), date, "MemberRecruited",
                $"{candidate.Name} joined {organization.Name}.", new[] { candidate.Id.Value, organization.Id.Value }));
            recruits++;
        }
        return recruits;
    }

    private string ClubName(ClubId id) => _world.Clubs.TryGetValue(id, out var club) ? club.Name : id.Value.ToString();
}
