using System.Diagnostics;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Simulator, Fixture Game) ReportStart(bool joint)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(joint ? Mikhail : Nikita);
        var game = sim.UpcomingPersonalFixtures().First();
        if (joint)
        {
            sim.SetPersonalMode(false);
            sim.ConfirmMatchdayPlan(world.SelectedOrganizationId!.Value,game.Id,MatchdayPlanCatalog.HomeBanner);
            sim.SetPersonalMode(true);
        }
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        return (world,sim,game);
    }

    [Fact]
    public void A_reporter_needs_a_stamp_writes_privately_and_is_paid_once_without_an_office()
    {
        var (world,sim,game) = ReportStart(false);
        var id = game.Id;
        Assert.Equal(PressBlock.Evidence,sim.PreviewDispatch(id,PressDesk.InTheEnd).Block);
        Assert.Throws<InvalidOperationException>(() => sim.DraftDispatch(id,PressDesk.InTheEnd,"Unplayed"));
        sim.AdvanceTo(game.Date.AddDays(1));
        var cash = world.PersonalBalance(Nikita);
        var group = world.Organizations[world.SelectedOrganizationId!.Value].Cash;
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.DraftDispatch(id,PressDesk.InTheEnd,"   "));
        Assert.Throws<InvalidOperationException>(() => sim.DraftDispatch(id,PressDesk.InTheEnd,"A\rB"));
        var draft = sim.DraftDispatch(id,PressDesk.InTheEnd,"A song after the whistle.");
        Assert.Equal(hours - 1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Empty(sim.SignedReports());
        Assert.Null(sim.PublishedNewsItem(world.SelectedOrganizationId.Value,draft.DraftId));
        Assert.DoesNotContain(sim.PersonalHistory(Mikhail), h => h.Id == draft.DraftId);
        Assert.Throws<InvalidOperationException>(() => sim.ShareDispatch(id));
        Assert.Throws<InvalidOperationException>(() => sim.DraftDispatch(id,PressDesk.FinalScore,"A second fee."));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var reporter = new CampaignSimulator(active);
            reporter.FollowPaper(PressDesk.FinalScore,false);
            reporter.PublishDispatch(id);
            Assert.Throws<InvalidOperationException>(() => reporter.PublishDispatch(id));
            Assert.Equal(hours - 3,reporter.PersonalFreeHours(active.CurrentDate));
            Assert.Equal(cash + 7,active.PersonalBalance(Nikita));
            Assert.Equal(group,active.Organizations[active.SelectedOrganizationId!.Value].Cash);
            Assert.Equal(3,active.Career!.Recognition(active).Press);
            Assert.Single(reporter.SignedReports());
            Assert.Empty(reporter.SignedReports(true));
            Assert.Equal(sequence,active.IdentifierSequence);
            reporter.ShareDispatch(id);
            Assert.Throws<InvalidOperationException>(() => reporter.ShareDispatch(id));
            reporter.ClarifyDispatch(id,"The singing began before the whistle.");
            Assert.Throws<InvalidOperationException>(() => reporter.ClarifyDispatch(id,"Rewrite"));
            Assert.Equal(hours - 4,reporter.PersonalFreeHours(active.CurrentDate));
            store.Save(active,path,false,true);
            var loaded = store.Load(path);
            Assert.False(loaded.Career!.Press!.FollowFinalScore);
            var read = new CampaignSimulator(loaded);
            var copy = Assert.Single(read.SignedReports(true));
            Assert.Equal(draft.Copy,copy.Observation);
            Assert.Equal("The singing began before the whistle.",copy.Correction!.Copy);
            Assert.Equal(draft.Citation,copy.Citation);
            Assert.Equal(draft.Result,copy.Result);
            Assert.NotNull(read.PublishedNewsItem(loaded.SelectedOrganizationId!.Value,copy.Result));
            read.AdvanceTo(game.Date.AddDays(2));
            Assert.Null(Assert.Single(read.SignedReports()).Post!.Reply);
            Assert.Single(loaded.Transactions.Where(t => t.Category == "Personal: Match report"));
        });
    }

    [Fact]
    public void Shared_report_produces_a_dated_witness_reply_once_and_preserves_a_later_correction()
    {
        var (world,sim,game) = ReportStart(true);
        sim.AdvanceTo(game.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"Shared colours");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        Assert.Null(Assert.Single(sim.SignedReports()).Post!.Reply);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded = store.Load(path);
            var other = new CampaignSimulator(loaded);
            var tomorrow = game.Date.AddDays(1);
            sim.AdvanceTo(tomorrow);
            other.AdvanceTo(tomorrow);
            var reply = Assert.Single(sim.SignedReports()).Post!.Reply;
            Assert.NotNull(reply);
            Assert.Equal(reply,Assert.Single(other.SignedReports()).Post!.Reply);
            Assert.NotEqual(Mikhail,reply.Reader);
            Assert.True(sim.HasAttended(reply.Reader,game.Id));
            other.ClarifyDispatch(game.Id,"The old banner was missing.");
            other.AdvanceTo(game.Date.AddDays(15));
            store.Save(loaded,path);
            var resumed = new CampaignSimulator(store.Load(path));
            Assert.Equal(reply,Assert.Single(resumed.SignedReports()).Post!.Reply);
            Assert.Single(loaded.History.Where(h => h.Type == PressBook.Replied));
        });
    }

    [Fact]
    public void Private_copy_and_fees_reject_wrong_author_day_stamp_version_fact_link_or_duplicate_payment()
    {
        var (world,sim,game) = ReportStart(false);
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"My first column");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(original)!;
                var entry = root["PersonalCareer"]!["Press"]!["Reports"]![0]!;
                Assert.Equal(42,root["FormatVersion"]!.GetValue<int>());
                change(root,entry);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"] = 40);
            Reject((_,entry) => entry["HomeGoals"] = 44);
            Reject((_,entry) => entry["Filed"] = "2026-07-01");
            Reject((_,entry) => entry["Stamp"] = entry["Result"]!.DeepClone());
            Reject((_,entry) => entry["Reporter"]!["Value"] = Mikhail.Value);
            Reject((_,entry) => entry["Copy"] = "A replacement");
            Reject((root,_) => root["Transactions"]!.AsArray().Last()!["Amount"] = 36m);
            Reject((root,_) => root["Transactions"]!.AsArray().Add(root["Transactions"]!.AsArray().Last()!.DeepClone()));
            Reject((root,_) => root["PersonalCareer"]!["Press"] = null);
            Reject((_,entry) => entry["Published"] = null);
        });
    }

    [Fact]
    public void A_missed_deadline_and_a_short_workday_cannot_be_bypassed_by_reopening_the_desk()
    {
        var (world,sim,game) = ReportStart(false);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.AdvanceTo(game.Date);
        var hours = sim.PersonalFreeHours(game.Date);
        Assert.Equal(1,hours);
        sim.DraftDispatch(game.Id,PressDesk.FinalScore,"A short report");
        Assert.Equal(PressBlock.Time,sim.PreviewDispatch(game.Id,PressDesk.FinalScore).Block);
        Assert.Throws<InvalidOperationException>(() => sim.PublishDispatch(game.Id));
        sim.AdvanceTo(game.Date.AddDays(3));
        Assert.Equal(PressBlock.Late,sim.PreviewDispatch(game.Id,PressDesk.FinalScore).Block);
        Assert.Throws<InvalidOperationException>(() => sim.PublishDispatch(game.Id));
        Assert.Empty(sim.SignedReports());
        Assert.DoesNotContain(world.Transactions,t => t.Category == "Personal: Match report");
    }

    [Fact]
    public void Press_desks_compare_the_same_verified_public_result_without_rewriting_the_feed()
    {
        var (world,sim,game) = ReportStart(false);
        var club = world.Characters[Nikita].ClubAffinity;
        var away = sim.UpcomingPersonalFixtures().First(f => f.AwayClubId == club && f.HomeClubId == game.AwayClubId);
        sim.AdvanceTo(away.Date);
        var result = world.Fixtures.Single(f => f.Id == game.Id).Result!.Value;
        var count = world.History.Count;
        var both = PressEdition.Latest(world,club,null,12).Where(c => c.Fixture.Id == away.Id).ToArray();
        Assert.Equal(2,both.Length);
        Assert.Equal(both[0].Result,both[1].Result);
        Assert.Equal(result.HomeGoals - result.AwayGoals,both.Single(c => c.Desk == PressDesk.InTheEnd).PreviousMargin);
        Assert.Null(both.Single(c => c.Desk == PressDesk.FinalScore).PreviousMargin);
        Assert.False(sim.HasAttended(Nikita,away.Id));
        Assert.Equal(PressBlock.Evidence,sim.PreviewDispatch(away.Id,PressDesk.InTheEnd).Block);
        sim.FollowPaper(PressDesk.FinalScore,false);
        var local = PressEdition.Latest(world,club,world.Career!.Press,1);
        Assert.Equal(both.Single(c => c.Desk == PressDesk.InTheEnd),Assert.Single(local));
        sim.FollowPaper(PressDesk.InTheEnd,false);
        Assert.Empty(PressEdition.Latest(world,club,world.Career.Press));
        Assert.Equal(count,world.History.Count);
        sim.FollowPaper(PressDesk.FinalScore,true);
        Assert.All(PressEdition.Latest(world,club,world.Career.Press),c => Assert.Equal(PressDesk.FinalScore,c.Desk));
    }

    [Fact]
    public void Press_budget_closes_after_two_commissions_and_recovers_as_the_first_fee_expires()
    {
        var (world,sim,first) = ReportStart(false);
        var games = sim.UpcomingPersonalFixtures().Take(3).ToArray();
        sim.BookPersonalTrip(games[1].Id,PersonalTravel.AwayRail);
        var desk = PressDesk.FinalScore;
        foreach (var g in games.Take(2))
        {
            sim.AdvanceTo(g.Date.AddDays(1));
            sim.DraftDispatch(g.Id,desk,"My match");
            sim.PublishDispatch(g.Id);
        }
        var last = games[2];
        sim.BookPersonalTrip(last.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(last.Date);
        Assert.Equal(first.Date.AddDays(PressBook.Cycle),last.Date);
        Assert.Equal(PressBlock.Budget,sim.PreviewDispatch(last.Id,desk).Block);
        Assert.Throws<InvalidOperationException>(() => sim.DraftDispatch(last.Id,desk,"No slot"));
        Assert.Null(sim.PreviewDispatch(last.Id,PressDesk.InTheEnd).Block);
        sim.AdvanceTo(last.Date.AddDays(1));
        Assert.Null(sim.PreviewDispatch(last.Id,desk).Block);
        sim.DraftDispatch(last.Id,desk,"Next edition");
        sim.PublishDispatch(last.Id);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = new CampaignSimulator(store.Load(path));
            Assert.Equal(3,active.SignedReports().Count);
            Assert.Equal(first.Id,Assert.Single(active.SignedReports(offset: 2,limit: 1)).Fixture);
        });
    }

    [Fact]
    public void Press_career_retains_signed_reports_and_bounded_pages_through_five_years()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var club = world.Characters[Nikita].ClubAffinity;
        var end = world.CurrentDate.AddYears(5);
        var work = Stopwatch.StartNew();
        var count = 0;
        while (world.CurrentDate < end)
        {
            if (world.Career!.Health < 78 && sim.PersonalActivityUnavailableReason(PersonalActionKind.Rest) == null)
                sim.DoPersonalActivity(PersonalActionKind.Rest);
            var next = sim.UpcomingPersonalFixtures().FirstOrDefault(f => f.Date < end);
            if (next == null || next.Date.DayNumber - world.CurrentDate.DayNumber > 7)
            {
                sim.AdvanceTo(end.DayNumber - world.CurrentDate.DayNumber > 7 ? world.CurrentDate.AddDays(7) : end);
                continue;
            }
            var offer = sim.PersonalTripOffers(next.Id).FirstOrDefault(o => o.UnavailableReason == null);
            if (offer != null) sim.BookPersonalTrip(next.Id,offer.Travel);
            sim.AdvanceTo(next.Date.AddDays(1));
            if (sim.PreviewDispatch(next.Id,PressDesk.InTheEnd).Block != null
                || sim.PersonalFreeHours(world.CurrentDate) < 3) continue;
            sim.DraftDispatch(next.Id,PressDesk.InTheEnd,$"Column {++count}");
            sim.PublishDispatch(next.Id);
            sim.ShareDispatch(next.Id);
        }
        var campaign = work.Elapsed.TotalMilliseconds;
        Assert.True(count >= 10,$"Bylines {count} in {world.Fixtures.Count} fixtures");
        var original = Assert.Single(sim.SignedReports(true,count - 1));
        Assert.Equal("Column 1",original.Observation);
        var pages = new List<SignedReport>();
        for (var start = 0; start < count; start += 5) pages.AddRange(sim.SignedReports(true,start));
        Assert.Equal(count,pages.Select(p => p.Result).Distinct().Count());
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            work.Restart();
            store.Save(world,path);
            var save = work.Elapsed.TotalMilliseconds;
            work.Restart();
            var active = store.Load(path);
            var load = work.Elapsed.TotalMilliseconds;
            var resumed = new CampaignSimulator(active);
            Assert.Equal(original,Assert.Single(resumed.SignedReports(true,count - 1)));
            Assert.Equal(count,active.Career!.Press!.Reports.Count);
            var subscriptions = active.Career.Press;
            var expected = PressEdition.Latest(world,club,subscriptions,4);
            Assert.Equal(4,expected.Count);
            var clips = PressEdition.Latest(active,club,subscriptions,4);
            Assert.Equal(expected.Select(c => c.Result),clips.Select(c => c.Result));
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            work.Restart();
            for (var n = 0; n < 100; ++n)
                PressEdition.Latest(active,club,subscriptions,4);
            var feed = work.Elapsed.TotalMilliseconds;
            var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            Console.WriteLine($"PRESS_5Y bylines={count} fixtures={active.Fixtures.Count} events={active.History.Count} " +
                $"campaign_ms={campaign:F1} save_ms={save:F1} load_ms={load:F1} bytes={new FileInfo(path).Length} " +
                $"feed100_ms={feed:F2} feed100_allocated_bytes={bytes}");
        });
    }
}
