using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

var mode = args.SingleOrDefault() ?? "--month";
var world = CampaignFactory.CreateNewCampaign();
var targetDate = mode switch
{
    "--month" => world.CurrentDate.AddMonths(1),
    "--year" => world.CurrentDate.AddYears(1),
    _ => throw new ArgumentException("Choose exactly one baseline: --month or --year.")
};

var result = new CampaignSimulator(world).AdvanceTo(targetDate);
Console.WriteLine($"TERRACE deterministic harness ({mode}): {world.CurrentDate:yyyy-MM-dd}; seed={world.RandomSeed}");
Console.WriteLine($"Days={result.DaysAdvanced}; fixtures={result.FixturesResolved}; membershipIncome={result.TotalMembershipIncome:0.00}");
Console.WriteLine($"Events={result.EventsTriggered} triggered/{result.EventsResolved} resolved; relationships={world.Relationships.Count}; memories={world.Memories.Count}");
Console.WriteLine($"Organizations={world.Organizations.Count}; history={world.History.Count}; transactions={world.Transactions.Count}");
foreach (var organization in world.Organizations.Values.OrderBy(organization => organization.Id.Value))
{
    var leaderName = organization.LeaderId is { } id && world.Characters.TryGetValue(id, out var leader) ? leader.Name : "(none)";
    Console.WriteLine($"{organization.Name}: cash={organization.Cash:0.00}; members={organization.Members.Count}; leader={leaderName}; confidence={organization.LeadershipConfidence}");
}
foreach (var fixture in world.Fixtures.OrderBy(fixture => fixture.Date))
    Console.WriteLine($"Fixture {fixture.Date:yyyy-MM-dd}: {fixture.Result?.HomeGoals}-{fixture.Result?.AwayGoals}");
foreach (var triggeredEvent in world.TriggeredEvents.OrderBy(e => e.TriggeredOn).ThenBy(e => e.Id.Value))
    Console.WriteLine($"Event {triggeredEvent.TriggeredOn:yyyy-MM-dd}: {triggeredEvent.DefinitionId.Value} -> {triggeredEvent.SelectedChoiceId}");
