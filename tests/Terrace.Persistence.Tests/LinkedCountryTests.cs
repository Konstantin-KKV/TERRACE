using System.Diagnostics;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class LinkedCountryTests
{
    private static string NewFile() => Path.Combine(Directory.CreateTempSubdirectory("terrace-linked-").FullName, "save.json");
    private readonly JsonCampaignStore _store = new();

    [Fact]
    public void OneWorldCanFollowEitherLeagueWithoutRecreatingTheOther()
    {
        var clock = Stopwatch.StartNew();
        var starts = CircuitStarts.LinkedOptions();
        Assert.Equal(67,starts.Select(s => s.Group).Distinct().Count());
        var first = starts.First(s => s.City.Name == "Dresden");
        var second = starts.First(s => s.City.Name == "Niš");
        var world = CircuitStarts.CreateLinked(99,first.Group);
        var original = world.CircuitOrigin;
        Assert.Equal(CircuitStarts.Germany, original!.Key);
        Assert.Equal(CircuitStarts.Serbia, world.LinkedCircuit!.Key);
        var path = NewFile();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2028,7,1));
        var firstWave = CheckCohort(world, 2027);
        Assert.DoesNotContain(world.Organizations[first.Group].Members.Keys, firstWave.Contains);
        Assert.Single(world.History,h => h.Type == LeagueCalendar.CutRecord);
        Assert.Equal(4,world.History.Count(h => h.Type == LeagueCalendar.MoveRecord));
        var results = world.Fixtures.Where(f => f.Result != null).ToArray();
        Assert.True(results.Length > 1600);
        Assert.True(world.IsBackgroundClub(second.Club.Id));
        var local = world.Organizations[first.Group];
        var away = world.Organizations[second.Group];
        Assert.Contains(world.Transactions, t => t.Destination == second.Group.Value.ToString());
        var before = world.History.Count;
        world.SelectOrganization(second.Group);
        Assert.Same(away,world.Organizations[second.Group]);
        Assert.Equal(before,world.History.Count);
        Assert.False(world.IsBackgroundClub(second.Club.Id));
        Assert.True(world.IsBackgroundClub(first.Club.Id));
        _store.Save(world,path,compress:true);
        var copy = _store.Load(path);
        Assert.Equal(CircuitStarts.Serbia,copy.ActiveCircuit!.Key);
        Assert.Equal(original,copy.CircuitOrigin);
        Assert.Equal(away.Cash,copy.Organizations[second.Group].Cash);
        Assert.Equal(away.Members,copy.Organizations[second.Group].Members);
        Assert.Equal(results,copy.Fixtures.Where(f => f.Result != null));
        Assert.Equal(world.Memories,copy.Memories);
        foreach (var state in new[] { world,copy })
        {
            state.SelectOrganization(first.Group);
            Assert.Equal(local.Cash,state.Organizations[first.Group].Cash);
            Assert.Equal(local.Members,state.Organizations[first.Group].Members);
            Assert.Equal(CircuitStarts.Germany,state.ActiveCircuit!.Key);
            CampaignSimulator.ForLivePilot(state).AdvanceTo(new DateOnly(2028,9,3));
        }
        foreach (var state in new[] { world,copy })
        {
            var nextWave = CheckCohort(state, 2028);
            Assert.False(nextWave.Overlaps(firstWave));
            var accepted = state.MembershipCandidacies.Where(b => b.NominatedByNpc
                && firstWave.Contains(b.CharacterId) && b.Status == CandidacyStatus.Admitted).ToArray();
            Assert.NotEmpty(accepted);
            Assert.All(accepted,b =>
            {
                Assert.NotEqual(first.Group,b.OrganizationId);
                Assert.NotNull(b.Recommendation);
                Assert.Equal(state.Characters[b.CharacterId].ClubAffinity,state.Organizations[b.OrganizationId].ClubId);
            });
        }
        var other = NewFile();
        _store.Save(world,path);
        _store.Save(copy,other);
        Assert.True(File.ReadAllBytes(path).AsSpan().SequenceEqual(File.ReadAllBytes(other)));
        Console.WriteLine($"PAIRED_2Y ms={clock.ElapsedMilliseconds} results={results.Length} memories={copy.Memories.Count} bytes={new FileInfo(path).Length}");
    }

    private static HashSet<CharacterId> CheckCohort(WorldState world, int year)
    {
        var ids = new HashSet<CharacterId>();
        var births = world.History.Where(h => h.Type == SupporterIntake.HistoryType).ToDictionary(h => h.Id);
        foreach (var edition in world.Circuits)
        {
            var calendar = edition.Schedule!;
            var clubs = edition.Regions.Single().Memberships;
            for (var i = 0; i < clubs.Length; i++)
            {
                var club = new ClubId(clubs[i].Club);
                var slot = 100000 + calendar.Code * 1000 + i + 1;
                var entry = births[SupporterIntake.HistoryIdFor(year, slot)];
                var person = world.Characters[SupporterIntake.CharacterIdFor(year, slot)];
                Assert.True(ids.Add(person.Id));
                Assert.Equal(club, person.ClubAffinity);
                Assert.Equal(18, person.Age(entry.Date));
                Assert.Contains(person.Id.Value,entry.RelatedEntityIds);
                Assert.Contains(club.Value,entry.RelatedEntityIds);
                var match = Assert.Single(world.Seasons.Where(s => entry.RelatedEntityIds.Contains(s.Id.Value)));
                Assert.True(calendar.IsScheduledSeason(match, entry.Date));
                Assert.Contains(club,match.Participants);
            }
        }
        Assert.Equal(54,ids.Count);
        return ids;
    }

    [Fact]
    public void ExistingCalendarCatchesUpOnceWithoutCreatingPastGenerationsOrDisclosingPrivateRecords()
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Germany, 99, null);
        var target = new DateOnly(2028,9,5);
        new CampaignSimulator(world,recurringPilotSeasons:true).AdvanceTo(target);
        var path = NewFile();
        _store.Save(world,path,compress:true);
        var copy = _store.Load(path);
        var sim = CampaignSimulator.ForLivePilot(copy);
        var clubs = copy.Circuits.Single().Regions.Single().Memberships.Select(m => new ClubId(m.Club)).ToArray();
        Assert.All(clubs,club => Assert.Null(sim.RecentPublicArrival(club)));
        sim.AdvanceTo(target.AddDays(1));
        sim.AdvanceTo(target.AddDays(2));
        foreach (var club in clubs)
        {
            var entry = Assert.Single(copy.History.Where(h => h.Type == SupporterIntake.HistoryType
                && h.RelatedEntityIds.Contains(club.Value)));
            Assert.Equal(target.AddDays(1),entry.Date);
            var arrival = sim.RecentPublicArrival(club);
            Assert.True(arrival.HasValue);
            Assert.Contains(arrival.Value.Person.Id.Value,entry.RelatedEntityIds);
            Assert.DoesNotContain(copy.Organizations.Values,o => o.Members.ContainsKey(arrival.Value.Person.Id));
            copy.History[copy.History.IndexOf(entry)] = entry with { RestrictedTo = [copy.Organizations.Keys.First()] };
            Assert.Null(sim.RecentPublicArrival(club));
        }
    }

    [Fact]
    public void RebuildingAdvanceIndexesAcrossAWindowOfBookingsAndKickoffsKeepsTheSameReceipts()
    {
        var world = CircuitStarts.CreateLinked(99, null);
        var original = NewFile();
        _store.Save(world, original);
        var daily = _store.Load(original);
        var ordinary = CampaignSimulator.ForLivePilot(world);
        var chunked = CampaignSimulator.ForLivePilot(daily);
        var limit = new DateOnly(2026, 9, 21);
        ordinary.AdvanceTo(limit);
        while (daily.CurrentDate < limit)
            chunked.AdvanceTo(daily.CurrentDate.AddDays(1));
        Assert.Contains(world.MatchdayPlans, p => p.Outcome is { Attendance: > 0 });
        Assert.NotEmpty(world.GuestSectors);
        var split = NewFile();
        _store.Save(world, original);
        _store.Save(daily, split);
        Assert.True(File.ReadAllBytes(original).AsSpan().SequenceEqual(File.ReadAllBytes(split)));
    }

    [Fact]
    public void RemoteRoutineScoresAreSharedMonthlyWhileAllActualFixturesSurvive()
    {
        var world = CircuitStarts.CreateLinked(2026,null);
        var starts = CircuitStarts.LinkedOptions();
        var far = starts.First(s => s.City.Name == "Dresden");
        var near = starts.First(s => s.City.Name == "Niš");
        var sim = new CampaignSimulator(world);
        sim.AdvanceTo(new DateOnly(2026,9,30));
        int Reports(CircuitStart choice,int month)
        {
            var person = world.Organizations[choice.Group].Members.Keys.First();
            return world.Memories.Count(m => m.CharacterId == person && m.Date.Month == month && m.Summary == "A fixture was played.");
        }
        int Played(CircuitStart choice,int month) => world.Fixtures.Count(f => f.Date.Month == month && f.Result != null
            && (f.HomeClubId == choice.Club.Id || f.AwayClubId == choice.Club.Id));
        Assert.True(Played(far,9)>1);
        Assert.Equal(1,Reports(far,9));
        Assert.Equal(Played(near,9),Reports(near,9));
        world.SelectOrganization(far.Group);
        sim.AdvanceTo(new DateOnly(2026,10,31));
        Assert.True(Played(far,10)>1);
        Assert.Equal(Played(far,10),Reports(far,10));
        Assert.Equal(1,Reports(near,10));
        Assert.Equal(world.Fixtures.Count(f => f.Result != null),world.History.Count(h=>h.Type=="FixtureResult"));
    }

    [Fact]
    public void APersonalVisitAndItsCountrySurviveAnUnrelatedGroupSelection()
    {
        var world = CircuitStarts.CreateLinked(101,null);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var visitor = world.Organizations[owner].Members.Keys.Skip(1).First();
        sim.BeginPersonalCareer(visitor);
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        var other = CircuitStarts.CountryOptions(CircuitStarts.Germany).Last();
        world.SelectOrganization(other.Group);
        var path = NewFile();
        _store.Save(world,path);
        var copy = _store.Load(path);
        Assert.Equal(visit.Receipt,Assert.Single(copy.Career!.CityVisits!).Receipt);
        Assert.Equal(CircuitStarts.Serbia,copy.ActiveCircuit!.Key);
        Assert.True(copy.IsBackgroundClub(other.Club.Id));
        CampaignSimulator.ForLivePilot(copy).SetPersonalMode(false);
        Assert.Equal(CircuitStarts.Germany,copy.ActiveCircuit!.Key);
        Assert.False(copy.IsBackgroundClub(other.Club.Id));
        Assert.Equal(world.PersonalBalance(visitor),copy.PersonalBalance(visitor));
    }

    [Fact]
    public void MidMonthRepeatedAdvancesUseTheSameDiaryAsOneLongAdvance()
    {
        var direct = CircuitStarts.CreateLinked(909,null);
        var staged = CircuitStarts.CreateLinked(909,null);
        var until = new DateOnly(2026,10,31);
        CampaignSimulator.ForLivePilot(direct).AdvanceTo(until);
        var file = NewFile();
        var sim = CampaignSimulator.ForLivePilot(staged);
        for (int i = 0; i < 10; i++) sim.AdvanceTo(staged.CurrentDate.AddDays(7));
        _store.Save(staged,file,compress:true);
        var copy = _store.Load(file);
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(until);
        Assert.Equal(direct.Memories,copy.Memories);
        Assert.Equal(direct.Transactions,copy.Transactions);
        Assert.Equal(direct.Fixtures,copy.Fixtures);
    }

    [Fact]
    public void RecheckBothEditionsAndRefuseUnpinnedCalendar()
    {
        var path = NewFile();
        var world = CircuitStarts.CreateLinked(43,null);
        _store.Save(world,path);
        var raw = File.ReadAllText(path);
        Assert.Equal(49,JsonNode.Parse(raw)!["FormatVersion"]!.GetValue<int>());
        void Reject(Action<JsonNode> edit)
        {
            var data = JsonNode.Parse(raw)!;
            edit(data);
            File.WriteAllText(path,data.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>_store.Load(path));
        }
        Reject(d => d["LinkedCircuit"]!["Digest"] = "stale");
        Reject(d => d["LinkedCircuit"]!["Key"] = CircuitStarts.Serbia);
        Reject(d => d["LinkedCircuit"] = null);
        Reject(d => d["FormatVersion"] = 48);
        Reject(d => { d["LinkedCircuit"] = null; d["FormatVersion"] = 44; });
        var match = world.Seasons.First(s => s.CompetitionId == world.Calendars[1].Upper).FixtureIds.First();
        Reject(d => d["Fixtures"]!.AsArray().First(x=>x!["Id"]!.GetValue<Guid>() == match.Value)!["Date"] = "2026-07-03");
    }
}
