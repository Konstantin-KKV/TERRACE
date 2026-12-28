using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ExchangeAfterMove(bool shared=true)
    {
        var world = ReadingExchangeReady();
        var sim = CampaignSimulator.ForLivePilot(world);
        var host = ArchiveVisit.Host;
        var room = world.OverseasRoom()!.BranchOrganizationId;
        var scheduled = sim.BookReadingVisit(sim.InviteReaders()!);
        if (shared) sim.AllocateBranchBudget(host,room,ArchiveVisit.TravelCost,null);
        world.SelectOrganization(room);
        sim.AnswerReadingVisit(scheduled,shared);
        world.SelectOrganization(host);
        sim.AdvanceTo(scheduled.Day);
        world = CoastsLoad(world);
        var earlier = Assert.Single(world.ArchiveVisits);
        Assert.Equal(shared ? VisitOutcome.Shared : VisitOutcome.HostOnly,earlier.Result);
        var receipt = world.History.Single(e => e.Type == ArchiveVisit.Report);
        var links = world.OrganizationRelationships.Where(r => r.LastHistoryId == receipt.Id).ToArray();
        Assert.Equal(shared ? 2 : 0,links.Length);
        Assert.All(links, r => Assert.True(r.Trust > 0 && r.Reliability > 0 && r.LastChangedOn == earlier.Day));
        var friends = world.Relationships.Where(r => r.To == ArchiveLetter.Editor &&
            ArchiveVisit.Visitors.Contains(r.From)).ToArray();
        Assert.Equal(2,friends.Length);
        sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(scheduled.Day.AddDays(2));
        var original = world.Organizations[host].Seat;
        sim.RentHeadquartersRoom(host);
        var next = sim.PreviewHeadquarters(host);
        Assert.False(next.CanReturn);
        sim.AdvanceTo(next.NextDecisionFrom!.Value);
        sim.ReturnToInformalPremises(host,"Club library");
        Assert.NotEqual(original,world.Organizations[host].Seat);
        world = CoastsLoad(world);
        foreach (var old in links) Assert.Contains(old,world.OrganizationRelationships);
        foreach (var old in friends) Assert.Contains(old,world.Relationships);
        sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(earlier.Day.Year+1,1,1));
        for (int i=0; i<32 && (sim.InviteReaders()==null || shared && sim.InviteReturningReaders()==null); i++)
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnReaders_change_rooms_and_compare_two_actual_notice_periods(bool express)
    {
        var world = ExchangeAfterMove();
        var sim = CampaignSimulator.ForLivePilot(world);
        var host = ArchiveVisit.Host;
        var old = Assert.Single(world.ArchiveVisits);
        var fresh = Assert.IsType<ReadingInvitation>(sim.InviteReturningReaders());
        var normal = Assert.IsType<ReadingInvitation>(sim.InviteReaders());
        var room = fresh.Room;
        Assert.InRange(fresh.On.DayNumber-world.CurrentDate.DayNumber,7,9);
        Assert.True(normal.On >= world.CurrentDate.AddDays(10));
        Assert.Equal(35m,fresh.Cost);
        Assert.Equal(normal.Cost,fresh.Cost);
        var previous = Assert.Single(world.History,h => h.Type==ArchiveVisit.Report);
        Assert.Equal(previous.Id,fresh.EarlierVisit);
        Assert.Null(normal.EarlierVisit);
        Assert.Throws<InvalidOperationException>(() => sim.BookReadingVisit(fresh with {EarlierVisit=null}));
        Assert.Throws<InvalidOperationException>(() => sim.BookReadingVisit(normal with {EarlierVisit=previous.Id}));
        if (express) SavePriorities(world,"return");
        var cash = world.Organizations[host].Cash;
        var visit = sim.BookReadingVisit(express ? fresh : normal);
        Assert.Equal(cash-35,world.Organizations[host].Cash);
        Assert.Null(sim.InviteReturningReaders());
        Assert.Null(sim.InviteReaders());
        var branchCash = world.Organizations[room].Cash;
        Assert.True(branchCash >= ArchiveVisit.TravelCost);
        world.SelectOrganization(room);
        sim.AnswerReadingVisit(visit,true);
        Assert.Equal(branchCash-ArchiveVisit.TravelCost,world.Organizations[room].Cash);
        var loaded = CoastsLoad(world);
        var live = CampaignSimulator.ForLivePilot(loaded);
        live.AdvanceTo(visit.Day);
        var done = CoastsLoad(loaded);
        Assert.Equal(old,done.ArchiveVisits[0]);
        Assert.Equal(VisitOutcome.Shared,done.ArchiveVisits[1].Result);
        Assert.Equal(2,done.Transactions.Count(t => t.Category == ArchiveVisit.Account && t.Amount == -60));
        Assert.DoesNotContain(done.PassportStamps,s => ArchiveVisit.Visitors.Contains(s.CharacterId));
        Assert.True(done.CollectivePaused(room));
        var receipt = done.History.Single(h => h.Type==ArchiveVisit.Report && h.Date==visit.Day);
        Assert.Equal(2,done.OrganizationRelationships.Count(r => r.LastHistoryId==receipt.Id));
        Assert.Equal(express,receipt.RelatedEntityIds.Contains(previous.Id.Value));
        Assert.Null(live.HistoryTextFor(receipt.Id,Charter(302).Group));
        Console.WriteLine($"ROOM {express} on {fresh.Today:yyyy-MM-dd} early {fresh.On:yyyy-MM-dd} regular {normal.On:yyyy-MM-dd} money {cash}");
        if (express) CheckEarlyVisit(done);
        CampaignSimulator.ForLivePilot(done).AdvanceTo(done.CurrentDate.AddYears(5));
        var longRun = CoastsLoad(done);
        Assert.Contains(longRun.History,h => h.Id==receipt.Id && h.RelatedEntityIds.SequenceEqual(receipt.RelatedEntityIds));
        Assert.Equal(old,longRun.ArchiveVisits.First());
    }

    [Fact]
    public void ReturnReaders_need_the_last_journey_and_continued_trust()
    {
        var hostOnly = CampaignSimulator.ForLivePilot(ExchangeAfterMove(false));
        Assert.Null(hostOnly.InviteReturningReaders());
        Assert.NotNull(hostOnly.InviteReaders());
        var world = ExchangeAfterMove();
        var play = CampaignSimulator.ForLivePilot(world);
        var offer = Assert.IsType<ReadingInvitation>(play.InviteReturningReaders());
        var previous = world.ArchiveVisits[0];
        Assert.False(ArchiveVisit.CanRecall(previous,offer.Room,previous.Day.AddDays(549)));
        play.SetRelationship(new(ArchiveLetter.Printer,ArchiveLetter.Editor,-1,0,true));
        Assert.Null(play.InviteReturningReaders());
        Assert.NotNull(play.InviteReaders());
        Assert.Throws<InvalidOperationException>(() => play.BookReadingVisit(offer));
        Assert.Single(world.ArchiveVisits);
    }

    private static void CheckEarlyVisit(WorldState w)
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var original = File.ReadAllText(path);
            foreach (var change in new[] { "Remove", "Replace", "Version", "First" })
            {
                var j = JsonNode.Parse(original)!;
                Assert.Equal(274,j["FormatVersion"]!.GetValue<int>());
                var visits = j["ArchiveVisits"]!;
                if (change == "Version") j["FormatVersion"] = 273;
                else if (change == "Remove") visits[1]!.AsObject().Remove("EarlierVisit");
                else if (change == "Replace") visits[1]!["EarlierVisit"] = visits[1]!["Reply"]!.DeepClone();
                else visits[0]!["EarlierVisit"] = visits[1]!["EarlierVisit"]!.DeepClone();
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
