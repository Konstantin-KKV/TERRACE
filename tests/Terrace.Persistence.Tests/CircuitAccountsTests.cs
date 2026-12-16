using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;
using static Terrace.Core.AssociationMinute;

namespace Terrace.Persistence.Tests;

public sealed class CircuitAccountsTests
{
    [Theory]
    [InlineData("danube",8240,4500,3)]
    [InlineData("rhine",8320,6000,4)]
    [InlineData("linked",8320,4500,3)]
    [InlineData("canal",8000,3000,2)]
    [InlineData("mar",10000,3000,2)]
    public void Actual_regional_starts_charge_for_their_first_home_display_and_count_only_their_own_seasons(
        string key,int gross,int donated,int spectators)
    {
        const int seed=99;
        var editor=key is "canal" or "mar";
        var world=key switch
        {
            "canal" or "mar"=>SandboxFactory.Create(SandboxFactory.Example() with
                {StartCountry=key=="canal"?9001:9002,StartEnd=2},seed),
            "linked"=>CircuitStarts.CreateLinked(seed,CircuitStarts.CountryOptions(CircuitStarts.Germany).Last().Group),
            _=>CircuitStarts.CreateCountry(key=="rhine"?CircuitStarts.Germany:CircuitStarts.Serbia,seed,null)
        };
        var id=world.SelectedOrganizationId!.Value;
        var club=world.Organizations[id].ClubId;
        var game=CampaignSimulator.ForLivePilot(world);
        var match=world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Date>world.CurrentDate &&
            f.HomeClubId==club).MinBy(f=>f.Date)!;
        var order=game.ConfirmMatchdayPlan(id,match.Id,MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(gross/100m,order.Cost);
        game.AdvanceTo(match.Date);
        Assert.Equal(spectators,world.MatchdayPlans.Single(p=>p.Id==order.Id).Outcome!.Attendance);
        game.HoldFundraiser(id,BranchPolicy.LocalBanner);
        var claim=Assert.Single(game.MatchGrants(id));
        Assert.Equal(donated/100m,claim.Amount);
        game.SettleMatchGrant(claim);
        Assert.Equal((gross-donated)/100m,game.DuesPlan(id,match.Date.AddDays(1)).AnnualWork);

        var review=editor?new DateOnly(2028,10,1):new DateOnly(2029,6,1);
        game.AdvanceTo(review.AddMonths(-1));
        Assert.False(game.RegionalDuesReview(id));
        Assert.Equal(2,world.Seasons.Count(s=>s.IsComplete && s.Participants.Contains(club)));
        var last=world.Organizations[id].Cash;
        game.AdvanceTo(review);
        var history=world.Seasons.Where(s=>s.IsComplete && s.Participants.Contains(club)).ToList();
        Assert.Equal(3,history.Count);
        if (key=="danube")
        {
            Assert.NotEqual(history[0].CompetitionId,history[1].CompetitionId);
            Assert.Equal(history[0].CompetitionId,history[2].CompetitionId);
        }
        Assert.True(game.RegionalDuesReview(id));
        Assert.True(game.DuesCovered(id,review));
        Assert.Equal(last,world.Organizations[id].Cash);
        Assert.All(world.Organizations.Keys.Where(other=>other!=id),other=>Assert.False(game.RegionalDuesReview(other)));
        var path=Path.Join(Path.GetTempPath(),$"terrace-fund-{Guid.NewGuid():N}.json");
        try
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var next=store.Load(path);
            var actor=CampaignSimulator.ForLivePilot(next);
            var atMonth=review.AddMonths(1);
            actor.AdvanceTo(atMonth);
            Assert.Equal(last,next.Organizations[id].Cash);
            var pause=Assert.Single(next.History,h=>h.Type==DuesBreak && h.RelatedEntityIds.Contains(id.Value));
            Assert.Equal(review,pause.Date);
            Assert.Equal(id,Assert.Single(pause.RestrictedTo!));
            var limit=actor.DuesPlan(id,atMonth).Floor;
            actor.Spend(id,last-limit+1m,"Club anniversary");
            actor.AdvanceTo(atMonth.AddMonths(1));
            Assert.Single(next.History,h=>h.Type==DuesReturn && h.RelatedEntityIds.Contains(id.Value));
            var amount=Assert.Single(next.Transactions,t=>t.Date>=review && t.Destination==id.Value.ToString() &&
                t.Category=="Membership dues").Amount;
            Assert.Equal(limit-1+amount,next.Organizations[id].Cash);
            Assert.Single(next.History,h=>h.Type==MatchGrant.Evidence && h.RelatedEntityIds.Contains(id.Value));
        }
        finally { File.Delete(path); }
    }
}
