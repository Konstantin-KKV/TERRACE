using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static CountryId FictionalPilot => PilotWorldGeography.DomesticCountry;

    private static WorldState CivicSave(WorldState world)
    {
        WorldState? restored = null;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            restored = store.Load(path);
            Assert.Equal(world.CivicLife,restored.CivicLife);
            Assert.Equal(world.IdentifierSequence,restored.IdentifierSequence);
        });
        return restored!;
    }

    [Fact]
    public void CivicLife_fifty_years_keep_independent_histories_and_association_reviews()
    {
        var series = new HashSet<string>();
        var beginnings = new HashSet<DateOnly?>();
        var events = new HashSet<PublicChange>();
        foreach (var seed in new[]{0,7,23,99,2026})
        {
            var world = CivicPilot.Create(seed);
            var run = CampaignSimulator.ForLivePilot(world);
            var group = world.SelectedOrganizationId!.Value;
            run.FollowClubTransition(group);
            run.AdvanceTo(new DateOnly(2076,7,1));
            var papers = world.CivicLife.Where(r => r.Country == FictionalPilot).ToArray();
            Assert.Equal(51,papers.Length);
            Assert.Equal(102,world.CivicLife.Count);
            events.UnionWith(papers.Select(p => p.Change));
            beginnings.Add(papers.FirstOrDefault(p => p.Change == PublicChange.NewTerm)?.On);
            var reviews = world.ClubTransitions.Single().AccessReviews!;
            foreach (var inquiry in reviews)
            {
                var basis = world.CivicOn(FictionalPilot,inquiry.OpenedOn)!;
                Assert.Equal(basis.Record.Value,world.History.Single(h => h.Id == inquiry.Record).RelatedEntityIds.Last());
            }
            series.Add(string.Join(",",papers.Select(p => p.Change)));
            foreach (var year in new[]{10,25,50})
            {
                var period = papers.Take(year+1).ToArray();
                var last = period.Last();
                var first = period.FirstOrDefault(r => r.Change == PublicChange.NewTerm);
                var count = reviews.Count(r => r.Decision?.EffectiveOn <= new DateOnly(2026+year,7,1));
                Console.WriteLine($"CIVIC {seed} {year} {first?.On.Year} {last.Cabinet-1} {last.Priority()} {last.Stability} {last.Mood.Trust} {count}");
            }
            if (seed == 99)
            {
                var restored = CivicSave(world);
                Assert.Equal(reviews.Select(h => h.Decision),restored.ClubTransitions.Single().AccessReviews!.Select(h => h.Decision));
            }
        }
        Assert.Equal(5,series.Count);
        Assert.True(beginnings.Count >= 3);
        Assert.Contains(PublicChange.Caretaker,events);
        Assert.Contains(PublicChange.OpeningUp,events);
        Assert.Contains(PublicChange.Tightening,events);
        Assert.Contains(PublicChange.Continuity,events);
    }

    [Fact]
    public void CivicLife_club_terms_apply_only_after_the_effective_date_to_a_real_booking()
    {
        static (WorldState World,int Attendance) Visit(int seed,bool civic)
        {
            var world = civic ? CivicPilot.Create(seed) : CampaignFactory.CreateNewCampaign(seed);
            var sim = CampaignSimulator.ForLivePilot(world);
            var group = world.SelectedOrganizationId!.Value;
            var transfer = sim.FollowClubTransition(group);
            var opening = transfer.AccessReviews!.Single();
            sim.AdvanceTo(opening.DecisionOn);
            var ruling = world.ClubTransitions.Single().AccessReviews!.Single().Decision!;
            var game = sim.UpcomingMatchdays(group).First(f => f.HomeClubId == transfer.ClubId && f.Date > ruling.EffectiveOn);
            Assert.NotNull(world.StadiumIdentificationOn(game with { Date = ruling.EffectiveOn.AddDays(-1) }));
            sim.AdvanceTo(ruling.EffectiveOn);
            if (sim.MatchdayPlanUnavailableReason(group,game.Id,MatchdayPlanCatalog.HomeBanner) is { } reason)
            {
                Assert.Contains("Fan ID",reason);
                Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.HomeBanner));
                sim.AdvanceTo(game.Date);
                return (world,0);
            }
            sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.HomeBanner);
            sim.AdvanceTo(game.Date);
            return (world,world.MatchdayPlans.Single(p => p.OrganizationId == group && p.FixtureId == game.Id).Outcome!.Attendance);
        }
        var original = Visit(2,false);
        var configured = Visit(2,true);
        Assert.Equal(0,original.Attendance);
        Assert.Equal(2,configured.Attendance);
        Assert.Equal(PublicPriority.Consultation,configured.World.CivicLife.First().Priority());
        Assert.Equal(AccessScope.Ground,original.World.ClubTransitions.Single().AccessReviews!.Single().Decision!.After);
        Assert.Equal(AccessScope.Repealed,configured.World.ClubTransitions.Single().AccessReviews!.Single().Decision!.After);
        Assert.Empty(CivicSave(original.World).CivicLife);
        var active = CivicSave(configured.World);
        var group = active.SelectedOrganizationId!.Value;
        var paid = Assert.Single(active.MatchdayPlans.Where(p => p.OrganizationId == group));
        Assert.True(paid.Cost > 0);
        Assert.Equal(2,paid.Outcome!.Attendance);
    }

    [Fact]
    public void CivicLife_three_charters_change_distributions_without_scripted_end_dates()
    {
        var totals = new List<int>();
        foreach (var pace in Enum.GetValues<AccessClimate>())
        {
            int changes = 0, same = 0, pending = 0, reversals = 0;
            foreach (var seed in Enumerable.Range(0,128))
            {
                var report = NationalInstitutionalProfile.Opening(FictionalPilot,new DateOnly(2026,7,1),seed,pace);
                int direction = 0;
                for (int year=2026;year<2076;year++)
                {
                    var next = report.Review(seed,new DateOnly(year,10,1),new(0,0,0,0,0,0));
                    int step = Math.Sign(next.Consultation-report.Consultation);
                    if (direction*step < 0) reversals++;
                    if (step != 0) direction = step;
                    if (next.Change == PublicChange.Caretaker) pending++;
                    report = next;
                }
                changes += report.Cabinet-1;
                if (report.Cabinet == 1) same++;
            }
            Console.WriteLine($"PACE {pace} {changes} {same} {pending} {reversals}");
            Assert.True(pending > 0 && reversals > 0);
            if (pace == AccessClimate.Deliberate) Assert.True(same > 0);
            totals.Add(changes);
        }
        Assert.True(totals[0] < totals[1] && totals[1] < totals[2]);
    }

    [Fact]
    public void CivicLife_runs_without_football_hearings_and_does_not_spend_or_draw_for_teams()
    {
        var world = CivicPilot.Create(23,AccessClimate.Volatile);
        var control = CampaignFactory.CreateNewCampaign(23);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2031,7,1));
        CampaignSimulator.ForLivePilot(control).AdvanceTo(world.CurrentDate);
        Assert.Empty(world.ClubTransitions);
        Assert.Equal(12,world.CivicLife.Count);
        Assert.Empty(control.CivicLife);
        Assert.Equal(control.IdentifierSequence,world.IdentifierSequence);
        Assert.Equal(control.Transactions,world.Transactions);
        Assert.Equal(control.Fixtures.Select(f => f.Result),world.Fixtures.Select(f => f.Result));
        Assert.All(world.CivicLife,r =>
        {
            Assert.Equal(AccessClimate.Volatile,r.Charter.Pace);
            foreach (var reader in world.Organizations.Keys) Assert.Equal(r.Announcement().Description,sim.HistoryTextFor(r.Record,reader));
        });
        CivicSave(world);
    }

    [Fact]
    public void CivicLife_invalid_rounds_missing_sources_and_cross_country_links_fail_closed()
    {
        var world = CivicPilot.Create(2);
        var run = CampaignSimulator.ForLivePilot(world);
        run.FollowClubTransition(world.SelectedOrganizationId!.Value);
        run.AdvanceTo(new DateOnly(2026,10,1));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var baseline = File.ReadAllText(path);
            Assert.Equal(80,JsonNode.Parse(baseline)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonArray> mutate)
            {
                var data = JsonNode.Parse(baseline)!;
                mutate(data,data["CivicLife"]![2]!,data["History"]!.AsArray());
                File.WriteAllText(path,data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((data,_,_) => data["FormatVersion"] = 77);
            Reject((data,_,_) => data["CivicLife"] = null);
            Reject((_,round,_) => round["Cabinet"] = 99);
            Reject((_,round,_) => round["Mood"]!["Trust"] = 91);
            Reject((_,round,_) => round["Signals"]!["Admissions"] = 200);
            Reject((_,round,_) => round["On"] = "2026-09-30");
            Reject((_,round,_) => round["Charter"] = null);
            Reject((_,_,history) => history.First(e => e!["Type"]!.GetValue<string>() == AccessInquiry.Opened)!
                ["RelatedEntityIds"]![2] = world.CivicLife[1].Record.Value);
            Reject((_,_,history) => history.First(e => e!["Type"]!.GetValue<string>() == NationalInstitutionalProfile.Source)!
                ["RestrictedTo"] = new JsonArray());
        });
    }

    [Fact]
    public void CivicLife_local_shocks_and_prints_change_aggregates_without_rewriting_a_hearing()
    {
        var world = CivicPilot.Create(99);
        var control = CivicPilot.Create(99);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.PublishFanzine(group,"The Rail","An autumn gathering.",20);
        sim.FollowRegionalCrisis(group);
        sim.AdvanceTo(new DateOnly(2026,9,23));
        var open = sim.FollowClubTransition(group).AccessReviews!.Single();
        sim.AdvanceTo(new DateOnly(2026,10,1));
        CampaignSimulator.ForLivePilot(control).AdvanceTo(world.CurrentDate);
        var review = world.CivicOn(FictionalPilot,world.CurrentDate)!;
        Assert.True(review.Signals.Culture >= 1);
        Assert.True(review.Signals.DisruptedDays > 0);
        Assert.NotEqual(control.CivicOn(FictionalPilot,world.CurrentDate)!.Mood,review.Mood);
        Assert.Equal(control.CivicOn(PilotWorldGeography.Norhaven,world.CurrentDate),
            world.CivicOn(PilotWorldGeography.Norhaven,world.CurrentDate));
        Assert.Null(world.ClubTransitions.Single().AccessReviews!.Single().Decision);
        var before = world.CivicOn(FictionalPilot,open.OpenedOn)!;
        Assert.NotEqual(before.Record,review.Record);
        var restored = CivicSave(world);
        sim.AdvanceTo(open.DecisionOn);
        CampaignSimulator.ForLivePilot(restored).AdvanceTo(open.DecisionOn);
        var policy = world.ClubTransitions.Single();
        var ruling = policy.AccessReviews!.Single().Decision!;
        Assert.Equal(ruling,restored.ClubTransitions.Single().AccessReviews!.Single().Decision);
        Assert.Equal(AccessReview.Decide(world.RandomSeed,FictionalPilot,policy.TransferOn,ruling.Before,
            policy.AnnouncementId,open,ruling.Indicators,ruling.Record,before),ruling);
        CivicSave(world);
    }
}
