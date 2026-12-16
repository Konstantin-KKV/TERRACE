using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Group) CooperativeSeat(int seed = 99)
    {
        var (world,sim,group) = TransferDesk(seed);
        Assert.Null(sim.RoomProject(group));
        var trust = sim.SubmitTrust(sim.ConsultTrust(group,false)!);
        sim.RequestSupporterCredentials(group);
        sim.ConfirmMatchdayPlan(group,trust.Fixture,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Nikita);
        sim.SubscribeTrust(trust.Minutes);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(trust.Hearing());
        Assert.Equal(TrustDecision.Seated,world.ClubTrust!.Ruling!.Decision);
        return (world,sim,group);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadingRoom_uses_an_actual_founding_evening_or_returns_the_reserved_works_payment(bool proof)
    {
        var (world,sim,group) = CooperativeSeat();
        var offer = sim.RoomProject(group)!;
        var balance = world.Organizations[group].Cash;
        var room = sim.ApplyForRoom(offer);
        Assert.Throws<InvalidOperationException>(() => sim.ApplyForRoom(offer));
        Assert.Equal(balance-50,world.Organizations[group].Cash);
        Assert.Equal(new DateOnly(2027,7,1),room.ReviewOn());
        if (proof)
        {
            var trial = sim.NextReading(group)!;
            Assert.Equal(35,trial.Cost);
            Assert.False(trial.InRoom);
            sim.BookReading(trial);
            Assert.Throws<InvalidOperationException>(() => sim.BookReading(trial));
            sim.AdvanceTo(trial.EventDate);
            Assert.NotNull(room.Evidence(world,world.ClubTrust!).Session);
            Assert.Null(sim.NextReading(group));
        }
        sim.AdvanceTo(room.ReviewOn().AddDays(-1));
        Assert.Null(world.NorthRoom!.Outcome);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(active);
            run.AdvanceTo(room.ReviewOn());
            var award = active.NorthRoom!.Outcome!;
            Assert.True(award.Dues >= ReadingRoom.MinimumDues);
            Assert.Equal(proof ? RoomDecision.Open : RoomDecision.NoSession,award.Decision);
            var settlement = Assert.Single(active.Transactions,x => x.Id == award.Settlement);
            Assert.Equal(proof ? -42 : 42,settlement.Amount);
            Assert.Equal(proof ? ReadingRoom.Contract : ReadingRoom.Refund,settlement.Category);
            Assert.Equal(3,active.Transactions.Count(t => ReadingRoom.IsPayment(t.Category)));
            Assert.Equal(proof,run.NextReading(group) != null);
            if (proof)
            {
                var cost = 50;
                foreach (var year in new[]{2027,2028})
                {
                    if (year == 2028) run.AdvanceTo(new DateOnly(year,7,1));
                    for (int i=0;i<2;++i)
                    {
                        var night = run.NextReading(group)!;
                        var standard = run.PreviewCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,night.EventDate);
                        Assert.Equal(35,standard.Cost);
                        Assert.Equal(18,night.Cost);
                        Assert.True(night.InRoom);
                        var held = run.BookReading(night);
                        Assert.Equal(ReadingRoom.Site,held.Venue);
                        cost += night.Cost;
                        store.Save(active,path);
                        var partial = store.Load(path);
                        Assert.Contains(held.Id,partial.NorthRoom!.Nights);
                        Assert.Throws<InvalidOperationException>(() => run.BookReading(night));
                        run.AdvanceTo(night.EventDate);
                        var completed = active.CommunityEvents.Single(e => e.Id == held.Id);
                        Assert.Equal(ReadingRoom.Site,completed.Venue);
                        Assert.Equal(CommunityEventResult.Completed,completed.Outcome!.Result);
                        Assert.NotNull(completed.Outcome.CollectibleId);
                        Assert.InRange(completed.Outcome.Participants.Count,2,ReadingRoom.Places);
                    }
                    Assert.Null(run.NextReading(group));
                    Assert.Equal(2,active.NorthRoom.Used(active,active.CurrentDate));
                    Assert.Equal(year == 2027 ? 86 : 122,cost);
                }
                Assert.Equal(4,active.NorthRoom.Nights.Count);
            }
            store.Save(active,path);
            var original = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(86,original["FormatVersion"]!.GetValue<int>());
            Assert.Equal(active.Transactions,store.Load(path).Transactions);
            foreach (var key in new[] {"FormatVersion","NorthRoom","Deposit","Dues","Settlement","Nights","Mandate","Outcome"})
            {
                if (!proof && key == "Nights") continue;
                var edit = original.DeepClone();
                var project = edit["NorthRoom"]!;
                switch (key)
                {
                    case "FormatVersion": edit[key] = 85; break;
                    case "NorthRoom": edit[key] = null; break;
                    case "Deposit": project[key] = Guid.Empty; break;
                    case "Dues": project["Outcome"]![key] = 0; break;
                    case "Settlement": project["Outcome"]![key] = Guid.Empty; break;
                    case "Nights": project[key]!.AsArray().Clear(); break;
                    case "Mandate": project[key]!["Value"] = Guid.Empty; break;
                    case "Outcome": project[key] = null; break;
                }
                File.WriteAllText(path,edit.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Fact]
    public void ReadingRoom_earlier_evenings_and_late_applications_do_not_qualify()
    {
        var (world,sim,group) = CooperativeSeat();
        var old = sim.RoomProject(group)!;
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,world.CurrentDate.AddDays(3),null);
        Assert.Throws<InvalidOperationException>(() => sim.ApplyForRoom(old));
        sim.AdvanceTo(new DateOnly(2027,6,9));
        Assert.Throws<InvalidOperationException>(() => sim.ApplyForRoom(sim.RoomProject(group)!));
        sim.AdvanceTo(new DateOnly(2027,7,1));
        var project = sim.ApplyForRoom(sim.RoomProject(group)!);
        Assert.Null(project.Evidence(world,world.ClubTrust!).Session);
        Assert.Equal(2028,project.ReviewOn().Year);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(23)]
    [InlineData(99)]
    [InlineData(2026)]
    public void ReadingRoom_five_season_paired_costs_keep_the_same_real_schedule(int seed)
    {
        var (world,sim,group) = CooperativeSeat(seed);
        var (standard,control,other) = CooperativeSeat(seed);
        var project = sim.ApplyForRoom(sim.RoomProject(group)!);
        var evening = sim.NextReading(group)!;
        sim.BookReading(evening);
        control.ScheduleCommunityEvent(other,CommunityEventKind.Culture,CommunityEventScale.Local,evening.EventDate,null);
        int ordered = 0, served = 0, ordinary = 0;
        var store = new JsonCampaignStore();
        for (int year=2027;year<=2030;++year)
        {
            var july = new DateOnly(year,7,1);
            sim.AdvanceTo(july);
            control.AdvanceTo(july);
            Assert.Equal(RoomDecision.Open,world.NorthRoom!.Outcome!.Decision);
            for (int i=0;i<2;++i)
            {
                var night = sim.NextReading(group)!;
                var regular = control.ScheduleCommunityEvent(other,CommunityEventKind.Culture,
                    CommunityEventScale.Local,night.EventDate,null);
                var discounted = sim.BookReading(night);
                Assert.Equal(17,regular.Cost-discounted.Cost);
                sim.AdvanceTo(night.EventDate);
                control.AdvanceTo(night.EventDate);
                ordered++;
                served += world.CommunityEvents.Single(e => e.Id == discounted.Id).Outcome!.Participants.Count;
                ordinary += standard.CommunityEvents.Single(e => e.Id == regular.Id).Outcome!.Participants.Count;
            }
            WithSave(path =>
            {
                store.Save(world,path,compress:true);
                world = store.Load(path);
                sim = CampaignSimulator.ForLivePilot(world);
                store.Save(standard,path,compress:true);
                standard = store.Load(path);
                control = CampaignSimulator.ForLivePilot(standard);
            });
        }
        var finish = new DateOnly(2031,7,1);
        sim.AdvanceTo(finish);
        control.AdvanceTo(finish);
        var treasury = world.Organizations[group].Cash;
        var baseCash = standard.Organizations[other].Cash;
        Console.WriteLine($"ROOM_5Y seed={seed} uses={ordered} visits={served}/{ordinary} balance={treasury}/{baseCash} spread={treasury-baseCash} dues={world.NorthRoom!.Outcome!.Dues}");
        Assert.Equal(8,ordered);
        Assert.Equal(86,treasury-baseCash);
        Assert.True(served>0 && ordinary>0);
        Assert.Equal(8,world.NorthRoom.Nights.Count);
        Assert.Equal(project.Mandate,world.NorthRoom.Mandate);
        Assert.Equal(-50,world.Transactions.Where(t => t.Source == group.Value.ToString() &&
            ReadingRoom.IsPayment(t.Category)).Sum(t => t.Amount));
        Assert.Equal(world.PersonalBalance(Nikita),standard.PersonalBalance(Nikita));
    }

    [Fact]
    public void ReadingRoom_late_filing_with_a_real_evening_cannot_spend_dues_from_before_filing()
    {
        var (world,sim,group) = CooperativeSeat();
        sim.AdvanceTo(new DateOnly(2027,5,28));
        var project = sim.ApplyForRoom(sim.RoomProject(group)!);
        var trial = sim.BookReading(sim.NextReading(group)!);
        sim.AdvanceTo(project.ReviewOn());
        var result = world.NorthRoom!.Outcome!;
        Assert.Equal(RoomDecision.InsufficientDues,result.Decision);
        Assert.Equal(world.CommunityEvents.Single(e => e.Id == trial.Id).Outcome!.HistoryId,result.Session);
        Assert.Equal(20,result.Dues);
        Assert.Equal(42,world.Transactions.Single(t => t.Id == result.Settlement).Amount);
        Assert.Null(sim.NextReading(group));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            CampaignSimulator.ForLivePilot(active).AdvanceTo(new DateOnly(2028,7,2));
            store.Save(active,path);
            Assert.Equal(result,store.Load(path).NorthRoom!.Outcome);
            Assert.Single(active.Transactions,t => t.Category == ReadingRoom.Refund);
        });
    }
}
