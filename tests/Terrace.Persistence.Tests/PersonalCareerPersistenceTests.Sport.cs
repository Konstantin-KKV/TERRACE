using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Court_uses_private_time_and_money_and_cannot_promote_an_independent_supporter()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var now = world.CurrentDate;
        var career = world.Career!;
        var person = world.Characters[Nikita];
        var before = career.Conditioning(person, now);
        var skill = person.Skills.ToArray();
        var funds = world.PersonalBalance(Nikita);
        var time = sim.PersonalFreeHours(now);
        var opening = sim.CourtCalendar().First();
        Assert.Null(opening.Block);
        Assert.Equal(now, opening.Slot.Day);
        Assert.Equal(CourtClass.Football, opening.Slot.Class);
        Assert.Null(career.Sport);
        var reputation = career.Reputation;
        var receipt = sim.RegisterForCourt(opening);
        Assert.Equal(CourtResult.Completed, receipt.Result);
        Assert.Equal(time - 3, sim.PersonalFreeHours(now));
        Assert.Equal(funds - 8, world.PersonalBalance(Nikita));
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(opening));
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawFromCourt(receipt.Reservation));
        Assert.Equal(2, sim.PersonalHistory(Nikita).Count(e => e.Type is CourtSession.Booked or CourtSession.Settled));
        Assert.Empty(sim.PersonalHistory(Mikhail));
        Assert.Null(sim.PublishedNewsItem(world.SelectedOrganizationId!.Value, receipt.Record!.Value));
        var profile = career.Conditioning(person, now);
        Assert.True(profile.FootballSkill > 0 && profile.Fitness > before.Fitness && profile.Stamina < before.Stamina);
        Assert.Equal(18, profile.Fatigue);
        Assert.Equal(reputation, career.Reputation);
        Assert.Equal(skill, person.Skills.ToArray());
        Assert.DoesNotContain(world.Organizations.Values, g => g.Members.ContainsKey(Nikita));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            Assert.Equal(profile,active.Career!.Conditioning(active.Characters[Nikita],now));
            var resumed = CampaignSimulator.ForLivePilot(active);
            var fitness = resumed.CourtCalendar().First(o => o.Slot.Class == CourtClass.Fitness);
            Assert.Null(fitness.Block);
            var hours = resumed.PersonalFreeHours(fitness.Slot.Day);
            resumed.RegisterForCourt(fitness);
            Assert.Equal(hours - 2,resumed.PersonalFreeHours(fitness.Slot.Day));
            Assert.Equal(funds - 8,active.PersonalBalance(Nikita));
            Assert.Throws<InvalidOperationException>(() => resumed.RegisterForCourt(fitness));
            resumed.SetPersonalMode(false);
            store.Save(active,path);
            active = store.Load(path);
            resumed = CampaignSimulator.ForLivePilot(active);
            resumed.AdvanceTo(fitness.Slot.Day);
            var done = active.Career!.Sport![1];
            Assert.Equal(CourtResult.Completed,done.Result);
            Assert.Equal(hours - 2,resumed.PersonalFreeHours(fitness.Slot.Day));
            Assert.Equal(-4,active.Transactions.Single(t => t.Id == done.Charge).Amount);
            var after = active.Career.Conditioning(active.Characters[Nikita],active.CurrentDate);
            Assert.Equal(profile.FootballSkill,after.FootballSkill);
            Assert.True(after.Fitness > profile.Fitness);
            store.Save(active,path);
            active = store.Load(path);
            CampaignSimulator.ForLivePilot(active).AdvanceTo(active.CurrentDate.AddDays(1));
            Assert.Equal(2,active.Transactions.Count(t => t.Category == "Personal: " + CourtSession.Payment));
            Assert.Equal(2,active.Career!.Sport!.Count);
        });
    }

    [Fact]
    public void Withdrawal_releases_time_without_a_fee_and_locks_that_session()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        var money = world.PersonalBalance(Nikita);
        var next = sim.CourtCalendar().First(o => o.Slot.Class == CourtClass.Fitness);
        var hours = sim.PersonalFreeHours(next.Slot.Day);
        var held = sim.RegisterForCourt(next);
        Assert.Equal(hours - 2, sim.PersonalFreeHours(next.Slot.Day));
        var cancelled = sim.WithdrawFromCourt(held.Reservation);
        Assert.Equal(CourtResult.Withdrawn,cancelled.Result);
        Assert.Equal(hours,sim.PersonalFreeHours(next.Slot.Day));
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawFromCourt(held.Reservation));
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(next));
        Assert.Equal(money,world.PersonalBalance(Nikita));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            Assert.Equal(CourtBlock.Closed, resumed.CourtCalendar().Single(o => o.Slot.Day == next.Slot.Day).Block);
            resumed.AdvanceTo(next.Slot.Day);
            Assert.Equal(cancelled,Assert.Single(loaded.Career!.Sport!));
            Assert.DoesNotContain(loaded.Transactions,t => t.Category == "Personal: " + CourtSession.Payment);
        });
    }

    [Fact]
    public void Age_and_rest_change_recovery_and_failed_check_in_is_free()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        var now = world.CurrentDate;
        var person = world.Characters[Nikita];
        world.Characters[Nikita] = person with { BirthDate = now.AddYears(-17) };
        Assert.All(sim.CourtCalendar(),o => Assert.Equal(CourtBlock.Adults,o.Block));
        world.Characters[Nikita] = person with { BirthDate = now.AddYears(-63) };
        var first = sim.RegisterForCourt(sim.CourtCalendar()[0]);
        Assert.Equal(CourtResult.Completed,first.Result);
        var career = world.Career!;
        Assert.True(career.Conditioning(person,now).DaysToRecover <
            career.Conditioning(world.Characters[Nikita],now).DaysToRecover);
        sim.AdvanceTo(now.AddDays(1));
        var predicted = career.Conditioning(world.Characters[Nikita],now.AddDays(2));
        sim.DoPersonalActivity(PersonalActionKind.Rest);
        Assert.True(career.Conditioning(world.Characters[Nikita],now.AddDays(2)).Fatigue < predicted.Fatigue);
        var held = sim.RegisterForCourt(sim.CourtCalendar().First(o => o.Slot.Class == CourtClass.Fitness));
        career.Health = 10;
        sim.AdvanceTo(held.Day);
        Assert.Equal(CourtResult.RestNeeded,career.Sport![1].Result);
        Assert.Single(world.Transactions.Where(t => t.Category == "Personal: " + CourtSession.Payment));
        Assert.Equal(0,career.CourtHours(held.Day));
    }

    [Fact]
    public void Register_and_personal_receipts_reject_missing_duplicate_or_tampered_entries()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var previous = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.True(previous["FormatVersion"]!.GetValue<int>() < 54);
            Assert.Null(store.Load(path).Career!.Sport);
            previous["FormatVersion"] = 54;
            File.WriteAllText(path,previous.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            sim.RegisterForCourt(sim.CourtCalendar()[0]);
            store.Save(world,path);
            var text = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(text)!;
                Assert.Equal(54,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["Sport"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"] = 52);
            Reject((root,_) => root["PersonalCareer"]!["Sport"] = null);
            Reject((_,s) => s["Rate"] = 0);
            Reject((_,s) => s["Day"] = "2026-07-07");
            Reject((_,s) => s["Charge"] = null);
            Reject((root,_) => root["History"]!.AsArray().Last()!["RestrictedTo"] = null);
            Reject((root,_) => root["Transactions"]!.AsArray().Last()!["Amount"] = -1m);
            Reject((root,_) => root["PersonalCareer"]!["Sport"]!.AsArray().Add(root["PersonalCareer"]!["Sport"]![0]!.DeepClone()));
        });
    }

    [Fact]
    public void Court_keeps_the_quoted_fee_but_rechecks_available_funds_on_arrival()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        var offer = sim.CourtCalendar().First();
        var country = world.CountryOf(world.Characters[Nikita].ClubAffinity)!;
        world.Countries[country.Id] = country with { SimulatedEconomy = EconomyRates.Normal with { Materials = 1.25m } };
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(offer));
        var booking = sim.RegisterForCourt(sim.CourtCalendar().First(s => s.Slot.Class == CourtClass.Fitness));
        world.Countries[country.Id] = country;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            new CampaignSimulator(active).AdvanceTo(booking.Day);
            var payment = active.Career!.Sport![0].Charge;
            Assert.Equal(-5m,active.Transactions.Single(t => t.Id == payment).Amount);
            store.Save(active,path);
            _ = store.Load(path);
        });

        var games = sim.UpcomingPersonalFixtures().Take(2).ToList();
        sim.BookPersonalTrip(games[0].Id,PersonalTravel.HomeTicket);
        sim.BookPersonalTrip(games[1].Id,PersonalTravel.AwayExpress);
        Assert.Equal(3m,world.PersonalBalance(Nikita));
        sim.AdvanceTo(booking.Day);
        Assert.Equal(CourtResult.InsufficientFunds,world.Career!.Sport![0].Result);
        Assert.DoesNotContain(world.Transactions,t => t.Category == "Personal: " + CourtSession.Payment);
    }

    [Fact]
    public void Court_sessions_and_print_work_are_independent_career_paths_over_a_season()
    {
        var art = CampaignFactory.CreateNewCampaign(99);
        var sport = CampaignFactory.CreateNewCampaign(99);
        var artist = CampaignSimulator.ForLivePilot(art);
        var player = CampaignSimulator.ForLivePilot(sport);
        artist.BeginPersonalCareer(Nikita);
        player.BeginPersonalCareer(Nikita);
        for (int i = 0; i < 13; i++)
        {
            var day = art.CurrentDate;
            var option = player.CourtCalendar().First();
            if (option.Block == null) player.RegisterForCourt(option);
            var print = artist.CityCalendar(art.SelectedOrganizationId!.Value).First();
            if (print.Block == null) artist.AttendCitySession(print);
            artist.AdvanceTo(day.AddDays(1));
            player.AdvanceTo(day.AddDays(1));
            artist.DoPersonalActivity(PersonalActionKind.Rest);
            player.DoPersonalActivity(PersonalActionKind.Rest);
            artist.AdvanceTo(day.AddDays(7));
            player.AdvanceTo(day.AddDays(7));
        }
        Assert.True(artist.CareerPractice().HasWorkshopRoutine);
        Assert.False(player.CareerPractice().HasWorkshopRoutine);
        Assert.Null(art.Career!.Sport);
        Assert.Equal(0,art.Career.Conditioning(art.Characters[Nikita],art.CurrentDate).FootballSkill);
        var trained = sport.Career!.Conditioning(sport.Characters[Nikita],sport.CurrentDate);
        Assert.True(trained.FootballSkill > 10 && trained.FootballClasses > 5);
        Assert.Equal(0,trained.Fatigue);
        Assert.DoesNotContain(sport.Organizations.Values,g => g.Members.ContainsKey(Nikita));
        Assert.DoesNotContain(art.Organizations.Values,g => g.Members.ContainsKey(Nikita));
    }
}
