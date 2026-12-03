using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class AutonomousRecruitmentTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Aida = Pilot(2);
    private static readonly CharacterId Pavel = Pilot(3);
    private static readonly CharacterId Nikita = Pilot(5);
    private static readonly CharacterId Sofia = Pilot(6);
    private static readonly CharacterId Dmitri = Pilot(7);
    private static readonly CharacterId Irina = Pilot(8);
    private static readonly DateOnly July2027 = new(2027, 7, 1);

    private static CharacterId Pilot(int number) => new(Guid.Parse($"30000000-0000-0000-0000-{number:x12}"));

    private static CampaignSimulator Live(WorldState world, bool recruitment = true) =>
        new(world, recurringPilotSeasons: true, autonomousRecruitment: recruitment);

    private static DateOnly OpeningOf(WorldState world, int year)
    {
        var season = world.Seasons.Single(item => item.Id == PilotLeagueCalendar.SeasonIdFor(year));
        return season.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id).Date).Min();
    }

    private static List<MembershipCandidacy> Bids(WorldState world, OrganizationId organizationId) =>
        world.MembershipCandidacies.Where(item => item.OrganizationId == organizationId).ToList();

    private static Dictionary<CharacterId, MembershipStatus> Roster(WorldState world, OrganizationId organizationId) =>
        new(world.Organizations[organizationId].Members);

    [Fact]
    public void Without_the_option_nothing_is_nominated_and_no_identifier_is_drawn()
    {
        var reference = CampaignFactory.CreateNewCampaign();
        var defaulted = CampaignFactory.CreateNewCampaign();
        var disabled = CampaignFactory.CreateNewCampaign();
        var referenceSimulator = new CampaignSimulator(reference, recurringPilotSeasons: true);
        referenceSimulator.AdvanceTo(July2027);
        for (var day = July2027.AddDays(1); day <= new DateOnly(2027, 7, 20); day = day.AddDays(1))
            referenceSimulator.AdvanceTo(day); // the same day-by-day advance, never calling the recruitment step
        var defaultSimulator = new CampaignSimulator(defaulted, recurringPilotSeasons: true);
        defaultSimulator.AdvanceTo(July2027);
        defaultSimulator.AdvanceTo(new DateOnly(2027, 7, 20));
        var disabledSimulator = Live(disabled, recruitment: false);
        disabledSimulator.AdvanceTo(July2027);
        disabledSimulator.AdvanceTo(new DateOnly(2027, 7, 20));

        Assert.Empty(defaulted.MembershipCandidacies);
        Assert.Empty(disabled.MembershipCandidacies);
        Assert.Equal(reference.IdentifierSequence, defaulted.IdentifierSequence);
        Assert.Equal(reference.IdentifierSequence, disabled.IdentifierSequence);
    }

    [Fact]
    public void Without_generated_seasons_the_option_does_nothing()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world, autonomousRecruitment: true);
        simulator.AdvanceTo(July2027);
        simulator.AdvanceTo(new DateOnly(2027, 7, 20));
        Assert.Empty(world.MembershipCandidacies);
    }

    [Fact]
    public void Nothing_happens_before_2027_or_on_any_day_but_the_eve_and_the_opening()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(July2027.AddDays(-1));
        var opening = OpeningOf(world, 2027);
        var eve = opening.AddDays(-1);

        // From the campaign start: the founding season's eve (2026-07-09), the rest of 2026, and the rest of the final week.
        var fresh = CampaignFactory.CreateNewCampaign();
        var freshSimulator = Live(fresh);
        freshSimulator.AdvanceTo(eve.AddDays(-1));
        Assert.Empty(fresh.MembershipCandidacies);

        freshSimulator.AdvanceTo(eve);
        Assert.Single(fresh.MembershipCandidacies);

        // Days after the opening do nothing more, for the rest of the year.
        freshSimulator.AdvanceTo(opening);
        var settled = fresh.MembershipCandidacies.Single();
        var history = fresh.History.Count(item => item.Type is "CandidateNominated" or "RecommendationRecorded" or "CandidateAdmitted");
        freshSimulator.AdvanceTo(new DateOnly(2027, 8, 1));
        Assert.Same(settled, fresh.MembershipCandidacies.Single());
        Assert.Equal(history, fresh.History.Count(item => item.Type is "CandidateNominated" or "RecommendationRecorded" or "CandidateAdmitted"));
    }

    [Fact]
    public void Railway_terrace_puts_dmitri_forward_on_the_eve_and_admits_him_on_pavels_word_at_the_opening()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(July2027);
        var opening = OpeningOf(world, 2027);
        var eve = opening.AddDays(-1);
        var northStandBefore = Roster(world, NorthStand);

        simulator.AdvanceTo(eve.AddDays(-1));
        Assert.Empty(world.MembershipCandidacies);
        // Preconditions of the seeded pick: Pavel may recommend under the council's rules and Dmitri is unaffiliated.
        Assert.Equal(MembershipStatus.Organizer, world.Organizations[RailwayTerrace].Members[Pavel]);
        Assert.Contains(simulator.RecruitmentProspects(RailwayTerrace), prospect => prospect.Id == Dmitri);
        Assert.DoesNotContain(world.Relationships, edge => edge.From == Pavel && edge.To == Dmitri);

        // Eve: nomination and recommendation, through the ordinary routines; no admission yet.
        simulator.AdvanceTo(eve);
        var bid = Assert.Single(world.MembershipCandidacies);
        Assert.Equal((RailwayTerrace, Dmitri, eve, CandidacyStatus.Open), (bid.OrganizationId, bid.CharacterId, bid.NominatedOn, bid.Status));
        Assert.Equal((Pavel, eve), (bid.Recommendation!.RecommenderId, bid.Recommendation.RecordedOn));
        Assert.Null(bid.Waiver);
        Assert.Empty(bid.Refusals);
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[RailwayTerrace].Members[Dmitri]);
        Assert.Equal("CandidateNominated", world.History.Single(item => item.Id == bid.NominationHistoryId).Type);
        Assert.Equal("RecommendationRecorded", world.History.Single(item => item.Id == bid.Recommendation.HistoryId).Type);
        // The authored, known tie entered the graph on nomination and is what Pavel's word rests on.
        var tie = world.Relationships.Single(edge => edge.From == Pavel && edge.To == Dmitri);
        Assert.True(tie.IsKnown);
        Assert.True(tie.Trust >= GovernancePolicy.RecommendationTrust);
        // No waiver and no other route was used: Railway Terrace's leader still has the confidence it started with.
        Assert.Equal(100, world.Organizations[RailwayTerrace].LeadershipConfidence);

        // Calling again, or from a rebuilt simulator as after a reload, adds nothing.
        var sequence = world.IdentifierSequence;
        var historyCount = world.History.Count;
        simulator.AdvanceTo(eve);
        Live(world).AdvanceTo(eve);
        Assert.Same(bid, Assert.Single(world.MembershipCandidacies));
        Assert.Equal((sequence, historyCount), (world.IdentifierSequence, world.History.Count));

        // Opening: admitted under the recommendation route, and Dmitri now owes Pavel.
        var regard = world.Relationships.Single(edge => edge.From == Dmitri && edge.To == Pavel).Trust;
        var reloaded = Live(world);
        reloaded.AdvanceTo(opening);
        var admitted = Assert.Single(world.MembershipCandidacies);
        Assert.Equal((CandidacyStatus.Admitted, AdmissionRoute.Recommendation, opening),
            (admitted.Status, admitted.AdmittedBy!.Value, admitted.ResolvedOn!.Value));
        Assert.Equal("CandidateAdmitted", world.History.Single(item => item.Id == admitted.ResolutionHistoryId).Type);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[RailwayTerrace].Members[Dmitri]);
        Assert.Equal(Math.Min(100, regard + GovernancePolicy.Gratitude.Trust),
            world.Relationships.Single(edge => edge.From == Dmitri && edge.To == Pavel).Trust);

        // Nobody else, and nothing in the player's organization, before or after the next season's eve and opening.
        reloaded.AdvanceTo(new DateOnly(2028, 1, 1));
        reloaded.AdvanceTo(OpeningOf(world, 2028).AddDays(1));
        Assert.Single(world.MembershipCandidacies);
        Assert.Equal(northStandBefore, Roster(world, NorthStand));
        Assert.Empty(Bids(world, NorthStand));
        Assert.DoesNotContain(world.Organizations.Values, organization => organization.Members.ContainsKey(Sofia));
    }

    [Fact]
    public void Rebuilding_the_simulator_every_day_matches_one_run()
    {
        var oneRun = CampaignFactory.CreateNewCampaign();
        var oneSimulator = Live(oneRun);
        oneSimulator.AdvanceTo(July2027);
        oneSimulator.AdvanceTo(new DateOnly(2027, 7, 20));

        var chunked = CampaignFactory.CreateNewCampaign();
        Live(chunked).AdvanceTo(July2027);
        for (var day = July2027.AddDays(1); day <= new DateOnly(2027, 7, 20); day = day.AddDays(1))
        {
            Live(chunked).AdvanceTo(day);
        }

        static string Describe(MembershipCandidacy item) =>
            $"{item.OrganizationId.Value}|{item.CharacterId.Value}|{item.NominatedOn}|{item.Recommendation?.RecommenderId.Value}|{item.Status}|{item.AdmittedBy}|{item.ResolvedOn}";
        Assert.Equal(oneRun.MembershipCandidacies.Select(Describe), chunked.MembershipCandidacies.Select(Describe));
        Assert.Single(chunked.MembershipCandidacies);
        Assert.Equal(oneRun.IdentifierSequence, chunked.IdentifierSequence);
    }

    [Fact]
    public void Legacy_and_documented_pending_candidates_are_left_exactly_as_they_were()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(new DateOnly(2027, 6, 1));

        // A candidate recorded before bids were tracked, and a bid placed earlier through the ordinary command.
        world.Organizations[RailwayTerrace].Members[Sofia] = MembershipStatus.Candidate;
        simulator.NominateCandidate(RailwayTerrace, Irina);
        var documented = simulator.OpenCandidacy(RailwayTerrace, Irina)!;
        Assert.Null(simulator.OpenCandidacy(RailwayTerrace, Sofia));

        var opening = OpeningOf(world, 2027);
        simulator.AdvanceTo(opening.AddDays(1));

        Assert.Equal(MembershipStatus.Candidate, world.Organizations[RailwayTerrace].Members[Sofia]);
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[RailwayTerrace].Members[Irina]);
        Assert.Same(documented, world.MembershipCandidacies.Single(item => item.Id == documented.Id));
        Assert.DoesNotContain(world.MembershipCandidacies, item => item.CharacterId == Sofia);

        // The organization's own bid still goes through the staged path.
        var own = world.MembershipCandidacies.Single(item => item.CharacterId == Dmitri);
        Assert.Equal((opening.AddDays(-1), CandidacyStatus.Admitted, opening), (own.NominatedOn, own.Status, own.ResolvedOn!.Value));
    }

    [Fact]
    public void A_known_live_tie_is_preferred_to_an_authored_background()
    {
        var bid = EveNomination(simulator => simulator.SetRelationship(new SetRelationshipCommand(Pavel, Nikita, 50, 20, IsKnown: true)));
        Assert.Equal((Nikita, Pavel), (bid!.CharacterId, bid.Recommendation!.RecommenderId));
    }

    [Fact]
    public void A_hidden_tie_is_never_used_even_when_it_is_stronger()
    {
        var bid = EveNomination(simulator => simulator.SetRelationship(new SetRelationshipCommand(Pavel, Nikita, 90, 40, IsKnown: false)));
        Assert.Equal((Dmitri, Pavel), (bid!.CharacterId, bid.Recommendation!.RecommenderId));
    }

    [Fact]
    public void A_cooler_live_tie_overrides_the_authored_background_and_nobody_is_put_forward()
    {
        var bid = EveNomination(simulator => simulator.SetRelationship(new SetRelationshipCommand(Pavel, Dmitri, 5, 5, IsKnown: true)));
        Assert.Null(bid);
    }

    /// <summary>Arranges the world just before the 2027 eve and returns the bid placed on the eve, if any.</summary>
    private static MembershipCandidacy? EveNomination(Action<CampaignSimulator> arrange)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(July2027);
        var eve = OpeningOf(world, 2027).AddDays(-1);
        simulator.AdvanceTo(eve.AddDays(-1));
        arrange(simulator);
        simulator.AdvanceTo(eve);
        Assert.True(world.MembershipCandidacies.Count <= 1);
        var bid = world.MembershipCandidacies.SingleOrDefault();
        Assert.True(bid is null || (bid.OrganizationId == RailwayTerrace && bid.NominatedOn == eve && bid.Status == CandidacyStatus.Open));
        return bid;
    }

    [Fact]
    public void An_earlier_own_bid_is_completed_before_any_further_nomination()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(July2027);
        var eve2027 = OpeningOf(world, 2027).AddDays(-1);
        simulator.AdvanceTo(eve2027);
        var bid = Assert.Single(world.MembershipCandidacies);

        // The 2027 opening passes without the routine (for example, the option was off for a while), so the bid stays open.
        var disabled = Live(world, recruitment: false);
        disabled.AdvanceTo(new DateOnly(2028, 1, 1));
        var eve2028 = OpeningOf(world, 2028).AddDays(-1);
        disabled.AdvanceTo(eve2028.AddDays(-1));
        Assert.True(world.MembershipCandidacies.Single().IsOpen);
        // Pavel now openly thinks well of Nikita, so a second nomination would otherwise be possible.
        simulator.SetRelationship(new SetRelationshipCommand(Pavel, Nikita, 50, 20, IsKnown: true));

        simulator.AdvanceTo(eve2028);
        var completed = Assert.Single(world.MembershipCandidacies);
        Assert.Equal((bid.Id, CandidacyStatus.Admitted, AdmissionRoute.Recommendation, eve2028),
            (completed.Id, completed.Status, completed.AdmittedBy!.Value, completed.ResolvedOn!.Value));

        simulator.AdvanceTo(eve2028.AddDays(2));
        Assert.Single(world.MembershipCandidacies);
        Assert.DoesNotContain(world.Organizations.Values, organization => organization.Members.ContainsKey(Nikita));
    }

    [Fact]
    public void When_railway_terrace_is_the_players_group_it_is_untouched_and_north_stand_recruits_under_its_own_rules()
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(RailwayTerrace);
        var simulator = Live(world);
        simulator.AdvanceTo(July2027);
        var opening = OpeningOf(world, 2027);
        var railwayBefore = Roster(world, RailwayTerrace);

        simulator.AdvanceTo(opening);

        Assert.Equal(railwayBefore, Roster(world, RailwayTerrace));
        Assert.Empty(Bids(world, RailwayTerrace));
        // Democratic: any full member may vouch. Aida's known background tie to Nikita is the warmest on offer.
        var bid = Assert.Single(world.MembershipCandidacies);
        Assert.Equal((NorthStand, Nikita, Aida, opening.AddDays(-1)),
            (bid.OrganizationId, bid.CharacterId, bid.Recommendation!.RecommenderId, bid.NominatedOn));
        Assert.Equal((CandidacyStatus.Admitted, AdmissionRoute.Recommendation, opening), (bid.Status, bid.AdmittedBy!.Value, bid.ResolvedOn!.Value));
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[NorthStand].Members[Nikita]);
        Assert.DoesNotContain(world.Organizations.Values, organization => organization.Members.ContainsKey(Dmitri));
    }
}
