using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class WireCreditTests
{
    private static readonly DateOnly August = new(2026, 8, 1);
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Mikhail = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:alter==null);
            if (alter != null)
            {
                var j = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                alter(j);
                File.WriteAllText(path,j.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    private static (WorldState World, CampaignSimulator Sim, Fixture Game) Attend(bool circle = false, bool open = true)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.StartWire();
        if (open) sim.OpenNewsrooms();
        sim.BeginPersonalCareer(circle ? Mikhail : Nikita);
        var game = sim.UpcomingPersonalFixtures().First();
        if (circle)
        {
            sim.SetPersonalMode(false);
            sim.ConfirmMatchdayPlan(world.SelectedOrganizationId!.Value,game.Id,MatchdayPlanCatalog.HomeBanner);
            sim.SetPersonalMode(true);
        }
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date.AddDays(circle ? 0 : 1));
        return (world, sim, game);
    }

    [Theory]
    [InlineData(PressDesk.FinalScore, WireScope.National, false)]
    [InlineData(PressDesk.InTheEnd, WireScope.Independent, true)]
    public void Shared_witness_gets_one_real_byline_and_no_second_fee(PressDesk desk, WireScope expected, bool clarify)
    {
        var (world, sim, game) = Attend();
        sim.SetSignature("Rail Sparrow",true);
        var draft = sim.DraftDispatch(game.Id,desk,"A song after the whistle.");
        sim.SetSignature("Rail Sparrow",false);
        sim.PublishDispatch(game.Id);
        var shared = sim.ShareDispatch(game.Id);
        var final = clarify ? sim.ClarifyDispatch(game.Id,"The singing began before the whistle.") : shared;
        Assert.Empty(world.Wire!.Issues);
        var resumed = Reload(world);
        sim.AdvanceTo(August);
        var play = new CampaignSimulator(resumed);
        play.AdvanceTo(August);
        var issues = resumed.Wire!.Issues;
        Assert.Equal(world.Wire.Issues.ToArray(),issues.ToArray());
        var article = Assert.Single(issues.Where(i => i.Credits?.Letter != null));
        Assert.Equal(expected,article.Scope);
        Assert.Equal(game.Id,article.Fixture);
        Assert.Equal(draft.Result,article.Source);
        var letter = Assert.IsType<WireLetter>(article.Credits!.Letter);
        Assert.Equal(Nikita,letter.Reporter);
        Assert.Equal("Rail Sparrow",letter.Byline);
        Assert.Equal(draft.Copy,letter.Copy);
        Assert.Equal(shared.Post!.Id,letter.Post);
        Assert.Equal(final.Correction?.Id,letter.Correction);
        Assert.Equal(final.Correction?.Copy,letter.Clarification);
        Assert.Single(resumed.Transactions.Where(t => t.Category=="Personal: Match report"));
        foreach (var issue in issues)
        {
            var staff = Assert.IsType<WireCredits>(issue.Credits);
            var team = new[] { staff.Editor, staff.Reporter, staff.Photographer };
            Assert.All(team, person =>
            {
                Assert.NotEqual(Guid.Empty,person.Id);
                Assert.False(string.IsNullOrWhiteSpace(person.Name));
            });
            Assert.Equal(3,team.Select(p => p.Id).Distinct().Count());
        }
        var copy = Reload(resumed);
        var next = August.AddMonths(1);
        play.AdvanceTo(next);
        new CampaignSimulator(copy).AdvanceTo(next);
        Assert.Equal(resumed.Wire.Issues.ToArray(),copy.Wire!.Issues.ToArray());
        var follow = copy.Wire.Issues.Single(i => i.Published == next && i.Scope == expected);
        Assert.Null(follow.Credits!.Letter);
        Assert.Equal(article.Credits.Editor.Id,follow.Credits.Editor.Id);
        Assert.Equal(article,Reload(copy).Wire!.Issues.Single(i => i.Credits?.Letter != null));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_paid_report_a_stand_copy_and_a_post_on_opening_day_remain_out_of_print(bool circle, bool late)
    {
        var (world,sim,game) = Attend(circle,!late);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An eyewitness account.");
        sim.PublishDispatch(game.Id);
        if (circle)
        {
            sim.CirculateToStand(sim.OfferCircle(game.Id)!);
            Assert.Throws<InvalidOperationException>(() => sim.ShareDispatch(game.Id));
        }
        else if (late)
        {
            sim.ShareDispatch(game.Id);
            sim.OpenNewsrooms();
        }
        sim.AdvanceTo(August);
        var saved = Reload(world);
        var reports = saved.Career!.Press!.Reports;
        var report = Assert.Single(reports);
        Assert.Equal(circle,report.Circle != null);
        Assert.Equal(late,report.Post != null);
        Assert.Contains(saved.Wire!.Issues,i => i.Scope == WireScope.Independent && i.Credits != null);
        Assert.All(saved.Wire.Issues,i => Assert.Null(i.Credits?.Letter));
    }

    [Fact]
    public void Promotion_keeps_the_same_person_and_original_credit_through_fifty_years()
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.StartWire();
        sim.OpenNewsrooms();
        sim.AdvanceTo(August);
        var first = world.Wire!.Issues.ToArray();
        Assert.Equal(15,first.SelectMany(i=>new[]{ i.Credits!.Editor,i.Credits.Reporter,i.Credits.Photographer })
            .DistinctBy(m=>m.Id).Count());
        sim.AdvanceTo(August.AddYears(50));
        var all = Reload(world).Wire!.Issues;
        Assert.Equal(first,all.Take(first.Length).ToArray());
        foreach (var paper in first)
        {
            var issues = all.Where(i=>i.Scope==paper.Scope).ToArray();
            Assert.True(issues.Select(i=>i.Credits!.Editor.Id).Distinct().Count() >= 10);
            Assert.True(issues.Select(i=>i.Credits!.Photographer.Id).Distinct().Count() >= 20);
            var firstNewEditor = issues.First(i=>i.Credits!.Editor != paper.Credits!.Editor);
            Assert.Equal(paper.Credits!.Reporter,firstNewEditor.Credits!.Editor);
            Assert.All(issues, i =>
            {
                var team = i.Credits!;
                Assert.True(team.Editor.Joined <= i.Published && team.Photographer.Joined <= i.Published &&
                    team.Reporter.Joined <= i.Published);
            });
        }
        Console.WriteLine($"PRESS_STAFF issues={all.Count} editors={all.Select(i=>i.Credits!.Editor.Id).Distinct().Count()}");
    }

    [Fact]
    public void A_cited_clarification_has_an_independent_trust_effect()
    {
        var (world, sim, game) = Attend();
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"The stand sang after the whistle.");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        var other = Reload(world);
        sim.ClarifyDispatch(game.Id,"The singing began before the whistle.");
        sim.AdvanceTo(August);
        new CampaignSimulator(other).AdvanceTo(August);
        WireIssue Issue(WorldState state) => state.Wire!.Issues.Single(i => i.Scope == WireScope.Independent);
        Assert.Equal(Issue(other).Source,Issue(world).Source);
        Assert.Equal(Issue(other).Independence,Issue(world).Independence);
        Assert.True(Issue(other).Credibility < Issue(world).Credibility);
        Assert.Equal(Issue(other).Credits!.Letter!.Copy,Issue(world).Credits!.Letter!.Copy);
        Assert.Null(Issue(other).Credits!.Letter!.Clarification);
    }

    [Fact]
    public void Opening_after_a_print_run_preserves_the_uncredited_archive()
    {
        var world = CivicPilot.Create(15);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.StartWire();
        sim.AdvanceTo(August);
        var old = Reload(world).Wire!.Issues.ToArray();
        Assert.NotEmpty(old);
        Assert.All(old,i => Assert.Null(i.Credits));
        var sequence = world.IdentifierSequence;
        sim.OpenNewsrooms();
        Assert.Equal(sequence,world.IdentifierSequence);
        sim.AdvanceTo(August.AddMonths(1));
        var issues = Reload(world).Wire!.Issues;
        Assert.Equal(old,issues.Take(old.Length).ToArray());
        Assert.Contains(issues,i => i.Published > August && i.Credits != null);
    }

    [Fact]
    public void A_saved_story_cannot_silently_change_its_author_source_or_correction()
    {
        var (world,sim,game) = Attend();
        var draft = sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"The stand sang after the whistle.");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        sim.ClarifyDispatch(game.Id,"The singing began before the whistle.");
        sim.AdvanceTo(August);
        var saved = Reload(world);
        var index = saved.Wire!.Issues.ToList().FindIndex(i => i.Credits?.Letter != null);
        Assert.True(index >= 0);
        JsonNode Issue(JsonObject j) => j["Wire"]!["Issues"]![index]!;
        JsonNode Credits(JsonObject j) => Issue(j)["Credits"]!;
        JsonNode Letter(JsonObject j) => Credits(j)["Letter"]!;
        void Fail(Action<JsonObject> edit) => Assert.Throws<InvalidDataException>(() => Reload(saved,edit));
        Fail(j => j["FormatVersion"] = 179);
        Fail(j => Issue(j)["Credits"] = null);
        Fail(j => Credits(j)["Editor"]!["Name"] = "Somebody else");
        Fail(j => Credits(j)["Reporter"]!["Id"] = Nikita.Value);
        Fail(j => Credits(j)["Photographer"] = Credits(j)["Editor"]!.DeepClone());
        Fail(j => Credits(j)["Letter"] = null);
        Fail(j => Letter(j)["Reporter"]!["Value"] = Mikhail.Value);
        Fail(j => Letter(j)["Byline"] = "Another author");
        Fail(j => Letter(j)["Copy"] = "A revised account.");
        Fail(j => Letter(j)["Post"]!["Value"] = draft.DraftId.Value);
        Fail(j => Letter(j)["Correction"] = null);
        Fail(j => Letter(j)["Clarification"] = "This was never said.");
    }
}
