using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void ScoreDesk_two_remote_briefs_can_lead_to_paid_copy_work_without_stamps_or_group_money(int seed)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita,CareerOpening.Trainee);
        var career=world.Career!;
        var owner=world.SelectedOrganizationId!.Value;
        var games=sim.UpcomingPersonalFixtures().Where(f=>f.Kind==FootballFixtureKind.Club &&
            f.AwayClubId==world.Characters[Nikita].ClubAffinity).Take(2).ToArray();
        Assert.Equal(2,games.Length);
        sim.DoPersonalActivity(PersonalActionKind.Study);
        Assert.All(sim.PersonalTripOffers(games[0].Id),o=>
        {
            Assert.NotNull(o.UnavailableReason);
            Assert.True(world.PersonalBalance(Nikita)<o.Cost);
        });
        if(seed==99) SavePriorities(world,"poor");
        foreach(var game in games)
        {
            if(game==games[1])
            {
                sim.AdvanceTo(game.Date.AddDays(-6));
                if(seed==99) SavePriorities(world,"desk");
            }
            var available=sim.PersonalFreeHours(game.Date);
            var prior=(world.Transactions.Count,world.Organizations[owner].Cash,world.PersonalBalance(Nikita));
            sim.CommitPersonalAwayDay(game.Id,AwayDayChoice.ScoreDesk);
            Assert.Equal(available-2,sim.PersonalFreeHours(game.Date));
            Assert.Empty(sim.PersonalAwayOffers(game.Id));
            Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(game.Id,PersonalTravel.AwayRail));
            Assert.Equal(prior,(world.Transactions.Count,world.Organizations[owner].Cash,world.PersonalBalance(Nikita)));
            Assert.Equal(PostBlock.Training,sim.PreviewCivilPost(CivilJob.CopyDesk).Block);
            sim.AdvanceTo(game.Date);
            var report=career.AwayDays!.Single(d=>d.Fixture==game.Id);
            Assert.Equal(AwayDayResult.FiledScore,report.Result);
            Assert.Null(report.Wage);
            var history=world.History.Single(e=>e.Id==report.Outcome);
            Assert.Empty(history.RestrictedTo!);
            var source=world.History.Single(e=>e.Type=="FixtureResult" && e.RelatedEntityIds.Contains(game.Id.Value));
            Assert.Contains(source.Id.Value,history.RelatedEntityIds);
            Assert.DoesNotContain(world.PassportStamps,s=>s.CharacterId==Nikita && s.FixtureId==game.Id);
            Assert.Equal(0,sim.CareerPractice().CompletedAwayTrips);
            Assert.Equal(PostBlock.Training,sim.PreviewCivilPost(CivilJob.CopyDesk).Block);
            Assert.Null(CivilPosting.Qualify(CivilJob.CopyDesk,game.Date,career.InterestExamples(),[]));
            sim.AdvanceTo(game.Date.AddDays(1));
            if(game==games[0]) Assert.Null(CivilPosting.Qualify(CivilJob.CopyDesk,world.CurrentDate,career.InterestExamples(),[]));
            else
            {
                Assert.NotNull(CivilPosting.Qualify(CivilJob.CopyDesk,world.CurrentDate,career.InterestExamples(),[]));
                Assert.Equal(PostBlock.Training,sim.PreviewCivilPost(CivilJob.CopyDesk).Block);
                sim.AdvanceTo(game.Date.AddDays(8));
            }
        }
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var active=store.Load(path);
            var copy=CampaignSimulator.ForLivePilot(active);
            var post=copy.PreviewCivilPost(CivilJob.CopyDesk);
            Assert.Null(post.Block);
            var contract=copy.SignCivilPost(post);
            Assert.Equal(career.AwayDays!.Select(d=>d.Outcome!.Value),new[]{contract.Work!.First.Source,contract.Work.Latest.Source});
            copy.AdvanceTo(contract.First.AddDays(7));
            var payroll=active.Transactions.Where(t=>t.Date==active.CurrentDate && t.Category=="Personal: Weekly pay");
            Assert.Equal(post.Pay,Assert.Single(payroll).Amount);
            store.Save(active,path);
            Assert.Equal(contract,store.Load(path).Career!.Postings!.Last());
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(245,json["FormatVersion"]!.GetValue<int>());
            var record=json["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()=="PersonalAwayFiledScore")!;
            record["RelatedEntityIds"]!.AsArray().RemoveAt(3);
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        });
    }
}
