using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static SupporterSandbox CharterLeague(LocalCharter charter)
    {
        var original = SandboxFactory.Example().Upgrade();
        var countries = original.Countries.ToArray();
        var ends = countries[0].Ends.ToArray();
        ends[0] = ends[0] with { Charter = charter };
        countries[0] = countries[0] with { Ends = ends };
        return original with { Countries = countries };
    }

    [Fact]
    public void Local_charter_stays_with_its_club_and_funds_a_real_anniversary()
    {
        var root = new LocalCharter(new(2021, 7, 7), "Keep a record of every away day", "Записывать каждый выезд");
        var project = CharterLeague(root);
        var single = SupporterSandbox.Read(project.SingleLeague(9001, 1).Export());
        var combined = single.WithLeague(project.SingleLeague(9002, 1));
        var world = CivicSave(SandboxFactory.Create(combined, 99));
        var owner = world.SelectedOrganizationId!.Value;
        var origin = FoundingDay.For(world,owner)!;
        Assert.Equal(root.Founded, origin.Founded);
        Assert.Equal(root, world.LocalCharterOf(owner));
        Assert.Single(world.Organizations.Keys.Where(id => world.LocalCharterOf(id) != null));
        Assert.Equal(1, world.History.Count(h => h.Type == LocalCharter.HistoryType));
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.NotEqual(StandForm.Registered, sim.IntroduceStand(owner).Form);
        Assert.Equal(root.Founded, sim.IntroduceStand(owner).Founded);
        Assert.NotNull(sim.HistoryTextFor(origin.Source, owner));
        var option = sim.AnniversaryOptions(owner).Single(o => o.Kind == CommunityEventKind.Culture);
        var before = world.Organizations[owner].Cash;
        var night = sim.BookAnniversary(option);
        Assert.Throws<InvalidOperationException>(() => sim.BookAnniversary(option));
        Assert.Equal(root.Founded.AddYears(5), night.EventDate);
        Assert.Equal(before - 35, world.Organizations[owner].Cash);
        var paid = CivicSave(world);
        var play = CampaignSimulator.ForLivePilot(paid);
        play.AdvanceTo(night.EventDate);
        var marked = Assert.Single(play.Anniversaries(owner));
        Assert.Equal(CommunityEventResult.Completed, marked.Session.Outcome!.Result);
        Assert.Equal(2, marked.Session.Outcome.Participants.Count);
        play.AdvanceTo(new DateOnly(2031, 7, 1));
        var next = CivicSave(paid);
        Assert.Equal(root, next.LocalCharterOf(owner));
        Assert.Equal(origin, FoundingDay.For(next, owner));
        Assert.Equal(root.Founded.AddYears(10), origin.Next(next.CurrentDate));
        Assert.Equal(night.Id, Assert.Single(new CampaignSimulator(next).Anniversaries(owner)).Session.Id);
        Assert.Single(next.Transactions.Where(t => t.Id == night.TransactionId));
    }

    [Fact]
    public void Local_charter_preserves_the_introductory_month_and_undated_legacy_groups()
    {
        var first = SandboxFactory.Example();
        var old = CivicSave(SandboxFactory.Create(first, 2026));
        var id = old.SelectedOrganizationId!.Value;
        Assert.Null(FoundingDay.For(old, id));
        Assert.Empty(new CampaignSimulator(old).AnniversaryOptions(id));
        var root = new LocalCharter(new(2000, 2, 29), "Keep the old end", "Сохранить старый сектор");
        var other = CivicSave(SandboxFactory.Create(CharterLeague(root), 2026));
        var date = old.CurrentDate.AddDays(30);
        foreach (var run in new[] { old, other }) CampaignSimulator.ForLivePilot(run).AdvanceTo(date);
        Assert.Equal(old.IdentifierSequence, other.IdentifierSequence);
        Assert.Equal(old.History.Select(h => h.Id), other.History.Where(h => h.Type != LocalCharter.HistoryType).Select(h => h.Id));
        Assert.Equal(old.Transactions.Select(t => (t.Id,t.Amount)), other.Transactions.Select(t => (t.Id,t.Amount)));
        Assert.Equal(new DateOnly(2030, 2, 28), FoundingDay.For(other,id)!.Next(date));
        Assert.Equal(new DateOnly(2040, 2, 29), FoundingDay.For(other,id)!.Next(new DateOnly(2040, 2, 1)));
    }

    [Fact]
    public void Local_charter_requires_both_texts_a_past_date_and_the_matching_original()
    {
        var charter = new LocalCharter(new(2021, 7, 7), "All away games", "Все выезды");
        foreach (var bad in new[] { charter with { Founded = new(2026, 7, 2) }, charter with { Founded = default },
            charter with { English = " " }, charter with { Russian = "[url]" } })
            Assert.Throws<InvalidDataException>(() => CharterLeague(bad).Export());
        var world = SandboxFactory.Create(CharterLeague(charter), 99);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original = File.ReadAllText(path);
            foreach (var field in new[] { "English", "Founded", "Format", "Change", "Remove", "Paper" })
            {
                var j = JsonNode.Parse(original)!;
                Assert.Equal(271, j["FormatVersion"]!.GetValue<int>());
                var group = j["Sandbox"]!["Countries"]![0]!["Ends"]![0]!;
                var source = j["History"]!.AsArray().Single(h => h!["Type"]!.GetValue<string>() == LocalCharter.HistoryType)!;
                switch (field)
                {
                    case "English": group["Charter"]!["English"] = "New goal"; break;
                    case "Founded": group["Charter"]!["Founded"] = "2016-07-07"; break;
                    case "Format": j["FormatVersion"] = 270; break;
                    case "Change": source["Description"] = "Changed"; break;
                    case "Remove": group["Charter"] = null; break;
                    default: j["History"]!.AsArray().Remove(source); break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
