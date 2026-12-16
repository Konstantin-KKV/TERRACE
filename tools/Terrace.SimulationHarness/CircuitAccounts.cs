using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class CircuitAccounts
{
    // Generate independent test fixtures in their own empty output directory.
    public static int Run(string directory,int seed)
    {
        if (Path.Exists(directory)) return 1;
        Directory.CreateDirectory(directory);
        foreach (var key in new[]{"rhine","danube","editor-a","editor-b","linked","coast"})
        {
            var world=key switch
            {
                "coast"=>CircuitStarts.Create(seed,false,RegionalCircuitCampaign.CustomsHouseStand),
                "editor-a" or "editor-b"=>SandboxFactory.Create(SandboxFactory.Example() with
                    {StartCountry=key=="editor-a"?9001:9002,StartEnd=2},seed),
                "linked"=>CircuitStarts.CreateLinked(seed,CircuitStarts.CountryOptions(CircuitStarts.Germany).Last().Group),
                _=>CircuitStarts.CreateCountry(key=="rhine"?CircuitStarts.Germany:CircuitStarts.Serbia,seed,null)
            };
            var group=world.SelectedOrganizationId!.Value;
            var club=world.Organizations[group].ClubId;
            var game=CampaignSimulator.ForLivePilot(world);
            var opening=world.Organizations[group].Cash;
            var first=world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Date>world.CurrentDate &&
                f.HomeClubId==club).MinBy(f=>f.Date)!;
            var invoice=game.ConfirmMatchdayPlan(group,first.Id,MatchdayPlanCatalog.HomeBanner);
            game.AdvanceTo(first.Date);
            game.HoldFundraiser(group,BranchPolicy.LocalBanner);
            var claim=game.MatchGrants(group).SingleOrDefault();
            if (claim!=null) game.SettleMatchGrant(claim);
            var crowd=world.MatchdayPlans.Single(p=>p.Id==invoice.Id).Outcome!.Attendance;
            var rate=world.MonthlyDues(world.Organizations[group],world.CurrentDate);
            var review=new DateOnly(2029,6,30);
            game.AdvanceTo(review);
            int CountYears() => world.Seasons.Count(s=>s.IsComplete && s.Participants.Contains(club));
            var store=new JsonCampaignStore();
            var path=Path.Combine(directory,key+".json");
            store.Save(world,path);
            world=store.Load(path);
            game=CampaignSimulator.ForLivePilot(world);
            var forecast=game.DuesCovered(group,review.AddDays(1));
            var reserve=game.DuesPlan(group,review.AddDays(1));
            var atReview=world.Organizations[group].Cash;
            var eligible=game.RegionalDuesReview(group);
            var years=CountYears();
            game.AdvanceTo(review.AddYears(1));
            var suspended=world.History.Where(h=>h.Type==AssociationMinute.DuesBreak && h.RelatedEntityIds.Contains(group.Value)).ToList();
            var dues=world.Transactions.Where(t=>t.Category=="Membership dues" && t.Destination==group.Value.ToString() && t.Date>review).Sum(t=>t.Amount);
            Console.WriteLine($"CIRCUIT {key} seed={seed} first={first.Date:yyyy-MM-dd} paid={invoice.Cost} people={crowd} recover={claim?.Amount} opening={opening} rate={rate} seasons={years} eligible={eligible} floor={reserve.Floor} pause={reserve.PauseAt} covered={forecast} at_review={atReview} next_dues={dues} final={world.Organizations[group].Cash} suspended={suspended.Count} first_pause={suspended.FirstOrDefault()?.Date:yyyy-MM-dd}");
        }
        return 0;
    }
}
