using System.Reflection;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

/// <summary>
/// NPC community events after a completed pilot season. These tests rely on the simulator wiring of the
/// <c>autonomousCommunityEvents</c> option and on <c>PlanNpcCommunityEvents</c> being called after the day's seasons complete.
/// </summary>
public sealed class AutonomousCommunityEventsTests
{
    private static readonly DateOnly PilotCompletion = new(2026, 9, 18);
    private static readonly ClubId RedStars = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    private static readonly ClubId WhiteBorough = new(Guid.Parse("10000000-0000-0000-0000-000000000002"));

    private static (WorldState World, OrganizationId Player, OrganizationId Npc) Pilot()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player).Id;
        return (world, player, npc);
    }

    private static bool ClubPlays(WorldState world, ClubId club, DateOnly date) =>
        world.Fixtures.Any(item => item.Date == date && (item.HomeClubId == club || item.AwayClubId == club));

    private static DateOnly FirstFreeDate(WorldState world, DateOnly from)
    {
        var date = from;
        while (ClubPlays(world, RedStars, date)) date = date.AddDays(1);
        return date;
    }

    private static string Account(OrganizationId id) => id.Value.ToString();

    [Fact]
    public void Npc_group_pays_for_one_local_culture_event_without_consent_and_the_normal_resolver_archives_it()
    {
        var (world, player, npc) = Pilot();
        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        simulator.AdvanceTo(PilotCompletion.AddDays(-1));
        Assert.Empty(world.CommunityEvents);
        var cashBefore = world.Organizations[npc].Cash;

        simulator.AdvanceTo(PilotCompletion);
        Assert.True(world.Seasons.Single().IsComplete);
        var scheduled = Assert.Single(world.CommunityEvents);
        Assert.Equal(npc, scheduled.OrganizationId);
        // Two members (one cultural worker) can only staff the local culture event.
        Assert.Equal(CommunityEventKind.Culture, scheduled.Kind);
        Assert.Equal(CommunityEventScale.Local, scheduled.Scale);
        Assert.Equal(PilotCompletion, scheduled.ScheduledOn);
        Assert.Equal(FirstFreeDate(world, PilotCompletion.AddDays(2)), scheduled.EventDate);
        Assert.Null(scheduled.FundId);
        Assert.Equal(35m, scheduled.Cost);

        var receipt = Assert.Single(world.Transactions, item => item.Id == scheduled.TransactionId);
        Assert.Equal(-35m, receipt.Amount);
        Assert.Equal(Account(npc), receipt.Source);
        Assert.Equal(CommunityEventCatalog.LedgerCategory, receipt.Category);
        var today = world.Transactions.Where(item => item.Date == PilotCompletion && (item.Source == Account(npc) || item.Destination == Account(npc)));
        Assert.Equal(cashBefore + today.Sum(item => item.Amount), world.Organizations[npc].Cash);

        // Scheduled through the ordinary internal record, linked to the season and not visible to the player; no command was issued.
        var record = world.History.Single(item => item.Id == scheduled.SchedulingHistoryId);
        Assert.Equal("CommunityEventScheduled", record.Type);
        Assert.Contains(world.Seasons.Single().Id.Value, record.RelatedEntityIds);
        Assert.Null(simulator.HistoryTextFor(record.Id, player));
        Assert.Empty(simulator.CommunityEventsOf(player));

        simulator.AdvanceTo(scheduled.EventDate);
        var outcome = Assert.IsType<CommunityEventOutcome>(Assert.Single(world.CommunityEvents).Outcome);
        Assert.Equal(CommunityEventResult.Completed, outcome.Result);
        Assert.Equal(2, outcome.Participants.Count);
        Assert.Null(outcome.TraditionHistoryId);
        var collectible = Assert.Single(simulator.CollectiblesOf(npc));
        Assert.Equal(outcome.CollectibleId, collectible.Id);
        Assert.Equal(scheduled.Id, collectible.SourceEventId);
        Assert.Equal(outcome.Impact, simulator.CommunityStanding(npc));
        Assert.Empty(simulator.CollectiblesOf(player));
    }

    [Fact]
    public void Option_off_freezes_the_policy()
    {
        var (world, _, _) = Pilot();
        var simulator = new CampaignSimulator(world);
        simulator.AdvanceTo(PilotCompletion.AddDays(31));
        Assert.True(world.Seasons.Single().IsComplete);
        Assert.Empty(world.CommunityEvents);
        Assert.DoesNotContain(world.Transactions, item => item.Category == CommunityEventCatalog.LedgerCategory);
    }

    [Fact]
    public void Selected_group_is_protected_and_a_switched_away_group_becomes_eligible()
    {
        var (world, player, npc) = Pilot();
        world.SelectOrganization(npc);
        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        var protectedCash = world.Organizations[npc].Cash;
        simulator.AdvanceTo(PilotCompletion);

        Assert.Empty(simulator.CommunityEventsOf(npc));
        Assert.DoesNotContain(world.Transactions, item => item.Source == Account(npc) && item.Category == CommunityEventCatalog.LedgerCategory);
        Assert.True(world.Organizations[npc].Cash >= protectedCash);
        var unselected = Assert.Single(world.CommunityEvents);
        Assert.Equal(player, unselected.OrganizationId);
    }

    [Fact]
    public void A_fixture_day_moves_the_event_to_the_next_free_date()
    {
        var (world, _, npc) = Pilot();
        var expected = FirstFreeDate(world, PilotCompletion.AddDays(2));
        world.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000001")), WhiteBorough, RedStars, expected)
        {
            Kind = FootballFixtureKind.Club,
            Provenance = DataProvenance.Fictional
        });
        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        simulator.AdvanceTo(PilotCompletion);

        var scheduled = Assert.Single(world.CommunityEvents);
        Assert.Equal(npc, scheduled.OrganizationId);
        Assert.Equal(FirstFreeDate(world, expected.AddDays(1)), scheduled.EventDate);
        Assert.False(ClubPlays(world, RedStars, scheduled.EventDate));
    }

    [Fact]
    public void One_event_per_season_and_a_repeated_call_or_reload_adds_nothing()
    {
        var (world, _, npc) = Pilot();
        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        simulator.AdvanceTo(PilotCompletion);
        var scheduled = Assert.Single(world.CommunityEvents);
        var (history, transactions, memories, cash) = (world.History.Count, world.Transactions.Count, world.Memories.Count, world.Organizations[npc].Cash);

        var plan = typeof(CampaignSimulator).GetMethod("PlanNpcCommunityEvents", BindingFlags.NonPublic | BindingFlags.Instance)!;
        plan.Invoke(simulator, new object[] { PilotCompletion });
        var reloaded = new CampaignSimulator(world, autonomousCommunityEvents: true);
        plan.Invoke(reloaded, new object[] { PilotCompletion });

        Assert.Single(world.CommunityEvents);
        Assert.Equal((history, transactions, memories, cash),
            (world.History.Count, world.Transactions.Count, world.Memories.Count, world.Organizations[npc].Cash));

        // Later days are not completion dates; the group keeps the rest of its cash until the next completed season.
        reloaded.AdvanceTo(PilotCompletion.AddDays(60));
        Assert.Equal(scheduled.Id, Assert.Single(world.CommunityEvents).Id);
    }

    [Fact]
    public void A_group_that_cannot_afford_or_staff_an_event_keeps_its_cash()
    {
        var (world, _, npc) = Pilot();
        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        simulator.AdvanceTo(PilotCompletion.AddDays(-1));
        var group = world.Organizations[npc];
        // One unit short of the local culture event once a month's dues are held back.
        var shortCash = world.MonthlyDues(group, PilotCompletion) + 34m;
        world.Organizations[npc] = group with { Cash = shortCash };

        simulator.AdvanceTo(PilotCompletion);
        Assert.Empty(world.CommunityEvents);
        Assert.Equal(shortCash, world.Organizations[npc].Cash);
        Assert.DoesNotContain(world.Transactions, item => item.Category == CommunityEventCatalog.LedgerCategory);

        var (staffed, _, staffedNpc) = Pilot();
        var shortRoster = new CampaignSimulator(staffed, autonomousCommunityEvents: true);
        shortRoster.AdvanceTo(PilotCompletion.AddDays(-1));
        var thin = staffed.Organizations[staffedNpc];
        thin.Members[thin.Members.Keys.First(id => id != thin.LeaderId)] = MembershipStatus.InactiveMember;
        staffed.Organizations[staffedNpc] = thin with { Cash = 5000m };
        shortRoster.AdvanceTo(PilotCompletion);
        Assert.Empty(staffed.CommunityEvents);
        Assert.Equal(5000m, staffed.Organizations[staffedNpc].Cash);
    }

    [Fact]
    public void A_larger_roster_holds_the_open_event_its_skills_favour()
    {
        var (world, _, npc) = Pilot();
        var group = world.Organizations[npc];
        // Railway Terrace's Pavel (strategy) and Elena (culture, community) plus four supporters: three community workers,
        // two strategists and one cultural worker in all.
        foreach (var name in new[] { "Nikita Lebedev", "Sofia Volkov", "Irina Belova" })
            group.Members[world.Characters.Values.Single(item => item.Name == name).Id] = MembershipStatus.RegularMember;
        group.Members[CampaignFactory.PilotVeraId] = MembershipStatus.RegularMember;
        world.Organizations[npc] = group with { Cash = 1000m };

        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        simulator.AdvanceTo(PilotCompletion);
        var scheduled = Assert.Single(world.CommunityEvents);
        Assert.Equal(CommunityEventKind.Charity, scheduled.Kind);
        Assert.Equal(CommunityEventScale.Open, scheduled.Scale);
        Assert.Equal(5, scheduled.RequiredParticipants);
        Assert.Equal(90m, scheduled.Cost);
        Assert.True(scheduled.EventDate.DayNumber - PilotCompletion.DayNumber >= 5);
    }

    [Fact]
    public void A_completed_story_evening_is_repeated_and_becomes_a_tradition_through_the_resolver()
    {
        var (world, _, npc) = Pilot();
        var group = world.Organizations[npc];
        foreach (var name in new[] { "Nikita Lebedev", "Sofia Volkov", "Irina Belova" })
            group.Members[world.Characters.Values.Single(item => item.Name == name).Id] = MembershipStatus.RegularMember;
        group.Members[CampaignFactory.PilotVeraId] = MembershipStatus.RegularMember;
        world.Organizations[npc] = group with { Cash = 1000m };
        var earlier = new DateOnly(2026, 6, 20);
        world.CommunityEvents.Add(new CommunityEvent(new CommunityEventId(Guid.Parse("7c000000-0000-0000-0000-000000000001")), npc,
            CommunityEventKind.Culture, CommunityEventScale.Local, "Stand story evening", "Moscow", "a back room of the station cafe",
            earlier.AddDays(-5), earlier, 2, 35m, null, Guid.Parse("7c000000-0000-0000-0000-000000000002"),
            new EventId(Guid.Parse("7c000000-0000-0000-0000-000000000003")))
        {
            Outcome = new CommunityEventOutcome(earlier, CommunityEventResult.Completed, Array.Empty<CharacterId>(), 5, null,
                new EventId(Guid.Parse("7c000000-0000-0000-0000-000000000004")), null, null)
        });

        var simulator = new CampaignSimulator(world, autonomousCommunityEvents: true);
        simulator.AdvanceTo(PilotCompletion);
        var scheduled = Assert.Single(world.CommunityEvents, item => item.Outcome is null);
        // Charity has more skilled members, but a repeat of the culture event makes it a tradition.
        Assert.Equal(CommunityEventKind.Culture, scheduled.Kind);
        Assert.Equal(CommunityEventScale.Open, scheduled.Scale);

        simulator.AdvanceTo(scheduled.EventDate);
        var outcome = world.CommunityEvents.Single(item => item.Id == scheduled.Id).Outcome!;
        Assert.Equal(CommunityEventResult.Completed, outcome.Result);
        Assert.NotNull(outcome.TraditionHistoryId);
        Assert.NotNull(outcome.CollectibleId);
        Assert.Equal("CommunityTraditionEstablished", world.History.Single(item => item.Id == outcome.TraditionHistoryId).Type);
    }

    [Theory]
    [InlineData(true, false, 65, CommunityEventKind.Tournament)]
    [InlineData(true, false, 59, CommunityEventKind.Culture)]
    [InlineData(true, true, 100, CommunityEventKind.Culture)]
    [InlineData(false, false, 100, CommunityEventKind.Culture)]
    public void Only_the_first_affordable_gathering_after_an_npc_retirement_can_break_an_unstaffed_tradition(
        bool retirement, bool keepHost, int spendable, CommunityEventKind expected)
    {
        var (world, _, npc) = Pilot();
        CampaignSimulator Resume() => new(world, recurringPilotSeasons: true, autonomousSuccession: true, autonomousCommunityEvents: true);
        var game = Resume();
        game.AdvanceTo(new DateOnly(2028, 1, 1));
        var tradition = Assert.Single(world.CommunityEvents, e => e.Outcome?.TraditionHistoryId != null);
        var founder = world.Organizations[npc].LeaderId!.Value;
        var host = world.Organizations[npc].Members.Keys.Single(id => id != founder);
        if (!keepHost) game.ChangeMembershipStatus(npc, host, MembershipStatus.FormerMember);
        foreach (var name in new[] { "Nikita Lebedev", "Irina Belova", "Vera Antonova" })
            game.RecruitMember(npc, world.Characters.Values.Single(c => c.Name == name).Id);
        var successor = world.Characters.Values.Single(c => c.Name == "Nikita Lebedev").Id;
        game.ChangeMembershipStatus(npc, successor, MembershipStatus.ActiveMember);
        if (retirement)
            world.Characters[founder] = world.Characters[founder] with { BirthDate = new DateOnly(1963, 5, 1) };
        else
            game.SetLeader(npc, successor);
        var end = world.Fixtures.Where(f => f.Date.Year == 2028).Max(f => f.Date);
        game.AdvanceTo(end.AddDays(-1));
        // The experienced host is first in line when still on the roster.
        Assert.Equal(retirement && keepHost ? host : successor, world.Organizations[npc].LeaderId);
        var appointment = Assert.Single(world.History, h => h.Type == "LeadershipSuccession" && h.RelatedEntityIds.Contains(npc.Value));
        var group = world.Organizations[npc];
        var reserve = world.MonthlyDues(group, end);
        world.Organizations[npc] = group with { Cash = reserve + spendable };

        Resume().AdvanceTo(end);
        var booking = Assert.Single(world.CommunityEvents, e => e.OrganizationId == npc && e.ScheduledOn == end);
        Assert.Equal(expected, booking.Kind);
        var scheduled = world.History.Single(h => h.Id == booking.SchedulingHistoryId);
        Assert.Equal(expected == CommunityEventKind.Tournament, scheduled.RelatedEntityIds.Contains(appointment.Id.Value));
        Assert.Equal(reserve + spendable - booking.Cost, world.Organizations[npc].Cash);
        Assert.True(world.Organizations[npc].Cash >= reserve);
        Assert.Equal(-booking.Cost, Assert.Single(world.Transactions, t => t.Id == booking.TransactionId).Amount);
        Resume().AdvanceTo(new DateOnly(2029, 11, 1));
        Assert.Contains(world.Collectibles, c => c.SourceEventId == booking.Id);
        Assert.Equal(tradition, Assert.Single(world.CommunityEvents, e => e.Outcome?.TraditionHistoryId != null));
        var next = Assert.Single(world.CommunityEvents, e => e.OrganizationId == npc && e.ScheduledOn.Year == 2029);
        Assert.Equal(CommunityEventKind.Culture, next.Kind);
        Assert.DoesNotContain(appointment.Id.Value, world.History.Single(h => h.Id == next.SchedulingHistoryId).RelatedEntityIds);
    }
}
