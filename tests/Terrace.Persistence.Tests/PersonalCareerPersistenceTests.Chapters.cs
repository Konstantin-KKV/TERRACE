using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,Fixture Fixture,OrganizationId Id) AlbumStart(bool book)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id);
        var fixture = sim.UpcomingPersonalFixtures().First();
        var group = world.SelectedOrganizationId!.Value;
        var idea = sim.SuggestChapter()!;
        Assert.Equal(fixture.Id.Value,idea.Target);
        var seq = world.IdentifierSequence;
        sim.StartChapter(idea);
        Assert.Throws<InvalidOperationException>(() => sim.StartChapter(idea));
        var page = Assert.Single(sim.MyChapters());
        Assert.Equal(ChapterStep.AwaitMatch,page.Progress(world).Step);
        Assert.Throws<InvalidOperationException>(() => sim.ChangeChapter(page.Opening,ChapterAction.File));
        Assert.Null(sim.HistoryTextFor(page.Opening,group));
        Assert.Contains(sim.PersonalHistory(world.Career!.CharacterId),e => e.Id == page.Opening);
        Assert.Equal(seq,world.IdentifierSequence);
        if (book) sim.BookPersonalTrip(fixture.Id,PersonalTravel.HomeTicket);
        sim.SetPersonalMode(false);
        Assert.Empty(sim.MyChapters());
        Assert.Throws<InvalidOperationException>(() => sim.ChangeChapter(page.Opening,ChapterAction.Leave));
        sim.AdvanceTo(new DateOnly(2026,7,15));
        sim.SetPersonalMode(true);
        return (world,sim,fixture,group);
    }

    private static LifeChapter AlbumAction(CampaignSimulator sim,ChapterAction action)
    {
        sim.ChangeChapter(sim.MyChapters().Last().Latest.Id,action);
        return sim.MyChapters().Last();
    }

    [Fact]
    public void Chapter_suggestions_use_current_interest_and_visits_and_declining_has_no_cost()
    {
        var (world,sim,ticket,_) = MemberTicket();
        var home = world.GroundIdOf(world.Fixtures.Single(f => f.Id == ticket.Fixture));
        var store = new JsonCampaignStore();
        WithSave(path =>
        {
            var transactions = world.Transactions.ToArray();
            var hours = sim.PersonalFreeHours(world.CurrentDate);
            var unused = sim.SuggestChapter();
            Assert.NotNull(unused);
            store.Save(world,path);
            Assert.True(JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>() < 77);
            Assert.Empty(CampaignSimulator.ForLivePilot(store.Load(path)).MyChapters());
            sim.SetPersonalAim(CareerAim.Grounds);
            Assert.Throws<InvalidOperationException>(() => sim.StartChapter(unused));
            var newGround = sim.SuggestChapter()!;
            Assert.NotEqual(home,world.GroundIdOf(world.Fixtures.Single(f => f.Id.Value == newGround.Target)));
            sim.DeclineChapter(newGround);
            Assert.Equal(ChapterAction.Decline,Assert.Single(sim.MyChapters()).State);
            Assert.Throws<InvalidOperationException>(() => sim.DeclineChapter(newGround));
            Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
            Assert.Equal(transactions,world.Transactions);
            sim.SetPersonalMode(false);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
            sim.SetPersonalMode(true);
            sim.SetPersonalAim(CareerAim.Return);
            var next = sim.SuggestChapter()!;
            Assert.Equal(home,world.GroundIdOf(world.Fixtures.Single(f => f.Id.Value == next.Target)));
            sim.StartChapter(next);
            AlbumAction(sim,ChapterAction.Pause);
            var receipt = AlbumAction(sim,ChapterAction.Resume);
            var journal = sim.PersonalHistory(world.Career!.CharacterId);
            Assert.Equal(receipt.Latest.Id,journal.First().Id);
            store.Save(world,path);
            var restored = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(new[]{ ChapterAction.Decline, ChapterAction.Resume },restored.MyChapters().Select(c => c.State));
            Assert.Null(restored.SuggestChapter());
        });
    }

    [Fact]
    public void Chapter_an_autonomous_clubs_earned_souvenir_supports_an_organization_only_start()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var original = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Keys.Single(id => id != original);
        Assert.Null(sim.SuggestChapter());
        sim.AdvanceTo(new DateOnly(2026,9,25));
        world.SelectOrganization(railway);
        var souvenir = Assert.Single(sim.CollectiblesOf(railway));
        var idea = sim.SuggestChapter()!;
        Assert.Equal(souvenir.Id.Value,idea.Target);
        Assert.Equal(souvenir.HistoryId,idea.Source);
        sim.StartChapter(idea);
        var paused = AlbumAction(sim,ChapterAction.Pause);
        world.SelectOrganization(original);
        Assert.Empty(sim.MyChapters());
        Assert.Throws<InvalidOperationException>(() => sim.ChangeChapter(paused.Latest.Id,ChapterAction.Resume));
        world.SelectOrganization(railway);
        sim.OpenMuseumExhibition(railway,[idea.Target]);
        sim.CloseMuseumExhibition(railway,Assert.Single(sim.MuseumExhibitionsOf(railway)).Id);
        Assert.Throws<InvalidOperationException>(() => AlbumAction(sim,ChapterAction.File));
        AlbumAction(sim,ChapterAction.Resume);
        AlbumAction(sim,ChapterAction.File);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var restored = store.Load(path);
            Assert.Null(restored.Career);
            Assert.Equal(ChapterStep.Exhibition,Assert.Single(CampaignSimulator.ForLivePilot(restored).MyChapters()).Progress(restored).Step);
        });
    }

    [Fact]
    public void Chapter_missed_match_stays_unfinished_without_auto_replacing_it_or_paying_a_reward()
    {
        var (world,sim,fixture,_) = AlbumStart(false);
        var page = Assert.Single(sim.MyChapters());
        Assert.Equal(ChapterStep.Missed,page.Progress(world).Step);
        var seq = world.IdentifierSequence;
        var payments = world.Transactions.ToArray();
        AlbumAction(sim,ChapterAction.Pause);
        Assert.Throws<InvalidOperationException>(() => sim.ChangeChapter(page.Opening,ChapterAction.Leave));
        Assert.Throws<InvalidOperationException>(() => AlbumAction(sim,ChapterAction.File));
        AlbumAction(sim,ChapterAction.Resume);
        Assert.Throws<InvalidOperationException>(() => AlbumAction(sim,ChapterAction.File));
        Assert.Null(sim.SuggestChapter());
        AlbumAction(sim,ChapterAction.Leave);
        Assert.Equal(seq,world.IdentifierSequence);
        Assert.Equal(payments,world.Transactions);
        Assert.NotEqual(fixture.Id.Value,sim.SuggestChapter()!.Target);
        var stale = sim.SuggestChapter()!;
        sim.SetPersonalAim(CareerAim.Home);
        Assert.Null(sim.SuggestChapter());
        Assert.Throws<InvalidOperationException>(() => sim.StartChapter(stale));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var restored = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(ChapterAction.Leave,Assert.Single(restored.MyChapters()).State);
            Assert.Null(restored.SuggestChapter());
        });
    }

    [Fact]
    public void Chapter_ordinary_season_return_is_signed_twice_and_survives_ten_more_years()
    {
        var (world,sim,first,_) = AlbumStart(true);
        Assert.Equal(ChapterStep.Write,Assert.Single(sim.MyChapters()).Progress(world).Step);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        sim.FilePassportKeepsake(first.Id,PassportKeepsakeKind.MatchMemory,"The first song");
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(ChapterStep.Return,Assert.Single(sim.MyChapters()).Progress(world).Step);
        AlbumAction(sim,ChapterAction.Pause);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var next = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(next);
            run.SetPersonalMode(false);
            run.AdvanceTo(new DateOnly(2027,7,1));
            run.SetPersonalMode(true);
            var progress = AlbumAction(run,ChapterAction.Resume).Progress(next);
            Assert.Equal(ChapterStep.Return,progress.Step);
            var another = Assert.IsType<Fixture>(progress.Match);
            Assert.Equal(next.GroundIdOf(first),next.GroundIdOf(another));
            run.BookPersonalTrip(another.Id,PersonalTravel.HomeTicket);
            run.SetPersonalMode(false);
            run.AdvanceTo(another.Date.AddDays(1));
            run.SetPersonalMode(true);
            Assert.Equal(ChapterStep.WriteReturn,Assert.Single(run.MyChapters()).Progress(next).Step);
            run.FilePassportKeepsake(another.Id,PassportKeepsakeKind.MatchMemory,"Still singing");
            var final = AlbumAction(run,ChapterAction.File);
            Assert.Equal(ChapterStep.TwoVisits,final.Progress(next).Step);
            Assert.Equal(7,final.Latest.RelatedEntityIds.Count);
            run.SetPersonalMode(false);
            run.AdvanceTo(new DateOnly(2037,12,31));
            run.SetPersonalMode(true);
            store.Save(next,path,compress:true);
            var later = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(later);
            Assert.Equal(final.Latest.Id,Assert.Single(resumed.MyChapters()).Latest.Id);
            Assert.Equal(2,later.Career!.Keepsakes!.Count);
            Assert.NotNull(resumed.SuggestChapter());
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chapter_private_gift_and_group_display_have_independent_audiences_and_durable_sources(bool atOffice)
    {
        var (world,sim,_,group) = AlbumStart(true);
        var ticket = Assert.Single(sim.PersonalTickets()).Stub;
        var gift = sim.DonateTicket(ticket.Id,group);
        var filed = AlbumAction(sim,ChapterAction.File);
        Assert.Equal(ChapterStep.Given,filed.Progress(world).Step);
        Assert.Contains(gift.Receipt.Value,filed.Latest.RelatedEntityIds);
        Assert.Null(sim.HistoryTextFor(filed.Latest.Id,group));
        sim.SetPersonalMode(false);
        sim.OpenMuseumExhibition(group,[ticket.Id]);
        Assert.NotEqual(ticket.Id,sim.SuggestChapter()?.Target);
        sim.CloseMuseumExhibition(group,sim.MuseumExhibitionsOf(group).Single().Id);
        var idea = sim.SuggestChapter()!;
        Assert.Equal(gift.Accession,idea.Source);
        sim.StartChapter(idea);
        Assert.Equal(ChapterStep.InStorage,Assert.Single(sim.MyChapters()).Progress(world).Step);
        Assert.Throws<InvalidOperationException>(() => AlbumAction(sim,ChapterAction.File));
        if (atOffice)
        {
            var lease = sim.RentHeadquartersRoom(group).Decision;
            var work = sim.FitOutHeadquartersRoom(group).Project;
            sim.AdvanceTo(work.ReadyOn);
            var card = sim.PlaceInHeadquarters(group,ticket.Id,lease.Id);
            sim.ReturnToMuseumStorage(group,card.Record);
        }
        else
        {
            sim.OpenMuseumExhibition(group,[ticket.Id]);
            sim.CloseMuseumExhibition(group,sim.MuseumExhibitionsOf(group).Single(e => e.ClosedOn == null).Id);
        }
        var record = AlbumAction(sim,ChapterAction.File);
        Assert.Equal(atOffice ? ChapterStep.InOffice : ChapterStep.Exhibition,record.Progress(world).Step);
        Assert.DoesNotContain(gift.Receipt.Value,record.Latest.RelatedEntityIds);
        Assert.Null(sim.HistoryTextFor(record.Latest.Id,world.Organizations.Keys.First(id => id != group)));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var restored = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(record.Latest.Id,Assert.Single(restored.MyChapters()).Latest.Id);
            restored.SetPersonalMode(true);
            Assert.Equal(filed.Latest.Id,Assert.Single(restored.MyChapters()).Latest.Id);
            var baseline = File.ReadAllText(path);
            Assert.Equal(77,JsonNode.Parse(baseline)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(baseline)!;
                var entry = node["History"]!.AsArray().Last(h => h!["Type"]!.GetValue<string>() == LifeChapter.Filed)!;
                change(node,entry);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_) => node["FormatVersion"] = 74);
            Reject((_,entry) => entry["RestrictedTo"] = null);
            Reject((_,entry) => entry["RelatedEntityIds"]![3] = gift.Receipt.Value);
            Reject((_,entry) =>
            {
                // A plausible hash still cannot turn a donor's private receipt into a group acquisition.
                var forged = record.Latest.RelatedEntityIds.ToArray();
                forged[3] = gift.Receipt.Value;
                entry["RelatedEntityIds"]![3] = forged[3];
                entry["Id"] = LifeChapter.Note(false,record.Latest.Date,LifeChapter.Filed,forged).Id.Value;
            });
        });
    }
}
