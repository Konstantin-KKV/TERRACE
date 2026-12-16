using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Game,OrganizationId Group) FailedBid(int visits,int seed)
    {
        var (world,game,group)=TransferDesk(seed);
        var trust=game.SubmitTrust(game.ConsultTrust(group,false)!);
        game.RequestSupporterCredentials(group);
        game.BeginPersonalCareer(Mikhail);
        if (visits>0) game.BookPersonalTrip(trust.Fixture,PersonalTravel.HomeTicket);
        game.SetPersonalMode(false);
        game.ConfirmMatchdayPlan(group,trust.Fixture,MatchdayPlanCatalog.HomeBanner);
        game.AdvanceTo(trust.Match);
        Assert.Equal(0m,game.LicenceContribution(world.ClubTransitions.Single()));
        game.AdvanceTo(trust.Hearing());
        Assert.Equal(TrustDecision.Shortfall,world.ClubTrust!.Ruling!.Decision);
        for (int i=1;i<visits;i++)
        {
            game.SetPersonalMode(true);
            Fixture? Next()=>game.UpcomingPersonalFixtures().FirstOrDefault(f=>f.HomeClubId==trust.Club && f.Kind==FootballFixtureKind.Club);
            if (Next()==null) game.AdvanceTo(game.UpcomingPersonalFixtures().Last().Date.AddDays(1));
            var next=Next()!;
            Assert.NotNull(next);
            game.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
            Assert.Equal(Math.Min(3,i)*10m,game.LicenceContribution(world.ClubTransitions.Single()));
            game.AdvanceTo(next.Date);
            game.SetPersonalMode(false);
        }
        return (world,game,group);
    }

    [Theory]
    [InlineData(0,99)]
    [InlineData(1,99)]
    [InlineData(1,2026)]
    [InlineData(2,2026)]
    [InlineData(4,99)]
    public void Settled_home_admissions_can_close_the_gap_without_billing_a_fan_twice(int visits,int seed)
    {
        var (world,game,group)=FailedBid(visits,seed);
        var cash=world.PersonalBalance(Mikhail);
        var grant=10m*Math.Min(3,visits);
        var due=35-grant;
        Assert.Equal(grant,game.LicenceContribution(world.ClubTransitions.Single()));
        decimal left=seed==2026 ? 60 : 0;
        game.Spend(group,world.Organizations[group].Cash-due-left,"Prior commitments");
        var today=world.CurrentDate;
        game.RequestFederationReview(group);
        Assert.Throws<InvalidOperationException>(()=>game.RequestFederationReview(group));
        var review=world.ClubTransitions.Single().Federation!;
        Assert.Equal(grant,review.Gate?.Amount()??0m);
        Assert.Equal(left,world.Organizations[group].Cash);
        Assert.Equal(cash,world.PersonalBalance(Mikhail));
        Assert.Equal(-due,world.Transactions.Single(t=>t.Id==review.TransactionId).Amount);
        Assert.Equal(-grant,world.Transactions.Where(t=>t.Category==GateContribution.Category).Sum(t=>t.Amount));
        Assert.Equal(visits,world.Transactions.Count(t=>t.Category=="Personal: Home ticket"));
        var publicReport=world.History.Single(e=>e.Id==review.SubmissionId);
        Assert.DoesNotContain(Mikhail.Value,publicReport.RelatedEntityIds);
        Assert.DoesNotContain(world.Career!.Trips,t=>publicReport.RelatedEntityIds.Contains(t.TransactionId));
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path,compress:true);
            var active=store.Load(path);
            var run=CampaignSimulator.ForLivePilot(active);
            var club=world.ClubTrust!.Club;
            run.AdvanceTo(today.AddDays(1));
            Assert.True(active.ClubCompetitionSuspended(club,active.CurrentDate));
            run.AdvanceTo(today.AddDays(2));
            Assert.False(active.ClubCompetitionSuspended(club,active.CurrentDate));
            Assert.Equal(TrustDecision.Shortfall,active.ClubTrust!.Ruling!.Decision);
            Assert.False(active.TrustCleared(active.ClubTransitions.Single(),active.CurrentDate));
            Assert.Equal(grant,run.LicenceContribution(active.ClubTransitions.Single()));
            var reason=run.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).UnavailableReason;
            if (left==0) Assert.Contains("60.00",reason);
            else Assert.Null(reason);
            store.Save(active,path);
            Assert.Equal(review.SubmissionId,store.Load(path).ClubTransitions.Single().Federation!.SubmissionId);
        });
    }

    [Fact]
    public void Ticket_cash_cannot_be_substituted_reused_or_claimed_at_a_lower_format()
    {
        var (world,sim,group)=FailedBid(1,99);
        sim.RequestFederationReview(group);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Duplicate","Unpaid","Ruling","Missing","Amount","Source","Destination","Admission"})
            {
                var j=JsonNode.Parse(original)!;
                var filing=j["ClubTransitions"]![0]!["Federation"]!;
                var grant=filing["Gate"]!;
                var ledger=j["Transactions"]!.AsArray();
                var payment=ledger.Single(t=>t!["Category"]!.GetValue<string>()==GateContribution.Category)!;
                switch(field)
                {
                    case "Format": j["FormatVersion"]=102;break;
                    case "Duplicate":grant["Admissions"]!.AsArray().Add(grant["Admissions"]![0]!.DeepClone());break;
                    case "Unpaid":grant["Admissions"]![0]=Guid.Empty;break;
                    case "Ruling":grant["Ruling"]!["Value"]=Guid.Empty;break;
                    case "Missing":filing["Gate"]=null;break;
                    case "Amount":payment[field]=-11;break;
                    case "Admission":ledger.Single(t=>t!["Category"]!.GetValue<string>()=="Personal: Home ticket")!["Destination"]="Different";break;
                    default:payment[field]="Different";break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
