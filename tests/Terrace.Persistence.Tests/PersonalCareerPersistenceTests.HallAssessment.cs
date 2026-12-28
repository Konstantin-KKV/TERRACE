using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Hall_assessment_replays_voluntary_attention_to_workload_and_the_exact_return_date()
    {
        var seen = new HashSet<AssessmentResult>();
        foreach (bool pressure in new[] {true,false})
        for (int seed = 1; seed <= 20; ++seed)
        {
            var world = CampaignFactory.CreateNewCampaign(seed);
            var sim = CampaignSimulator.ForLivePilot(world);
            sim.BeginPersonalCareer(Nikita);
            var career = world.Career!;
            var start = world.CurrentDate;
            for (int i = 0; i < 32; ++i)
            {
                var week = start.AddDays(i * 7);
                var offers = sim.CourtCalendar(hall:true).Where(o => o.Block == null && o.Slot.Day < week.AddDays(7)).ToList();
                var target = offers.FirstOrDefault(o => sim.AssessmentFor(o)?.Crowded() == pressure);
                if (target != null)
                {
                    var quote = sim.AssessmentFor(target)!;
                    var expected = quote.Resolve(seed,target.Slot);
                    if (!pressure) Assert.NotEqual(AssessmentResult.Strain, expected);
                    if (seen.Contains(expected) ||
                        pressure && expected != AssessmentResult.Strain) break;
                    seen.Add(expected);
                    var day = target.Slot.Day;
                    int hours = sim.PersonalFreeHours(day);
                    var transactionCount = world.Transactions.Count;
                    SavePriorities(world, expected.ToString());
                    Console.WriteLine($"ASSESSMENT {expected} seed={seed} from={week:yyyy-MM-dd} to={day:yyyy-MM-dd} sport={target.Slot.Class} load={quote.RecentLoad} skill={quote.Skill} hours={hours}");
                    WithSave(path =>
                    {
                        var store = new JsonCampaignStore();
                        store.Save(world,path);
                        var ordinary = store.Load(path);
                        var free = CampaignSimulator.ForLivePilot(ordinary);
                        Assert.Throws<InvalidOperationException>(() => free.RegisterForCourt(target,true,quote with { Skill = 100 }));
                        Assert.Throws<InvalidOperationException>(() => free.RegisterForCourt(target,true,quote with { Decision = AssessmentResult.Qualified }));
                        Assert.Throws<InvalidOperationException>(() => free.RegisterForCourt(target,false,quote));
                        free.RegisterForCourt(target,true);
                        free.AdvanceTo(day);
                        Assert.Null(ordinary.Career!.SportsReturn(day));
                        Assert.Null(ordinary.Career.Sport![^1].Assessment);
                        var booking = sim.RegisterForCourt(target,true,quote);
                        Assert.Equal(transactionCount, world.Transactions.Count);
                        Assert.Equal(hours - target.Slot.Hours - 1,sim.PersonalFreeHours(day));
                        store.Save(world,path);
                        var alternate = store.Load(path);
                        var withdrawal = CampaignSimulator.ForLivePilot(alternate);
                        withdrawal.WithdrawFromCourt(booking.Reservation);
                        Assert.Equal(hours,withdrawal.PersonalFreeHours(day));
                        Assert.Equal(transactionCount,alternate.Transactions.Count);
                        Assert.Null(alternate.Career!.Sport![^1].Assessment!.Decision);
                        var resumed = store.Load(path);
                        var again = CampaignSimulator.ForLivePilot(resumed);
                        sim.AdvanceTo(day);
                        again.AdvanceTo(day);
                        var result = career.Sport![^1];
                        Assert.Equal(result,resumed.Career!.Sport![^1]);
                        Assert.Equal(expected,result.Assessment!.Decision);
                        Assert.Equal(CourtResult.Completed,result.Result);
                        Assert.Equal(ordinary.PersonalBalance(Nikita),world.PersonalBalance(Nikita));
                        Assert.Equal(ordinary.Career.CourtHours(day)+1, career.CourtHours(day));
                        Assert.Equal(ordinary.Career.Reputation,career.Reputation);
                        Assert.Equal(ordinary.Career.HallRecord(target.Slot.Class,day),career.HallRecord(target.Slot.Class,day));
                        store.Save(world,path);
                        var text = File.ReadAllText(path);
                        Assert.Equal(result,store.Load(path).Career!.Sport![^1]);
                        void Reject(Action<JsonNode,JsonNode> change)
                        {
                            var root = JsonNode.Parse(text)!;
                            Assert.Equal(255,root["FormatVersion"]!.GetValue<int>());
                            change(root, root["PersonalCareer"]!["Sport"]!.AsArray().Last()!);
                            File.WriteAllText(path,root.ToJsonString());
                            Assert.Throws<InvalidDataException>(() => store.Load(path));
                        }
                        Reject((root,_) => root["FormatVersion"] = 254);
                        Reject((_,s) => s["Assessment"] = null);
                        Reject((_,s) => s["Assessment"]!["Decision"] = ((int)expected+1)%3);
                        Reject((_,s) => s["Assessment"]!["RecentLoad"] = 120);
                        if (expected == AssessmentResult.Strain)
                        {
                            var back = day.AddDays(8);
                            Assert.Equal(back,career.SportsReturn(day));
                            Assert.Equal(back,career.SportsReturn(day.AddDays(7)));
                            Assert.Null(career.SportsReturn(back));
                            foreach (var o in sim.CourtCalendar().Concat(sim.CourtCalendar(true)).Concat(sim.CourtCalendar(hall:true))
                                         .Where(o => o.Slot.Day > day && o.Slot.Day < back))
                            {
                                Assert.Equal(CourtBlock.Recovering,o.Block);
                                Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(o with { Block = null },true));
                            }
                            var saturday = day.AddDays(day.DayOfWeek == DayOfWeek.Friday ? 1 : 7);
                            Assert.Equal(CityBlock.Recovery,sim.PreviewCitySession(world.SelectedOrganizationId!.Value,
                                CityActivity.Training, saturday).Block);
                            var later = sim.CourtCalendar().First(o => o.Slot.Day >= back && o.Block == null);
                            sim.RegisterForCourt(later);
                            store.Save(world,path,compress:true);
                            var recovery = store.Load(path);
                            CampaignSimulator.ForLivePilot(recovery).AdvanceTo(later.Slot.Day);
                            Assert.Equal(CourtResult.Completed,recovery.Career!.Sport![^1].Result);
                            Assert.Null(recovery.Career.SportsReturn(later.Slot.Day));
                        }
                        else Assert.Null(career.SportsReturn(day));
                    });
                    break;
                }
                if (offers.Count > 0 && (pressure || i % 2 == 0))
                {
                    var choice = offers.First();
                    if (choice.Hall!.PriorVisits < 2) Assert.Null(sim.AssessmentFor(choice));
                    sim.RegisterForCourt(choice,true);
                }
                sim.AdvanceTo(week.AddDays(5));
                sim.DoPersonalActivity(PersonalActionKind.Rest);
                sim.AdvanceTo(week.AddDays(7));
            }
            if (pressure && seen.Contains(AssessmentResult.Strain) || seen.Count == 3) break;
        }
        Assert.Equal(3,seen.Count);
    }
}
