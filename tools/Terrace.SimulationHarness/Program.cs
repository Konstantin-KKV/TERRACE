using Terrace.Core;
using Terrace.Simulation;

var world = new WorldState(new DateOnly(2026, 7, 1), 2026);
var clubA = new FootballClub(ClubId.New(), "Red Stars", "Moscow");
var clubB = new FootballClub(ClubId.New(), "White Borough", "Saint Petersburg");
world.Clubs[clubA.Id] = clubA;
world.Clubs[clubB.Id] = clubB;

var organization = new Organization(OrganizationId.New(), "North Stand Collective", clubA.Id, 1000m, GovernanceKind.Democratic);
world.Organizations[organization.Id] = organization;

for (var i = 0; i < 12; i++)
{
    var characterId = CharacterId.New();
    world.Characters[characterId] = new Character(characterId, $"Fictional Supporter {i + 1}", new DateOnly(1980 + (i % 24), 3, 10), i % 2 == 0 ? clubA.Id : clubB.Id);
}

world.Fixtures.Add(new Fixture(FixtureId.New(), clubA.Id, clubB.Id, new DateOnly(2026, 7, 3)));
world.Fixtures.Add(new Fixture(FixtureId.New(), clubB.Id, clubA.Id, new DateOnly(2026, 7, 24)));

foreach (var characterId in world.Characters.Keys.Take(4))
    organization.Members[characterId] = MembershipStatus.ActiveMember;

var result = new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 8, 1));
Console.WriteLine($"TERRACE headless pilot: {world.CurrentDate:yyyy-MM-dd}");
Console.WriteLine($"Days={result.DaysAdvanced}; fixtures={result.FixturesResolved}; recruits={result.MembersRecruited}; membershipIncome={result.TotalMembershipIncome:0.00}");
Console.WriteLine($"History records={world.History.Count}; transactions={world.Transactions.Count}");
foreach (var fixture in world.Fixtures)
    Console.WriteLine($"Fixture {fixture.Date:yyyy-MM-dd}: {fixture.Result!.Value.HomeGoals}-{fixture.Result!.Value.AwayGoals}");
