using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class WireTests
{
    private static readonly DateOnly August = new(2026, 8, 1);

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: alter == null);
            if (alter != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                alter(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Five_desks_publish_on_the_first_without_spending_game_identifiers(bool civic)
    {
        WorldState Pilot() => civic ? CivicPilot.Create(15) : CampaignFactory.CreateNewCampaign(15);
        var world = Pilot();
        var control = Pilot();
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.Null(Reload(world).Wire);
        Assert.True(sim.CanStartWire);
        sim.StartWire();
        sim.StartWire();
        var wire = Assert.IsType<PressWire>(world.Wire);
        Assert.Equal(world.CurrentDate, wire.Started);
        sim.AdvanceTo(August.AddDays(-1));
        Assert.Empty(wire.Issues);
        sim.AdvanceTo(August);
        CampaignSimulator.ForLivePilot(control).AdvanceTo(August);
        Assert.Null(control.Wire);
        Assert.Equal(control.IdentifierSequence, world.IdentifierSequence);
        Assert.Equal(control.History.Select(h => h.Id), world.History.Select(h => h.Id));
        Assert.Equal(control.Fixtures.Select(f => f.Result), world.Fixtures.Select(f => f.Result));
        Assert.Equal(control.Transactions.Count, world.Transactions.Count);
        Assert.Equal(Enum.GetValues<WireScope>(), wire.Issues.Select(i => i.Scope).Order().ToArray());
        var red = world.Clubs.Values.Single(c => c.Name == "Red Stars").Id;
        foreach (var issue in wire.Issues)
        {
            Assert.Equal(August, issue.Published);
            var source = world.History.Single(e => e.Id == issue.Source);
            Assert.Null(source.RestrictedTo);
            Assert.Equal("FixtureResult", source.Type);
            Assert.InRange(source.Date, wire.Started.AddDays(1), August.AddDays(-1));
            var game = world.Fixtures.Single(f => f.Id == issue.Fixture);
            Assert.NotNull(game.Result);
            Assert.Equal(game.Date, source.Date);
            Assert.Equal(new[] { game.Id.Value, game.HomeClubId.Value, game.AwayClubId.Value }, source.RelatedEntityIds);
            var city = world.Clubs[game.HomeClubId].City;
            if (issue.Scope == WireScope.City) Assert.Equal("Moscow", city);
            if (issue.Scope == WireScope.Regional) Assert.True(city is "Moscow" or "Saint Petersburg");
            if (issue.Scope == WireScope.Club) Assert.True(game.HomeClubId == red || game.AwayClubId == red);
        }
        Assert.Equal(wire.Issues.ToArray(), Reload(world).Wire!.Issues.ToArray());
    }

    [Fact]
    public void A_shared_story_keeps_its_original_press_date_and_does_not_change_subscriptions()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.StartWire();
        sim.AdvanceTo(August);
        var owner = world.SelectedOrganizationId!.Value;
        var shared = world.Wire!.Issues.GroupBy(i => i.Source).First(set => set.Count() > 1)
            .OrderBy(i => i.Scope).ToArray();
        var reference = shared[0];
        var muted = shared[1];
        sim.SetWireSubscription(muted.Scope,false);
        sim.AdvanceTo(August.AddMonths(1));
        var reloaded = Reload(world);
        var back = new CampaignSimulator(reloaded);
        var sequence = reloaded.IdentifierSequence;
        Assert.Equal(shared.Skip(1),back.ParallelEditions(owner,reference));
        Assert.Contains(reference,back.ParallelEditions(owner,muted));
        Assert.Empty(back.ParallelEditions(owner,reference with { Published = August.AddMonths(1) }));
        Assert.Empty(back.ParallelEditions(default,reference));
        Assert.DoesNotContain(back.RecommendedPapers(owner),i => i.Scope == muted.Scope);
        Assert.Equal(sequence,reloaded.IdentifierSequence);
        Assert.Equal(world.Wire.Issues.ToArray(),Reload(reloaded).Wire!.Issues.ToArray());
    }

    [Fact]
    public void A_mid_month_reload_preserves_the_next_deadline_and_fifty_year_index()
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var live = CampaignSimulator.ForLivePilot(world);
        live.StartWire();
        live.AdvanceTo(August.AddDays(-12));
        var continued = Reload(world);
        live.AdvanceTo(August);
        CampaignSimulator.ForLivePilot(continued).AdvanceTo(August);
        var early = world.Wire!.Issues.ToArray();
        Assert.Equal(early, continued.Wire!.Issues.ToArray());
        var first = world.CurrentDate;
        foreach (var years in new[] { 5, 10, 25, 50 })
        {
            CampaignSimulator.ForLivePilot(continued).AdvanceTo(first.AddYears(years));
            var previous = continued.Wire!.Issues.ToArray();
            continued = Reload(continued);
            var wire = continued.Wire!;
            Assert.Equal(previous, wire.Issues.ToArray());
            Assert.Equal(early, wire.Issues.Take(early.Length).ToArray());
            foreach (var scope in Enum.GetValues<WireScope>())
            {
                var files = wire.Issues.Where(i => i.Scope == scope).ToArray();
                Assert.True(files.Length > years);
                Assert.Equal(Enumerable.Range(1,files.Length), files.Select(i => i.Number));
                Assert.Equal(files.Length, files.DistinctBy(i => i.Published).Count());
                Assert.Equal(files.Length, files.DistinctBy(i => i.Source).Count());
                Assert.True(files[^1].Published >= first.AddYears(years-1));
                Assert.All(files,i => Assert.True(i.Published.Day == 1 && i.Readers > 0 && i.Budget >= 0));
            }
            Console.WriteLine($"PRESS_WIRE y={years} issues={previous.Length} readers={wire.Feed().Sum(i => i.Readers)}");
        }
    }

    [Fact]
    public void Unfollowing_one_desk_survives_reload_without_suppressing_print_or_rewriting_history()
    {
        var world = CivicPilot.Create(15);
        var live = CampaignSimulator.ForLivePilot(world);
        live.StartWire();
        live.AdvanceTo(August);
        var prior = world.Wire!.Issues.ToArray();
        var followed = Reload(world);
        live.SetWireSubscription(WireScope.Club, false);
        live.SetWireSubscription(WireScope.Club, false);
        var muted = Reload(world);
        var desk = Assert.IsType<PressWire>(muted.Wire);
        Assert.Equal(WireScope.Club, Assert.Single(desk.Muted));
        Assert.Equal(4, desk.Feed().Count());
        Assert.DoesNotContain(desk.Feed(), i => i.Scope == WireScope.Club);
        var resumed = CampaignSimulator.ForLivePilot(muted);
        var next = August.AddMonths(1);
        resumed.AdvanceTo(next);
        CampaignSimulator.ForLivePilot(followed).AdvanceTo(next);
        Assert.Equal(followed.Wire!.Issues.ToArray(), desk.Issues.ToArray());
        Assert.Equal(prior, desk.Issues.Take(prior.Length).ToArray());
        var club = desk.Issues.Where(i => i.Scope == WireScope.Club).ToArray();
        Assert.Equal(2, club.Length);
        Assert.Equal(next, club[1].Published);
        Assert.Equal(club[0].Number + 1, club[1].Number);
        Assert.NotEqual(club[0].Source, club[1].Source);
        resumed.SetWireSubscription(WireScope.Club, true);
        var final = Reload(muted).Wire!;
        Assert.Empty(final.Muted);
        Assert.Equal(5, final.Feed().Count());
        Assert.All(final.Feed(), i => Assert.Equal(2, i.Number));
        Assert.Equal(followed.Wire.Issues.ToArray(), final.Issues.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Later_opt_in_excludes_earlier_and_same_day_scores_and_can_cover_a_local_evening(bool evening)
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,7,24));
        Assert.Contains(world.History, e => e.Type == "FixtureResult" && e.Date == world.CurrentDate);
        sim.StartWire();
        if (evening)
            sim.ScheduleCommunityEvent(world.SelectedOrganizationId!.Value, CommunityEventKind.Culture,
                CommunityEventScale.Local, new DateOnly(2026,7,28), null);
        sim.AdvanceTo(August);
        var stories = Reload(world).Wire!.Issues;
        if (!evening) { Assert.Empty(stories); return; }
        var actual = world.History.Single(h => h.Type == "CommunityEventResolved");
        Assert.Null(actual.RestrictedTo);
        Assert.Contains(stories, i => i.Scope == WireScope.City);
        Assert.Contains(stories, i => i.Scope == WireScope.Independent);
        Assert.All(stories, i => { Assert.Null(i.Fixture); Assert.Equal(actual.Id, i.Source); });
    }

    [Fact]
    public void Supporter_paper_links_real_stand_evidence_but_never_a_private_ballot_or_forged_copy()
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.StartWire();
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var stripe = new DesignElement(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
            { LayerId=Guid.Parse("93010000-0000-0000-0000-000000000236"), SecondaryColour=DesignColour.White };
        var cut = sim.SaveStandDesign(owner,null,"North cut",StandSurface.LowerId,[stripe],
            world.Organizations[owner].Members.Keys.First());
        var ballot = sim.DecideMark(sim.ProposeMark(owner,cut.Id,1,"Север",DesignColour.Red,DesignColour.White)!,true);
        Assert.NotNull(world.History.Single(h => h.Id == ballot.Record).RestrictedTo);
        var match = sim.UpcomingMatchdays(owner).First();
        sim.ConfirmChoreography(owner,match.Id,StandDesignCatalog.LayoutIdFor(cut.Id,1));
        sim.AdvanceTo(August);
        var restored = Reload(world);
        var issues = restored.Wire!.Issues;
        var paper = issues.Single(i => i.Scope == WireScope.Independent);
        Assert.Equal(match.Id, paper.Fixture);
        var context = restored.History.Single(e => e.Id == paper.Context);
        Assert.Equal("ChoreographyOutcome", context.Type);
        Assert.Null(context.RestrictedTo);
        Assert.Equal(Assert.Single(restored.Choreographies).Outcome!.HistoryId, context.Id);
        Assert.DoesNotContain(issues, i => i.Source == ballot.Record || i.Context == ballot.Record);
        var index = issues.ToList().IndexOf(paper);
        void Fail(Action<JsonObject> edit) => Assert.Throws<InvalidDataException>(() => Reload(restored, edit));
        JsonNode Copy(JsonObject j) => j["Wire"]!["Issues"]![index]!;
        Fail(j => j["FormatVersion"] = 178);
        Fail(j => j["Wire"]!["Started"] = "2026-07-31");
        Fail(j => j["Wire"]!["Issues"]!.AsArray().RemoveAt(index));
        Fail(j => Copy(j)["Source"]!["Value"] = ballot.Record.Value);
        Fail(j => Copy(j)["Context"]!["Value"] = ballot.Record.Value);
        Fail(j => Copy(j)["Fixture"]!["Value"] = world.Fixtures.Single(f => f.Date == match.Date && f.Id != match.Id).Id.Value);
        Fail(j => Copy(j)["Published"] = "2026-07-31");
        Fail(j => Copy(j)["Scope"] = (int)WireScope.City);
        Fail(j => Copy(j)["Readers"] = paper.Readers + 1);
        Fail(j => Copy(j)["Budget"] = paper.Budget + 1);
        Fail(j => Copy(j)["Number"] = paper.Number + 1);
    }
}
