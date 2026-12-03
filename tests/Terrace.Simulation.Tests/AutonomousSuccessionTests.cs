using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class AutonomousSuccessionTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Mikhail = Pilot(1);
    private static readonly CharacterId Pavel = Pilot(3);
    private static readonly CharacterId Elena = Pilot(4);
    private static readonly DateOnly July2027 = new(2027, 7, 1);
    private const string SteppedBack = "NpcLeaderSteppedBack";

    private static CharacterId Pilot(int number) => new(Guid.Parse($"30000000-0000-0000-0000-{number:x12}"));

    private static CampaignSimulator Live(WorldState world, bool succession = true) =>
        new(world, recurringPilotSeasons: true, autonomousSuccession: succession);

    private static DateOnly OpeningOf(WorldState world, int year)
    {
        var season = world.Seasons.Single(item => item.Id == PilotLeagueCalendar.SeasonIdFor(year));
        return season.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id).Date).Min();
    }

    private static void SetBirth(WorldState world, CharacterId id, DateOnly birth) =>
        world.Characters[id] = world.Characters[id] with { BirthDate = birth };

    private static bool IsCrisis(TriggeredEvent item) => item.DefinitionId.Value == "leadership-crisis";

    private static int IndexOf(WorldState world, DateOnly date, string type, Guid related) =>
        world.History.FindIndex(item => item.Date == date && item.Type == type && item.RelatedEntityIds.Contains(related));

    /// <summary>
    /// Builds the 2027 fixture up to the day before the opening: Railway Terrace's one-time crisis already spent, Elena leading
    /// as an active member with a known, trusted tie to Pavel, and Elena aged <paramref name="leaderAgeAtOpening"/> at the opening.
    /// Returns the opening date.
    /// </summary>
    private static DateOnly PrepareHandover(WorldState world, CampaignSimulator simulator, int leaderAgeAtOpening = 65,
        bool birthdayAfterOpening = false)
    {
        simulator.AdvanceTo(July2027);
        Assert.DoesNotContain(world.TriggeredEvents, item => item.OrganizationId == RailwayTerrace && IsCrisis(item));
        simulator.SetLeadershipConfidence(RailwayTerrace, 20);
        simulator.AdvanceTo(July2027.AddDays(1));
        if (simulator.IsPlayerControlled(RailwayTerrace))
        {
            var pending = simulator.PendingPlayerEvents().Single(item => item.OrganizationId == RailwayTerrace && IsCrisis(item));
            simulator.ResolveEvent(pending.Id, "elect-successor");
        }

        var crisis = Assert.Single(world.TriggeredEvents, item => item.OrganizationId == RailwayTerrace && IsCrisis(item));
        Assert.Equal("elect-successor", crisis.SelectedChoiceId);
        var railway = world.Organizations[RailwayTerrace];
        Assert.Equal(Elena, railway.LeaderId);
        Assert.Equal((MembershipStatus.ActiveMember, MembershipStatus.Organizer), (railway.Members[Elena], railway.Members[Pavel]));

        simulator.SetRelationship(new SetRelationshipCommand(Elena, Pavel, 60, 40, IsKnown: true));
        simulator.SetRelationship(new SetRelationshipCommand(Pavel, Elena, 55, 35, IsKnown: true));

        var opening = OpeningOf(world, 2027);
        Assert.True(opening > July2027.AddDays(1));
        var birth = opening.AddYears(-leaderAgeAtOpening);
        SetBirth(world, Elena, birthdayAfterOpening ? birth.AddDays(1) : birth);
        simulator.AdvanceTo(opening.AddDays(-1));
        Assert.Equal(Elena, world.Organizations[RailwayTerrace].LeaderId);
        return opening;
    }

    [Fact]
    public void At_the_opening_elena_steps_back_as_a_veteran_and_the_ordinary_vacancy_hands_the_office_to_pavel()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        var opening = PrepareHandover(world, simulator);
        Assert.Equal(64, world.Characters[Elena].Age(opening.AddDays(-1)));
        Assert.Null(world.Characters[Elena].SteppedBackOn);
        Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
        var memoriesBefore = world.Memories.Where(item => item.CharacterId == Elena).ToList();
        var relationshipsBefore = world.Relationships.Where(edge => edge.From == Elena || edge.To == Elena).ToList();
        Assert.NotEmpty(memoriesBefore);

        simulator.AdvanceTo(opening);

        var elena = world.Characters[Elena];
        var railway = world.Organizations[RailwayTerrace];
        Assert.Equal(opening, elena.SteppedBackOn);
        Assert.Equal(MembershipStatus.Veteran, railway.Members[Elena]);
        Assert.True(WorldState.IsCurrentMember(railway.Members[Elena]));
        Assert.Equal(Pavel, railway.LeaderId);
        Assert.False(simulator.IsEligibleLeader(RailwayTerrace, Elena));

        // The dedicated record: internal to Railway Terrace, naming the actor and the organization, remembered by both leaders.
        var record = Assert.Single(world.History, item => item.Type == SteppedBack);
        Assert.Equal(opening, record.Date);
        Assert.Equal(new[] { Elena.Value, RailwayTerrace.Value }, record.RelatedEntityIds.ToArray());
        Assert.Equal(new[] { RailwayTerrace }, record.RestrictedTo!.ToArray());
        Assert.True(simulator.IsHistoryVisibleTo(record, RailwayTerrace));
        Assert.False(simulator.IsHistoryVisibleTo(record, NorthStand));
        Assert.Contains(world.Memories, memory => memory.CharacterId == Elena && memory.HistoricalEventId == record.Id);
        Assert.Contains(world.Memories, memory => memory.CharacterId == Pavel && memory.HistoricalEventId == record.Id);

        // Exactly one ordinary vacancy, filled by the existing workflow, in causal order.
        Assert.Single(world.History, item => item.Date == opening && item.Type == "LeadershipVacated");
        Assert.Single(world.History, item => item.Date == opening && item.Type == "LeadershipVacancyDetected");
        Assert.Single(world.History, item => item.Date == opening && item.Type == "LeadershipSuccession");
        var steps = new[]
        {
            world.History.IndexOf(record),
            IndexOf(world, opening, "MembershipChanged", Elena.Value),
            IndexOf(world, opening, "LeadershipVacated", Elena.Value),
            IndexOf(world, opening, "LeadershipVacancyDetected", RailwayTerrace.Value),
            IndexOf(world, opening, "LeadershipSuccession", Pavel.Value)
        };
        Assert.DoesNotContain(-1, steps);
        Assert.Equal(steps.OrderBy(index => index).ToArray(), steps);
        var vacancyEvent = Assert.Single(world.TriggeredEvents, item => item.TriggeredOn == opening && item.OrganizationId == RailwayTerrace && IsCrisis(item));
        Assert.Equal((opening, "elect-successor"), (vacancyEvent.ResolvedOn!.Value, vacancyEvent.SelectedChoiceId));

        // Elena keeps every earlier memory and tie, and still hears about her organization as a veteran.
        foreach (var memory in memoriesBefore)
            Assert.Contains(memory, world.Memories);
        foreach (var edge in relationshipsBefore)
            Assert.Contains(world.Relationships, live => live.From == edge.From && live.To == edge.To && live.IsKnown == edge.IsKnown);
        var succession = world.History[steps[^1]];
        Assert.Contains(world.Memories, memory => memory.CharacterId == Elena && memory.HistoricalEventId == succession.Id);

        // North Stand is the player's organization and is untouched.
        Assert.Equal(Mikhail, world.Organizations[NorthStand].LeaderId);

        // Repeated calls, a rebuilt simulator and the following season add nothing more.
        simulator.AdvanceTo(opening);
        Live(world).AdvanceTo(opening.AddDays(20));
        Live(world).AdvanceTo(new DateOnly(2028, 1, 1));
        Live(world).AdvanceTo(OpeningOf(world, 2028).AddDays(1));
        Assert.Single(world.History, item => item.Type == SteppedBack);
        Assert.Equal(opening, world.Characters[Elena].SteppedBackOn);
        Assert.Equal(Pavel, world.Organizations[RailwayTerrace].LeaderId);
    }

    [Fact]
    public void Stepping_back_changes_no_relationship_compared_with_a_run_where_elena_stays()
    {
        var stays = CampaignFactory.CreateNewCampaign();
        var staysSimulator = Live(stays, succession: false);
        var staysOpening = PrepareHandover(stays, staysSimulator);
        staysSimulator.AdvanceTo(staysOpening);

        var steps = CampaignFactory.CreateNewCampaign();
        var stepsSimulator = Live(steps);
        var opening = PrepareHandover(steps, stepsSimulator);
        stepsSimulator.AdvanceTo(opening);

        Assert.Equal(staysOpening, opening);
        Assert.Equal(Elena, stays.Organizations[RailwayTerrace].LeaderId);
        Assert.Equal(Pavel, steps.Organizations[RailwayTerrace].LeaderId);
        static string Describe(Relationship edge) => $"{edge.From.Value}>{edge.To.Value}|{edge.Trust}|{edge.Affinity}|{edge.IsKnown}";
        Assert.Equal(stays.Relationships.Select(Describe).OrderBy(text => text), steps.Relationships.Select(Describe).OrderBy(text => text));
    }

    [Fact]
    public void Rebuilding_the_simulator_every_day_matches_one_run()
    {
        var oneRun = CampaignFactory.CreateNewCampaign();
        var oneSimulator = Live(oneRun);
        var opening = PrepareHandover(oneRun, oneSimulator);
        oneSimulator.AdvanceTo(opening.AddDays(3));

        var chunked = CampaignFactory.CreateNewCampaign();
        PrepareHandover(chunked, Live(chunked));
        for (var day = opening; day <= opening.AddDays(3); day = day.AddDays(1))
            Live(chunked).AdvanceTo(day);

        Assert.Equal(oneRun.History.Select(item => (item.Id, item.Type)), chunked.History.Select(item => (item.Id, item.Type)));
        Assert.Equal(oneRun.IdentifierSequence, chunked.IdentifierSequence);
        Assert.Equal(opening, chunked.Characters[Elena].SteppedBackOn);
    }

    [Fact]
    public void Without_the_option_nothing_changes_and_no_identifier_is_drawn()
    {
        var defaulted = CampaignFactory.CreateNewCampaign();
        var defaultSimulator = new CampaignSimulator(defaulted, recurringPilotSeasons: true);
        var opening = PrepareHandover(defaulted, defaultSimulator);
        defaultSimulator.AdvanceTo(opening.AddDays(5));

        var disabled = CampaignFactory.CreateNewCampaign();
        var disabledSimulator = Live(disabled, succession: false);
        PrepareHandover(disabled, disabledSimulator);
        disabledSimulator.AdvanceTo(opening.AddDays(5));

        foreach (var world in new[] { defaulted, disabled })
        {
            Assert.Equal(Elena, world.Organizations[RailwayTerrace].LeaderId);
            Assert.Equal(MembershipStatus.ActiveMember, world.Organizations[RailwayTerrace].Members[Elena]);
            Assert.Null(world.Characters[Elena].SteppedBackOn);
            Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
        }

        Assert.Equal(defaulted.IdentifierSequence, disabled.IdentifierSequence);
    }

    [Fact]
    public void Without_generated_seasons_the_option_does_nothing()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world, autonomousSuccession: true);
        simulator.AdvanceTo(July2027);
        SetBirth(world, Pavel, new DateOnly(1950, 1, 1));
        simulator.AdvanceTo(new DateOnly(2027, 8, 1));
        Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
        Assert.All(world.Characters.Values, character => Assert.Null(character.SteppedBackOn));
    }

    [Fact]
    public void An_eligible_leader_steps_back_on_their_birthday_between_fixtures()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        var opening = PrepareHandover(world, simulator, birthdayAfterOpening: true);
        Assert.Equal(64, world.Characters[Elena].Age(opening));

        simulator.AdvanceTo(opening);
        Assert.Equal(Elena, world.Organizations[RailwayTerrace].LeaderId);
        Assert.Null(world.Characters[Elena].SteppedBackOn);

        var birthday = opening.AddDays(1);
        simulator.AdvanceTo(birthday);
        Assert.Equal(65, world.Characters[Elena].Age(birthday));
        Assert.Equal(Pavel, world.Organizations[RailwayTerrace].LeaderId);
        Assert.Equal(birthday, world.Characters[Elena].SteppedBackOn);
        Assert.Equal(birthday, Assert.Single(world.History, item => item.Type == SteppedBack).Date);
    }

    [Fact]
    public void With_no_younger_successor_the_aged_leader_stays()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        var opening = PrepareHandover(world, simulator);
        SetBirth(world, Pavel, opening.AddYears(-70));

        simulator.AdvanceTo(opening.AddDays(1));

        Assert.Equal(Elena, world.Organizations[RailwayTerrace].LeaderId);
        Assert.Null(world.Characters[Elena].SteppedBackOn);
        Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
        Assert.DoesNotContain(world.History, item => item.Date == opening && item.Type == "LeadershipVacated");
    }

    [Fact]
    public void When_the_first_in_line_is_a_veteran_rather_than_a_prepared_member_the_aged_leader_stays()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        var opening = PrepareHandover(world, simulator);
        simulator.ChangeMembershipStatus(RailwayTerrace, Pavel, MembershipStatus.Veteran);

        simulator.AdvanceTo(opening.AddDays(1));

        Assert.Equal(Elena, world.Organizations[RailwayTerrace].LeaderId);
        Assert.Null(world.Characters[Elena].SteppedBackOn);
        Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
    }

    [Fact]
    public void A_pending_review_takes_precedence_over_the_handover()
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(RailwayTerrace);
        var simulator = Live(world);
        var opening = PrepareHandover(world, simulator);
        simulator.CallLeadershipReview(RailwayTerrace);
        world.SelectOrganization(NorthStand);

        simulator.AdvanceTo(opening);

        Assert.Null(world.Characters[Elena].SteppedBackOn);
        Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
    }

    [Fact]
    public void When_railway_terrace_is_the_players_group_its_aged_leader_is_never_stepped_back()
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(RailwayTerrace);
        var simulator = Live(world);
        var opening = PrepareHandover(world, simulator);
        var rosterBefore = new Dictionary<CharacterId, MembershipStatus>(world.Organizations[RailwayTerrace].Members);

        simulator.AdvanceTo(opening.AddDays(1));

        Assert.Equal(Elena, world.Organizations[RailwayTerrace].LeaderId);
        Assert.Equal(rosterBefore, world.Organizations[RailwayTerrace].Members);
        Assert.Null(world.Characters[Elena].SteppedBackOn);
        Assert.DoesNotContain(world.History, item => item.Type == SteppedBack);
        Assert.DoesNotContain(world.History, item => item.Date >= opening && item.Type == "LeadershipVacated");
    }
}
