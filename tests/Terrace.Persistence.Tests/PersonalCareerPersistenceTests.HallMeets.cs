using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState HallExaminer(int seed, CoastStart opening)
    {
        var world = CivicPilot.Create(seed, coast:opening);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var first = world.CurrentDate;
        for (int i = 0; i < 36; ++i)
        {
            var week = first.AddDays(i*7);
            var open = sim.CourtCalendar(hall:true).Where(o => o.Block == null && o.Slot.Day < week.AddDays(7)).ToList();
            var opportunity = open.FirstOrDefault(o => sim.AssessmentFor(o) is { } q && !q.Crowded());
            if (opportunity != null)
            {
                sim.RegisterForCourt(opportunity,true,sim.AssessmentFor(opportunity));
                sim.AdvanceTo(opportunity.Slot.Day);
                if (world.Career!.Sport![^1].Assessment!.Decision == AssessmentResult.Qualified) return world;
            }
            else if (open.Count != 0 && i % 2 == 0) sim.RegisterForCourt(open[0],true);
            sim.AdvanceTo(week.AddDays(5));
            sim.DoPersonalActivity(PersonalActionKind.Rest);
            sim.AdvanceTo(week.AddDays(7));
        }
        throw new InvalidOperationException($"No certificate for {seed}.");
    }

    [Theory]
    [InlineData(1,CoastStart.None)]
    [InlineData(1,CoastStart.Application)]
    [InlineData(1,CoastStart.Suspended)]
    public void Hall_meets_use_live_invitations_and_respect_the_original_border_decision(int seed,CoastStart opening)
    {
        var world = HallExaminer(seed,opening);
        var player = world.Characters[Nikita];
        var career = world.Career!;
        var sim = CampaignSimulator.ForLivePilot(world);
        var certificate = career.Sport!.Last();
        var sport = certificate.Hall!.Sport;
        var reputation = career.Reputation;
        var skill = career.HallRecord(sport,world.CurrentDate);
        var earned = new HashSet<MeetTier>();
        bool sawBorder = false;
        int week = 0;
        while (week++ < 36 && earned.Count < 4)
        {
            var today = world.CurrentDate;
            var offers = sim.HallInvitations();
            if (offers.Any(o => o.Block == CourtBlock.Border))
            {
                var closed = offers.First(o => o.Block == CourtBlock.Border);
                var funds = world.PersonalBalance(Nikita);
                Assert.Equal(MeetTier.International,closed.Slot.Meet!.Tier);
                Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(closed with { Block = null },true));
                Assert.Equal(funds,world.PersonalBalance(Nikita));
                Console.WriteLine($"CROSSING {opening} {today:yyyyMMdd} {closed.Slot.Day:yyyyMMdd} blocked");
                if (!sawBorder) SavePriorities(world,"closed-"+opening);
                sawBorder = true;
                if (opening == CoastStart.Suspended) break;
            }
            var choice = offers.Where(o => o.Block == null && !earned.Contains(o.Slot.Meet!.Tier))
                .OrderByDescending(o => o.Slot.Meet!.Tier).FirstOrDefault();
            if (choice == null)
            {
                sim.AdvanceTo(today.AddDays(7));
                continue;
            }
            var day = choice.Slot.Day;
            var invite = choice.Slot.Meet!;
            Assert.Equal(sport, invite.Sport);
            Assert.Equal(Math.Min(6,2 * career.Sport!.Count(s => s.Meet?.Tier == invite.Tier &&
                s.Meet.Sport == sport && s.Result == CourtResult.Completed)),invite.Practice);
            if (invite.Permit)
            {
                Assert.Equal(CoastAgreement.PermitDays,invite.LeadDays);
                Assert.Equal(5,day.DayNumber - today.DayNumber);
                var late = CoastsLoad(world);
                var traveller = CampaignSimulator.ForLivePilot(late);
                traveller.AdvanceTo(today.AddDays(1));
                var missed = traveller.HallInvitations().Single(o => o.Slot.Day == day);
                Assert.Equal(CourtBlock.Departure,missed.Block);
                Assert.Throws<InvalidOperationException>(() => traveller.RegisterForCourt(choice,true));
                SavePriorities(late,"late");
            }
            Assert.Equal(certificate.Record,invite.Certificate);
            Assert.Contains(career.Sport!,s => s.Record == invite.Source && s.Result == CourtResult.Completed);
            Assert.True(day.DayNumber - today.DayNumber >= invite.LeadDays);
            Assert.Equal(invite.Tier == MeetTier.International,world.CountryOf(player.ClubAffinity) != world.CountryOf(invite.Host));
            Assert.Equal(invite.Tier == MeetTier.City,invite.Fare == 0);
            Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(choice));
            Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(choice with {
                Slot = choice.Slot with { Meet = invite with { Skill = 100 } }
            },true));
            if (opening == CoastStart.None || invite.Tier == MeetTier.International)
                SavePriorities(world,$"meet-{opening}-{invite.Tier}-{week}");
            int spendable = sim.PersonalFreeHours(day);
            int receipts = world.Transactions.Count;
            var booking = sim.RegisterForCourt(choice,true);
            if (day > today)
            {
                Assert.Equal(receipts,world.Transactions.Count);
                Assert.Equal(spendable - choice.Slot.Hours,sim.PersonalFreeHours(day));
                WithSave(path =>
                {
                    var store = new JsonCampaignStore();
                    store.Save(world,path,compress:true);
                    var other = store.Load(path);
                    var copy = CampaignSimulator.ForLivePilot(other);
                    copy.WithdrawFromCourt(booking.Reservation);
                    Assert.Equal(spendable,copy.PersonalFreeHours(day));
                    Assert.Equal(receipts,other.Transactions.Count);
                    Assert.Null(other.Career!.Sport![^1].Placement);
                    store.Save(other,path);
                    Assert.Equal(CourtResult.Withdrawn,store.Load(path).Career!.Sport![^1].Result);
                });
            }
            var replay = CoastsLoad(world);
            sim.AdvanceTo(day);
            CampaignSimulator.ForLivePilot(replay).AdvanceTo(day);
            var record = career.Sport![^1];
            Assert.Equal(record,replay.Career!.Sport![^1]);
            Assert.Equal(CourtResult.Completed, record.Result);
            var scored = record.Placement!;
            Assert.Equal(4,scored.Table().Distinct().Count());
            if (scored.Place() == 4 && invite.Tier is MeetTier.Regional or MeetTier.National)
                Assert.DoesNotContain(sim.HallInvitations(),o => o.Slot.Meet!.Source == record.Record);
            Assert.Equal(-choice.Fee, world.Transactions.Single(t => t.Id == record.Charge).Amount);
            Assert.Equal(skill,career.HallRecord(sport,day));
            Assert.Equal(reputation,career.Reputation);
            Assert.DoesNotContain(world.Organizations.Values,g => g.Members.ContainsKey(Nikita));
            Console.WriteLine($"MEET {opening} week={week} {today:yyyyMMdd} {day:yyyyMMdd} {invite.Tier} {choice.Fee} place={scored.Place()} permit={invite.Permit}");
            if (invite.Tier == MeetTier.City || scored.Place() <= 3 || invite.Tier == MeetTier.International)
                earned.Add(invite.Tier);
            if (invite.Tier == MeetTier.International)
            {
                WithSave(path =>
                {
                    var store = new JsonCampaignStore();
                    store.Save(world,path);
                    var text = File.ReadAllText(path);
                    Assert.Equal(record,store.Load(path).Career!.Sport![^1]);
                    void Reject(Action<JsonNode,JsonNode> change)
                    {
                        var root = JsonNode.Parse(text)!;
                        Assert.Equal(256,root["FormatVersion"]!.GetValue<int>());
                        change(root,root["PersonalCareer"]!["Sport"]!.AsArray().Last()!);
                        File.WriteAllText(path,root.ToJsonString());
                        Assert.Throws<InvalidDataException>(() => store.Load(path));
                    }
                    Reject((r,_) => r["FormatVersion"] = 255);
                    Reject((_,s) => s["Placement"]!["Player"] = 101);
                    Reject((_,s) => s["Meet"]!["Fare"] = 0);
                    Reject((_,s) => s["Meet"]!["Source"]!["Value"] = Guid.Empty);
                    Reject((_,s) => s["Meet"]!["LeadDays"] = 0);
                    Reject((_,s) => s["Meet"]!["Tier"] = 0);
                });
            }
            sim.AdvanceTo(day.AddDays(2));
            sim.DoPersonalActivity(PersonalActionKind.Rest);
        }
        if (opening == CoastStart.Suspended) Assert.True(sawBorder);
        else Assert.Equal(4,earned.Count);
    }
}
