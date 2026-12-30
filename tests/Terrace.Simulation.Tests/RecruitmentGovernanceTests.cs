using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

/// <summary>
/// Recruitment, authority, factions, and the leadership decision in the ordinary fictional pilot campaign.
/// Pilot roster: North Stand Collective (player, democratic) = Mikhail Orlov (active, leader), Aida Karimova (regular).
/// Railway Terrace Group (collective council) = Pavel Morozov (organizer, leader), Elena Sokolova (active).
/// Unaffiliated Red Stars supporters: Nikita Lebedev, Sofia Volkov, Dmitri Fedorov, Irina Belova.
/// </summary>
public class RecruitmentGovernanceTests
{
    [Theory]
    [InlineData(GovernanceKind.Democratic, 2, 2)]
    [InlineData(GovernanceKind.Democratic, 5, 3)]
    [InlineData(GovernanceKind.CollectiveCouncil, 3, 2)]
    [InlineData(GovernanceKind.CollectiveCouncil, 4, 3)]
    [InlineData(GovernanceKind.SingleLeader, 8, 4)]
    [InlineData(GovernanceKind.SingleLeader, 9, 5)]
    public void Settlement_cutoff_uses_the_recorded_governance_and_voting_weight(GovernanceKind kind, int total, int required)
        => Assert.Equal(required, GovernancePolicy.SettlementThreshold(kind, total));

    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Mikhail = Character(1);
    private static readonly CharacterId Aida = Character(2);
    private static readonly CharacterId Pavel = Character(3);
    private static readonly CharacterId Nikita = Character(5);
    private static readonly CharacterId Sofia = Character(6);
    private static readonly CharacterId Dmitri = Character(7);
    private static readonly CharacterId Irina = Character(8);
    private static readonly DateOnly Start = new(2026, 7, 1);
    private static readonly string[] InternalRecordTypes =
    {
        "RecommendationDeclined", "RecommendationRecorded", "AdmissionRuleWaived", "CandidateAdmitted", "CandidateDeclined",
        "PolicyQuestionRaised", "MembersConsulted", "LeadershipDecisionOpened", "LeadershipNegotiationFailed",
        "LeadershipDecisionConcluded", "LeadershipRetained", "PolicySettled"
    };

    private static CharacterId Character(int number) => new(Guid.Parse($"30000000-0000-0000-0000-{number:x12}"));

    private static (WorldState World, CampaignSimulator Simulator) Pilot()
    {
        var world = CampaignFactory.CreateNewCampaign();
        return (world, new CampaignSimulator(world));
    }

    private static void AdmitOnRecommendation(CampaignSimulator simulator, CharacterId candidate, CharacterId sponsor)
    {
        simulator.Execute(new NominateCandidateCommand(North, candidate));
        Assert.True(simulator.SeekRecommendation(North, candidate, sponsor));
        simulator.Execute(new AdmitCandidateCommand(North, candidate));
    }

    /// <summary>North Stand with Nikita (vouched for by Aida) and Sofia (vouched for by Mikhail) admitted on 1 July.</summary>
    private static (WorldState World, CampaignSimulator Simulator) NorthOfFour()
    {
        var (world, simulator) = Pilot();
        AdmitOnRecommendation(simulator, Nikita, Aida);
        AdmitOnRecommendation(simulator, Sofia, Mikhail);
        return (world, simulator);
    }

    /// <summary>The same, with the club-funding question raised and members consulted once.</summary>
    private static (WorldState World, CampaignSimulator Simulator) NorthArguingAboutFunding()
    {
        var (world, simulator) = NorthOfFour();
        simulator.Execute(new RaisePolicyQuestionCommand(North, GovernancePolicy.ClubFundedMaterials));
        simulator.Execute(new ConsultMembersCommand(North));
        return (world, simulator);
    }

    private static string Text(CandidacyView view) =>
        string.Join("\n", new[] { view.Stage, view.Rule }.Concat(view.Grounds).Concat(view.Routes.Select(route => $"{route.Label}: {route.Status}"))
            .Concat(view.Recommenders.Select(option => $"{option.Name}: {option.KnownTie} {option.UnavailableReason}")));

    private static string Text(GovernanceView view) =>
        string.Join("\n", new[] { view.Deciders, view.FactionSummary }
            .Concat(view.Authority.SelectMany(item => item.Components.Select(component => $"{item.Name} {component.Label} {component.Points} {component.Basis}")))
            .Concat(view.Dispute?.Stances ?? Array.Empty<string>())
            .Concat(view.WorkingGroups.Select(group => $"{group.Label}: {group.PoliticalNote}")));

    private static string Text(LeadershipView view) =>
        string.Join("\n", new[] { view.Office, view.Deciders, view.Open?.Summary ?? string.Empty }
            .Concat(view.Open?.Candidates.SelectMany(candidate => candidate.Grounds.Append(candidate.Platform)) ?? Array.Empty<string>())
            .Concat(view.Open?.FailedAttempts ?? Array.Empty<string>())
            .Concat(view.Record));

    private static string Text(LeadershipProjection projection) => string.Join("\n", projection.Lines.Prepend(projection.Summary));

    private static void AssertRejectedWithoutMutation(WorldState world, Action action)
    {
        var sequence = world.IdentifierSequence;
        var history = world.History.Count;
        var memories = world.Memories.Count;
        var relationships = world.Relationships.ToList();
        var candidacies = world.MembershipCandidacies.ToList();
        var decisions = world.LeadershipDecisions.ToList();
        var organizations = world.Organizations.Values.Select(o => (o.Id, o.Cash, o.LeaderId, o.LeadershipConfidence, string.Join(",", o.Members.OrderBy(m => m.Key.Value)))).ToList();

        Assert.Throws<InvalidOperationException>(action);

        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Equal(history, world.History.Count);
        Assert.Equal(memories, world.Memories.Count);
        Assert.Equal(relationships, world.Relationships);
        Assert.Equal(candidacies, world.MembershipCandidacies);
        Assert.Equal(decisions, world.LeadershipDecisions);
        Assert.Equal(organizations, world.Organizations.Values.Select(o => (o.Id, o.Cash, o.LeaderId, o.LeadershipConfidence, string.Join(",", o.Members.OrderBy(m => m.Key.Value)))));
    }

    [Fact]
    public void Pilot_background_adds_no_edges_bids_or_records_until_somebody_acts()
    {
        var (world, _) = Pilot();

        Assert.Empty(world.Relationships);
        Assert.Empty(world.MembershipCandidacies);
        Assert.Empty(world.PolicyDisputes);
        Assert.Empty(world.LeadershipDecisions);
        // Includes the three Kalinovka supporters of the regional-branch pilot.
        Assert.Equal(7, world.SupporterBackgrounds.Count);
        Assert.Equal(22, world.CharacterBeliefs.Count);
        Assert.All(world.SupporterBackgrounds, background => Assert.Equal(DataProvenance.Fictional, background.Provenance));
        Assert.All(world.CharacterBeliefs, belief => Assert.Equal(DataProvenance.Fictional, belief.Provenance));
        Assert.Single(world.History);
    }

    [Fact]
    public void Prospect_view_states_the_rule_and_known_grounds_and_never_private_signals()
    {
        var (world, simulator) = Pilot();
        var sequence = world.IdentifierSequence;

        var sofia = Text(simulator.ViewCandidacy(North, Sofia));
        var nikita = Text(simulator.ViewCandidacy(North, Nikita));
        var irina = Text(simulator.ViewCandidacy(North, Irina));
        var dmitri = Text(simulator.ViewCandidacy(North, Dmitri));

        Assert.Contains("Democratic: a bid qualifies on the recommendation of any full member", sofia, StringComparison.Ordinal);
        Assert.Contains("food collection", sofia, StringComparison.Ordinal);
        Assert.Contains("Known tie: Mikhail Orlov thinks well of Sofia Volkov.", sofia, StringComparison.Ordinal);
        Assert.Contains("Openly says: working with the club is fine if the stand gains.", nikita, StringComparison.Ordinal);
        Assert.Contains("Known tie: Aida Karimova trusts Nikita Lebedev.", nikita, StringComparison.Ordinal);
        Assert.Null(simulator.ViewCandidacy(North, Sofia).NominateUnavailableReason);

        // Sofia's private resentment of Mikhail, her undeclared views, Irina's ambition, and Dmitri's tie to another group's leader.
        Assert.DoesNotContain("wary", sofia, StringComparison.Ordinal);
        Assert.DoesNotContain("Openly says", sofia, StringComparison.Ordinal);
        Assert.DoesNotContain("lead North Stand", irina, StringComparison.Ordinal);
        Assert.DoesNotContain("Openly says", irina, StringComparison.Ordinal);
        Assert.DoesNotContain("Pavel", dmitri, StringComparison.Ordinal);
        Assert.Contains("No tie between them and any of our members is known.", dmitri, StringComparison.Ordinal);

        // Another organization sees its own known ties to the same supporter, and still no private one.
        var fromRailway = Text(simulator.ViewCandidacy(Railway, Dmitri));
        Assert.Contains("Known tie: Pavel Morozov thinks well of Dmitri Fedorov.", fromRailway, StringComparison.Ordinal);
        Assert.DoesNotContain("Dmitri Fedorov trusts", fromRailway, StringComparison.Ordinal);

        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Empty(world.Relationships);
    }

    [Fact]
    public void Nomination_opens_one_bid_that_cannot_be_admitted_or_bypassed_until_it_qualifies()
    {
        var (world, simulator) = Pilot();

        simulator.Execute(new NominateCandidateCommand(North, Dmitri));

        var bid = Assert.Single(world.MembershipCandidacies);
        Assert.Equal((North, Dmitri, CandidacyStatus.Open, Start), (bid.OrganizationId, bid.CharacterId, bid.Status, bid.NominatedOn));
        Assert.Equal(world.History.Single(item => item.Type == "CandidateNominated").Id, bid.NominationHistoryId);
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[North].Members[Dmitri]);
        Assert.Equal(2, world.Relationships.Count(edge => edge.From == Dmitri || edge.To == Dmitri));
        Assert.Equal(new[] { Dmitri }, simulator.PendingCandidates(North).Select(item => item.Id));
        Assert.DoesNotContain(simulator.RecruitmentProspects(North), item => item.Id == Dmitri);
        Assert.NotNull(simulator.AdmissionUnavailableReason(North, Dmitri));

        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AdmitCandidateCommand(North, Dmitri)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ChangeMembershipStatusCommand(North, Dmitri, MembershipStatus.RegularMember)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NominateCandidateCommand(North, Dmitri)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new RecruitMemberCommand(North, Dmitri)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NominateCandidateCommand(Railway, Dmitri)));
    }

    [Fact]
    public void Nomination_history_stays_with_the_original_organization_when_the_candidate_moves()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new NominateCandidateCommand(North, Dmitri));
        var nomination = world.MembershipCandidacies.Single().NominationHistoryId;
        simulator.Execute(new DeclineCandidateCommand(North, Dmitri));

        world.SelectOrganization(Railway);
        simulator.Execute(new NominateCandidateCommand(Railway, Dmitri));

        Assert.Null(simulator.HistoryTextFor(nomination, Railway));
        Assert.NotNull(simulator.HistoryTextFor(nomination, North));
        Assert.Contains(simulator.VisibleHistory(Railway), entry => entry.Type == "CandidateNominated" && entry.Id != nomination);
    }

    [Fact]
    public void Recommendation_depends_on_the_members_own_trust_and_binds_the_recruit_to_the_sponsor()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new NominateCandidateCommand(North, Nikita));
        var aidaBefore = simulator.AuthorityOf(North).Single(item => item.CharacterId == Aida).Total;

        // Mikhail has no tie to Nikita: the refusal is recorded and he is not asked again.
        Assert.False(simulator.SeekRecommendation(North, Nikita, Mikhail));
        Assert.Equal(new[] { Mikhail }, world.MembershipCandidacies.Single().Refusals.Select(item => item.MemberId));
        Assert.NotNull(simulator.AdmissionUnavailableReason(North, Nikita));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new SeekRecommendationCommand(North, Nikita, Mikhail)));

        Assert.True(simulator.SeekRecommendation(North, Nikita, Aida));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new SeekRecommendationCommand(North, Nikita, Aida)));
        Assert.Null(simulator.AdmissionUnavailableReason(North, Nikita));
        simulator.Execute(new AdmitCandidateCommand(North, Nikita));

        var bid = world.MembershipCandidacies.Single();
        Assert.Equal((CandidacyStatus.Admitted, AdmissionRoute.Recommendation, Aida), (bid.Status, bid.AdmittedBy!.Value, bid.Recommendation!.RecommenderId));
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[North].Members[Nikita]);
        // Gratitude: the recruit's own tie to the sponsor rises by the policy amount; the sponsor's tie is untouched.
        Assert.Equal(new Relationship(Nikita, Aida, 75, 55, true), world.Relationships.Single(edge => edge.From == Nikita && edge.To == Aida));
        Assert.Equal(new Relationship(Aida, Nikita, 45, 40, true), world.Relationships.Single(edge => edge.From == Aida && edge.To == Nikita));
        var aida = simulator.AuthorityOf(North).Single(item => item.CharacterId == Aida);
        Assert.Equal(aidaBefore + 6, aida.Total);
        var mentoring = aida.Components.Single(component => component.Label == "Mentorship");
        Assert.Equal(3, mentoring.Points);
        Assert.Equal(1, mentoring.Count);
        Assert.Equal(0, mentoring.SecondaryCount);
        Assert.False(mentoring.Mentor);
        Assert.Equal(3, aida.Components.Single(component => component.Label == "Regard of members").Points);

        // The whole exchange is the organization's own business.
        var own = simulator.VisibleHistory(North).Select(item => item.Type).ToList();
        Assert.Contains("RecommendationDeclined", own);
        Assert.Contains("RecommendationRecorded", own);
        Assert.Contains("CandidateAdmitted", own);
        Assert.DoesNotContain(simulator.VisibleHistory(Railway), item => item.Text.Contains("Nikita", StringComparison.Ordinal));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AdmitCandidateCommand(North, Nikita)));
    }

    [Fact]
    public void Governance_decides_whose_word_qualifies_a_bid()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new NominateCandidateCommand(North, Nikita));

        Assert.Equal(new[] { Mikhail, Aida }, simulator.ViewCandidacy(North, Nikita).Recommenders.Select(item => item.MemberId));
        simulator.Execute(new DecideGovernanceCommand(North, GovernanceKind.CollectiveCouncil));
        Assert.Equal(new[] { Mikhail }, simulator.ViewCandidacy(North, Nikita).Recommenders.Select(item => item.MemberId));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new SeekRecommendationCommand(North, Nikita, Aida)));
        simulator.Execute(new DecideGovernanceCommand(North, GovernanceKind.SingleLeader));
        Assert.Equal(new[] { Mikhail }, simulator.ViewCandidacy(North, Nikita).Recommenders.Select(item => item.MemberId));
        Assert.Contains("Single leader", simulator.ViewCandidacy(North, Nikita).Rule, StringComparison.Ordinal);

        // Aida's word qualifies the bid only while the rules accept it.
        simulator.Execute(new DecideGovernanceCommand(North, GovernanceKind.Democratic));
        Assert.True(simulator.SeekRecommendation(North, Nikita, Aida));
        Assert.Null(simulator.AdmissionUnavailableReason(North, Nikita));
        simulator.Execute(new DecideGovernanceCommand(North, GovernanceKind.SingleLeader));
        Assert.NotNull(simulator.AdmissionUnavailableReason(North, Nikita));
        Assert.False(simulator.ViewCandidacy(North, Nikita).Routes.Single(route => route.Route == AdmissionRoute.Recommendation).Satisfied);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AdmitCandidateCommand(North, Nikita)));
    }

    [Fact]
    public void Trial_matchday_qualifies_a_bid_only_after_a_match_played_since_nomination()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new NominateCandidateCommand(North, Dmitri));
        Assert.False(simulator.SeekRecommendation(North, Dmitri, Aida));

        simulator.AdvanceTo(new DateOnly(2026, 7, 9));
        Assert.NotNull(simulator.AdmissionUnavailableReason(North, Dmitri));
        Assert.Contains("2026-07-10", simulator.ViewCandidacy(North, Dmitri).Routes.Single(route => route.Route == AdmissionRoute.TrialMatchday).Status, StringComparison.Ordinal);

        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        Assert.Null(simulator.AdmissionUnavailableReason(North, Dmitri));
        simulator.Execute(new AdmitCandidateCommand(North, Dmitri));

        Assert.Equal(AdmissionRoute.TrialMatchday, world.MembershipCandidacies.Single().AdmittedBy);
        Assert.Contains("after standing with the group at Red Stars v White Borough", world.History.Single(item => item.Type == "CandidateAdmitted").Description, StringComparison.Ordinal);
        // No sponsor: the recruit owes nobody in the organization.
        Assert.DoesNotContain(world.Relationships, edge => edge.From == Dmitri && world.Organizations[North].Members.ContainsKey(edge.To));
    }

    [Fact]
    public void Waiver_is_immediate_costs_confidence_and_counts_against_the_leaders_authority()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new NominateCandidateCommand(North, Irina));
        var before = simulator.AuthorityOf(North).Single(item => item.CharacterId == Mikhail).Total;

        simulator.Execute(new WaiveAdmissionRuleCommand(North, Irina));

        Assert.Equal(100 - GovernancePolicy.WaiverConfidenceCost, world.Organizations[North].LeadershipConfidence);
        Assert.Equal(before - 3, simulator.AuthorityOf(North).Single(item => item.CharacterId == Mikhail).Total);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new WaiveAdmissionRuleCommand(North, Irina)));
        simulator.Execute(new AdmitCandidateCommand(North, Irina));
        Assert.Equal(AdmissionRoute.Waiver, world.MembershipCandidacies.Single().AdmittedBy);

        // Without a leader in office nobody can take that responsibility.
        simulator.Execute(new NominateCandidateCommand(North, Dmitri));
        simulator.Execute(new ChangeMembershipStatusCommand(North, Mikhail, MembershipStatus.InactiveMember));
        Assert.Contains("no leader in office", simulator.WaiverUnavailableReason(North, Dmitri), StringComparison.Ordinal);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new WaiveAdmissionRuleCommand(North, Dmitri)));
    }

    [Fact]
    public void Declining_a_vouched_bid_is_recorded_and_held_against_the_leader()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new NominateCandidateCommand(North, Nikita));
        Assert.True(simulator.SeekRecommendation(North, Nikita, Aida));

        simulator.Execute(new DeclineCandidateCommand(North, Nikita));

        Assert.Equal(MembershipStatus.FormerMember, world.Organizations[North].Members[Nikita]);
        Assert.Equal(CandidacyStatus.Declined, world.MembershipCandidacies.Single().Status);
        Assert.Contains("although Aida Karimova had vouched for it", world.History.Single(item => item.Type == "CandidateDeclined").Description, StringComparison.Ordinal);
        Assert.Equal(new Relationship(Aida, Mikhail, GovernancePolicy.DeclinedSponsorTrustShift, 0, true), world.Relationships.Single(edge => edge.From == Aida && edge.To == Mikhail));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NominateCandidateCommand(North, Nikita)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AdmitCandidateCommand(North, Nikita)));
    }

    [Fact]
    public void Candidate_recorded_without_a_bid_keeps_the_earlier_direct_admission()
    {
        var (world, simulator) = Pilot();
        world.Organizations[North].Members[Sofia] = MembershipStatus.Candidate; // as an older save holds it

        Assert.Contains("before bids were tracked", simulator.ViewCandidacy(North, Sofia).Stage, StringComparison.Ordinal);
        Assert.Null(simulator.AdmissionUnavailableReason(North, Sofia));
        simulator.Execute(new AdmitCandidateCommand(North, Sofia));

        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[North].Members[Sofia]);
        Assert.Single(world.History, item => item.Type == "MembershipChanged");
        Assert.Empty(world.MembershipCandidacies);
    }

    [Fact]
    public void Council_explanations_keep_the_role_and_original_evidence_when_office_changes()
    {
        var (_, simulator) = NorthOfFour();
        var initial = simulator.AuthorityOf(North).Single(a => a.CharacterId == Mikhail);
        Assert.True(initial.Components.Single(c => c.Label == "Mentorship").Mentor);
        simulator.Execute(new SetLeaderCommand(North, Aida));
        var after = simulator.AuthorityOf(North).Single(a => a.CharacterId == Mikhail);
        Assert.False(after.HoldsOffice);
        Assert.Equal(initial.Components.ToArray(), after.Components.ToArray());
        var fixture = new FixtureId(Guid.Parse("40000000-0000-0000-0000-000000000001"));
        simulator.Execute(new ConfirmMatchdayPlanCommand(North, fixture,
            MatchdayPlanCatalog.PilotOptions.First(option => option.Venue == MatchdayVenue.Home).Id));
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var present = simulator.ViewGovernance(North).Authority.Single(a => a.CharacterId == Nikita);
        var attendance = present.Components.Single(c => c.Label == "Participation");
        Assert.Equal(1, attendance.Count);
        Assert.Equal(2, attendance.Points);
    }

    [Fact]
    public void Authority_is_built_from_separate_records_and_not_from_cash_or_office()
    {
        var (world, simulator) = NorthOfFour();
        var before = simulator.AuthorityOf(North).ToDictionary(item => item.CharacterId, item => item.Total);
        Assert.Equal(new[] { "Standing", "Mentorship", "Leadership ability" },
            simulator.AuthorityOf(North).Single(item => item.CharacterId == Mikhail).Components.Select(component => component.Label));

        // Money: a far richer organization, and its leader, carry exactly the same authority.
        world.Organizations[North] = world.Organizations[North] with { Cash = 100_000m };
        Assert.Equal(before, simulator.AuthorityOf(North).ToDictionary(item => item.CharacterId, item => item.Total));

        // Office: appointing Aida changes who holds office, not what anyone's authority is.
        simulator.Execute(new SetLeaderCommand(North, Aida));
        var after = simulator.AuthorityOf(North);
        Assert.Equal(before, after.ToDictionary(item => item.CharacterId, item => item.Total));
        Assert.True(after.Single(item => item.CharacterId == Aida).HoldsOffice);
        Assert.True(before[Mikhail] > before[Aida]);

        // Participation is earned: a planned matchday attended with the group adds to it.
        var fixture = new FixtureId(Guid.Parse("40000000-0000-0000-0000-000000000001"));
        simulator.Execute(new ConfirmMatchdayPlanCommand(North, fixture, MatchdayPlanCatalog.PilotOptions.First(option => option.Venue == MatchdayVenue.Home).Id));
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        Assert.Equal(2, simulator.AuthorityOf(North).Single(item => item.CharacterId == Nikita).Components.Single(component => component.Label == "Participation").Points);
    }

    [Fact]
    public void Factions_form_from_declared_stances_and_authority_and_skill_groups_are_never_blocs()
    {
        var (world, simulator) = NorthOfFour();

        var quiet = simulator.ViewGovernance(North);
        Assert.Empty(quiet.Factions);
        Assert.Equal(new[] { "finance working group", "community work working group" }, quiet.WorkingGroups.Select(group => group.Label));
        var finance = quiet.WorkingGroups[0];
        Assert.Equal(new[] { Nikita, Sofia }, finance.Members);
        Assert.Contains("not a political position", finance.PoliticalNote, StringComparison.Ordinal);

        // Raising the question puts only the openly held views on record: Mikhail alone carries enough authority to be a bloc.
        simulator.Execute(new RaisePolicyQuestionCommand(North, GovernancePolicy.ClubFundedMaterials));
        var raised = simulator.ViewGovernance(North);
        var loneBloc = Assert.Single(raised.Factions);
        Assert.Equal((PolicyPosition.Against, true), (loneBloc.Position, loneBloc.IncludesLeader));
        Assert.Equal(new[] { Mikhail }, loneBloc.Members);
        Assert.Contains("Aida Karimova: has not said", raised.Dispute!.Stances);

        // Consulting: Aida answers; Sofia, who privately distrusts the leader, will not say.
        Assert.Equal(new[] { Aida }, simulator.ConsultMembers(North));
        var view = simulator.ViewGovernance(North);
        Assert.Equal(new[] { PolicyPosition.For, PolicyPosition.Against }, view.Factions.Select(faction => faction.Position));
        var accept = view.Factions[0];
        Assert.Equal(new[] { Aida, Nikita }, accept.Members);
        Assert.Equal((Aida, false), (accept.Figurehead, accept.IncludesLeader));
        Assert.True(accept.AuthorityWeight > view.Factions[1].AuthorityWeight);
        Assert.Equal(accept.AuthorityWeight, view.Authority.Where(item => accept.Members.Contains(item.CharacterId)).Sum(item => item.Weight));
        Assert.Contains("Sofia Volkov: has not said", view.Dispute!.Stances);
        Assert.DoesNotContain("Sofia Volkov: Accept", Text(view), StringComparison.Ordinal);
        Assert.Contains("Sofia Volkov would not say", world.History.Single(item => item.Type == "MembersConsulted").Description, StringComparison.Ordinal);

        // The finance working group still exists and is split: one member for, one who has not said.
        var split = view.WorkingGroups.Single(group => group.Label == "finance working group");
        Assert.Contains("Not a bloc", split.PoliticalNote, StringComparison.Ordinal);
        Assert.Contains("1 for, 0 against, 0 undecided, 1 not said", split.PoliticalNote, StringComparison.Ordinal);
        Assert.Equal(2, world.DeriveFactions(North).Count);

        // Blocs follow the current membership: when Nikita goes inactive, the bloc shrinks and loses his weight.
        simulator.Execute(new ChangeMembershipStatusCommand(North, Nikita, MembershipStatus.InactiveMember));
        var shrunk = simulator.ViewGovernance(North).Factions.Single(faction => faction.Position == PolicyPosition.For);
        Assert.Equal(new[] { Aida }, shrunk.Members);
        Assert.True(shrunk.AuthorityWeight < accept.AuthorityWeight);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ConsultMembersCommand(North)));
    }

    [Fact]
    public void Challenge_arises_from_the_blocs_and_a_democratic_vote_elects_the_successor()
    {
        var (world, simulator) = NorthArguingAboutFunding();
        Assert.Null(simulator.OpenLeadershipDecision(North));

        simulator.AdvanceTo(Start.AddDays(1));

        var decision = simulator.OpenLeadershipDecision(North)!;
        Assert.Equal((LeadershipDecisionCause.Challenge, Aida, Mikhail), (decision.Cause, decision.ChallengerId!.Value, decision.IncumbentAtOpening!.Value));
        Assert.Equal(simulator.OpenDispute(North)!.Id, decision.DisputeId);
        simulator.AdvanceTo(Start.AddDays(3));
        Assert.Single(world.LeadershipDecisions);
        Assert.Null(world.LeadershipDecisions.Single().Outcome);

        var view = simulator.ViewLeadership(North);
        Assert.Contains("challenged Mikhail Orlov", view.Open!.Summary, StringComparison.Ordinal);
        Assert.NotNull(view.Open.Approaches.Single(item => item.Approach == LeadershipApproach.DecideByOffice).UnavailableReason);
        Assert.Null(view.Open.Approaches.Single(item => item.Approach == LeadershipApproach.Vote).UnavailableReason);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new DecideLeadershipByOfficeCommand(North, Mikhail)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldLeadershipVoteCommand(North, new[] { Aida })));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldLeadershipVoteCommand(North, new[] { Aida, Dmitri })));

        // From what is known, Sofia looks like a vote for the leader who vouched for her; that is flagged as uncertain.
        var ballot = new[] { Mikhail, Aida };
        var preview = Text(simulator.PreviewLeadershipVote(North, ballot));
        Assert.Contains("Mikhail Orlov 2, Aida Karimova 2 expected; 1 of 4 uncertain", preview, StringComparison.Ordinal);
        Assert.Contains("Sofia Volkov (weight 1): expected to vote for Mikhail Orlov - uncertain", preview, StringComparison.Ordinal);
        var sequence = world.IdentifierSequence;
        Assert.Equal(sequence, world.IdentifierSequence);

        simulator.Execute(new HoldLeadershipVoteCommand(North, ballot));

        var outcome = world.LeadershipDecisions.Single().Outcome!;
        Assert.Equal((LeadershipOutcomeKind.Succession, Aida, LeadershipApproach.Vote, GovernanceKind.Democratic),
            (outcome.Kind, outcome.LeaderId, outcome.Approach, outcome.Governance));
        Assert.Equal(new[] { (Mikhail, Mikhail), (Aida, Aida), (Nikita, Aida), (Sofia, Aida) },
            outcome.Ballots.Select(cast => (cast.VoterId, cast.ChoiceId!.Value)));
        Assert.Equal(new[] { new LeadershipDisagreement(Mikhail, "Voted for another candidate", true) }, outcome.Disagreements);
        var organization = world.Organizations[North];
        Assert.Equal(Aida, organization.LeaderId);
        Assert.Equal(outcome.Legitimacy, organization.LeadershipConfidence);
        Assert.InRange(outcome.Legitimacy, 60, 90);

        // The public record says who leads and how it was decided; the tally is the organization's own.
        var succession = world.History.Single(item => item.Type == "LeadershipSuccession");
        Assert.Equal("Aida Karimova succeeded to leadership of North Stand Collective after a members' vote.", succession.Description);
        Assert.Equal(succession.Id, outcome.SuccessionHistoryId);
        var concluded = world.History.Single(item => item.Id == outcome.HistoryId);
        Assert.Contains("Aida Karimova 3, Mikhail Orlov 1", concluded.Description, StringComparison.Ordinal);
        Assert.Contains("Openly opposed: Mikhail Orlov.", concluded.Description, StringComparison.Ordinal);
        Assert.Contains(simulator.VisibleHistory(Railway), item => item.Id == succession.Id);
        Assert.DoesNotContain(simulator.VisibleHistory(Railway), item => item.Id == concluded.Id);

        Assert.Equal("Became leader after a members' vote.", world.Memories.Single(memory => memory.HistoricalEventId == concluded.Id && memory.CharacterId == Aida).Summary);
        Assert.StartsWith("Opposed the outcome", world.Memories.Single(memory => memory.HistoricalEventId == concluded.Id && memory.CharacterId == Mikhail).Summary, StringComparison.Ordinal);
        Assert.StartsWith("Backed Aida Karimova", world.Memories.Single(memory => memory.HistoricalEventId == concluded.Id && memory.CharacterId == Sofia).Summary, StringComparison.Ordinal);
        Assert.Equal(new Relationship(Mikhail, Aida, GovernancePolicy.DissentTrustShift, 0, true), world.Relationships.Single(edge => edge.From == Mikhail && edge.To == Aida));

        // Concluded once: it cannot be reopened at will, and the dispute itself is still open.
        Assert.Null(simulator.OpenLeadershipDecision(North));
        Assert.Contains("can be reopened from", simulator.CallLeadershipReviewUnavailableReason(North), StringComparison.Ordinal);
        Assert.NotNull(simulator.OpenDispute(North));
        simulator.AdvanceTo(Start.AddDays(10));
        Assert.Single(world.LeadershipDecisions);
        Assert.Contains("Unresolved: Mikhail Orlov (voted for another candidate).", Text(simulator.ViewLeadership(North)), StringComparison.Ordinal);
    }

    [Fact]
    public void Council_rules_give_the_same_question_to_different_deciders_and_a_different_result()
    {
        var (world, simulator) = NorthArguingAboutFunding();
        simulator.Execute(new ChangeMembershipStatusCommand(North, Sofia, MembershipStatus.ActiveMember));
        simulator.Execute(new ChangeMembershipStatusCommand(North, Sofia, MembershipStatus.Organizer));
        simulator.Execute(new DecideGovernanceCommand(North, GovernanceKind.CollectiveCouncil));
        simulator.Execute(new CallLeadershipReviewCommand(North));
        Assert.Contains("the council decides, one seat one vote", simulator.ViewLeadership(North).Deciders, StringComparison.Ordinal);

        simulator.Execute(new HoldLeadershipVoteCommand(North, new[] { Mikhail, Aida }));

        // Two seats: the leader and the organizer. They split, and the greater authority behind the leader breaks the tie.
        var outcome = world.LeadershipDecisions.Single().Outcome!;
        Assert.Equal(new[] { (Mikhail, Mikhail), (Sofia, Aida) }, outcome.Ballots.Select(cast => (cast.VoterId, cast.ChoiceId!.Value)));
        Assert.Equal((LeadershipOutcomeKind.Retained, Mikhail, GovernanceKind.CollectiveCouncil), (outcome.Kind, outcome.LeaderId, outcome.Governance));
        Assert.Null(outcome.SuccessionHistoryId);
        Assert.DoesNotContain(world.History, item => item.Type == "LeadershipSuccession");
        var retained = world.History.Single(item => item.Type == "LeadershipRetained");
        Assert.Contains("put its leadership to a council vote", retained.Description, StringComparison.Ordinal);
        Assert.Contains("Mikhail Orlov remains leader.", retained.Description, StringComparison.Ordinal);
        Assert.Equal(Mikhail, world.Organizations[North].LeaderId);

        // A majority of the membership had no seat. Their disagreement is real but was never voiced.
        Assert.Equal(new[] { (Aida, false), (Nikita, false), (Sofia, true) },
            outcome.Disagreements.OrderBy(item => item.CharacterId.Value).Select(item => (item.CharacterId, item.Voiced)));
        Assert.InRange(outcome.Legitimacy, 30, 50);
        Assert.Equal(outcome.Legitimacy, world.Organizations[North].LeadershipConfidence);
        var record = Text(simulator.ViewLeadership(North));
        Assert.Contains("Openly opposed: Sofia Volkov.", record, StringComparison.Ordinal);
        Assert.DoesNotContain("Nikita", record, StringComparison.Ordinal);
        Assert.False(world.Memories.Single(memory => memory.HistoricalEventId == retained.Id && memory.CharacterId == Nikita).IsKnown);
        Assert.False(world.Relationships.Single(edge => edge.From == Nikita && edge.To == Mikhail).IsKnown);
    }

    [Fact]
    public void Single_leader_settles_it_alone_and_private_dissent_stays_private()
    {
        var (world, simulator) = NorthArguingAboutFunding();
        simulator.Execute(new DecideGovernanceCommand(North, GovernanceKind.SingleLeader));
        simulator.Execute(new CallLeadershipReviewCommand(North));

        Assert.Contains("holds no leadership vote while the office is filled", simulator.LeadershipApproachUnavailableReason(North, LeadershipApproach.Vote), StringComparison.Ordinal);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldLeadershipVoteCommand(North, new[] { Mikhail, Aida })));

        // What can be known beforehand: the two declared opponents. Sofia's objection cannot be foreseen.
        var preview = Text(simulator.PreviewLeadershipSettlement(North, LeadershipApproach.DecideByOffice, new LeadershipSettlementTerms(Mikhail, null, null)));
        Assert.Contains("2 of 3 other member(s) are expected to object", preview, StringComparison.Ordinal);
        Assert.Contains("Sofia Volkov: no objection expected - uncertain", preview, StringComparison.Ordinal);

        simulator.Execute(new DecideLeadershipByOfficeCommand(North, Mikhail));

        var outcome = world.LeadershipDecisions.Single().Outcome!;
        Assert.Equal((LeadershipOutcomeKind.Retained, Mikhail, LeadershipApproach.DecideByOffice, GovernanceKind.SingleLeader),
            (outcome.Kind, outcome.LeaderId, outcome.Approach, outcome.Governance));
        Assert.Equal(new[] { (Aida, true), (Nikita, true), (Sofia, false) },
            outcome.Disagreements.OrderBy(item => item.CharacterId.Value).Select(item => (item.CharacterId, item.Voiced)));
        Assert.InRange(outcome.Legitimacy, 25, 40);
        Assert.Equal(outcome.Legitimacy, world.Organizations[North].LeadershipConfidence);

        // Sofia's private disagreement changes her own tie and memory, and appears nowhere the organization can read.
        Assert.Equal(new Relationship(Sofia, Mikhail, -13, 0, false), world.Relationships.Single(edge => edge.From == Sofia && edge.To == Mikhail));
        var retained = world.History.Single(item => item.Type == "LeadershipRetained");
        Assert.Equal(("Privately disagreed when the leadership was settled by the outgoing leader's own decision.", false),
            world.Memories.Where(memory => memory.HistoricalEventId == retained.Id && memory.CharacterId == Sofia).Select(memory => (memory.Summary, memory.IsKnown)).Single());
        Assert.Contains("Openly opposed: Aida Karimova, Nikita Lebedev.", retained.Description, StringComparison.Ordinal);
        var readable = string.Join("\n", simulator.VisibleHistory(North).Select(item => item.Text).Append(Text(simulator.ViewLeadership(North))).Append(Text(simulator.ViewGovernance(North))));
        Assert.DoesNotContain("Privately", readable, StringComparison.Ordinal);
        Assert.DoesNotContain("Sofia Volkov (", readable, StringComparison.Ordinal);
        Assert.DoesNotContain("is wary of", readable, StringComparison.Ordinal);
        Assert.Contains("Sofia Volkov Regard of members 3 1 member(s) known to trust them, 0 known to be wary", readable, StringComparison.Ordinal);

        // Low legitimacy has a consequence through the existing confidence rule.
        simulator.AdvanceTo(Start.AddDays(1));
        Assert.Contains(simulator.PendingPlayerEvents(), item => item.DefinitionId.Value == "leadership-crisis");
    }

    [Fact]
    public void Negotiation_is_refused_without_enough_consent_and_stands_once_concessions_win_it()
    {
        var (world, simulator) = NorthArguingAboutFunding();
        simulator.Execute(new ChangeMembershipStatusCommand(North, Aida, MembershipStatus.ActiveMember));
        simulator.Execute(new CallLeadershipReviewCommand(North));
        var keep = new LeadershipSettlementTerms(Mikhail, null, null);
        var keepAndCommit = keep with { PolicyCommitment = PolicyPosition.For };
        var keepCommitAndPromote = keepAndCommit with { RoleOfferedTo = Aida };

        // From what is known, Sofia looks like consent; asked, she withholds it. The refusal is recorded and costs confidence.
        var projection = simulator.PreviewLeadershipSettlement(North, LeadershipApproach.Negotiate, keep);
        Assert.Contains("Expected consent 2 of 4; 3 needed", projection.Summary, StringComparison.Ordinal);
        Assert.Equal(2, projection.EstimatedWeight(Mikhail));
        Assert.Equal(4, projection.TotalWeight);
        Assert.Equal(3, projection.RequiredConsent);
        Assert.Equal(Mikhail, projection.Predictions.Single(p => p.Voter == Sofia).ExpectedChoice);
        Assert.False(simulator.NegotiateLeadership(North, keep));
        Assert.Equal(95, world.Organizations[North].LeadershipConfidence);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NegotiateLeadershipCommand(North, keep)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NegotiateLeadershipCommand(North, keep with { RoleOfferedTo = Nikita })));

        // Committing the group to the other side's position wins Sofia, which is still not a majority.
        Assert.Contains("Expected consent 2 of 4; 3 needed", simulator.PreviewLeadershipSettlement(North, LeadershipApproach.Negotiate, keepAndCommit).Summary, StringComparison.Ordinal);
        Assert.False(simulator.NegotiateLeadership(North, keepAndCommit));
        var open = simulator.OpenLeadershipDecision(North)!;
        Assert.Equal(new[] { (1, 3, 4), (2, 3, 4) }, open.FailedAttempts.Select(attempt => (attempt.ConsentWeight, attempt.RequiredWeight, attempt.TotalWeight)));
        Assert.Equal(new[] { Aida, Nikita }, open.FailedAttempts[1].Withheld);
        Assert.Equal(90, world.Organizations[North].LeadershipConfidence);
        Assert.NotNull(simulator.OpenDispute(North));
        Assert.Equal(MembershipStatus.ActiveMember, world.Organizations[North].Members[Aida]);
        Assert.Equal(2, simulator.ViewLeadership(North).Open!.FailedAttempts.Count);

        Assert.True(simulator.NegotiateLeadership(North, keepCommitAndPromote));

        var outcome = world.LeadershipDecisions.Single().Outcome!;
        Assert.Equal((LeadershipOutcomeKind.Retained, Mikhail, LeadershipApproach.Negotiate), (outcome.Kind, outcome.LeaderId, outcome.Approach));
        Assert.Equal(keepCommitAndPromote, outcome.Terms);
        Assert.Equal((3, 3, 4), GovernancePolicy.SettlementCount(outcome)!.Value);
        Assert.Null(GovernancePolicy.SettlementCount(outcome with { Approach = LeadershipApproach.DecideByOffice }));
        Assert.Null(GovernancePolicy.SettlementCount(outcome with { Approach = LeadershipApproach.Vote }));
        Assert.Null(GovernancePolicy.SettlementCount(outcome with { Ballots = [] }));
        Assert.Equal(new[] { (Mikhail, (CharacterId?)Mikhail), (Aida, Mikhail), (Nikita, null), (Sofia, Mikhail) }, outcome.Ballots.Select(cast => (cast.VoterId, cast.ChoiceId)));
        // The concessions are real: Aida is an organizer, and the group now holds the position its leader argued against.
        Assert.Equal(MembershipStatus.Organizer, world.Organizations[North].Members[Aida]);
        var dispute = world.PolicyDisputes.Single();
        Assert.Equal((PolicyDisputeStatus.Settled, PolicyPosition.For), (dispute.Status, dispute.SettledPosition!.Value));
        Assert.Contains("Works with the club on funded stand materials", world.Organizations[North].Principles);
        Assert.Null(simulator.OpenDispute(North));
        Assert.Contains(new LeadershipDisagreement(Nikita, "Withheld consent from the settlement", true), outcome.Disagreements);
        Assert.Contains(new LeadershipDisagreement(Mikhail, "Still opposes \"Accept club funding\"", true), outcome.Disagreements);
        Assert.Equal(new[] { "MembershipChanged", "PolicySettled", "LeadershipRetained" }, world.History.TakeLast(3).Select(item => item.Type));
        Assert.Contains("by negotiation: Mikhail Orlov stays as leader; the group commits to \"Accept club funding\"; Aida Karimova becomes an organizer",
            world.History.Last().Description, StringComparison.Ordinal);
        Assert.True(outcome.Legitimacy > 70);
        Assert.Contains(simulator.ViewGovernance(North).SettledPolicies, line => line.Contains("settled as \"Accept club funding\"", StringComparison.Ordinal));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new RaisePolicyQuestionCommand(North, GovernancePolicy.ClubFundedMaterials)));
    }

    [Fact]
    public void An_open_decision_owns_the_office_and_concluding_it_closes_a_pending_vacancy()
    {
        var (world, simulator) = Pilot();
        simulator.Execute(new ChangeMembershipStatusCommand(North, Mikhail, MembershipStatus.FormerMember));
        simulator.AdvanceTo(Start.AddDays(1));
        var vacancy = Assert.Single(simulator.PendingPlayerEvents(), item => item.DefinitionId.Value == "leadership-crisis");
        Assert.Null(simulator.ChoiceUnavailableReason(vacancy.Id, "elect-successor"));

        simulator.Execute(new CallLeadershipReviewCommand(North));

        Assert.Contains("open leadership decision", simulator.ChoiceUnavailableReason(vacancy.Id, "elect-successor"), StringComparison.Ordinal);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor")));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new SetLeaderCommand(North, Aida)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new CallLeadershipReviewCommand(North)));
        // No second vacancy event is raised while the decision is the pending process.
        simulator.AdvanceTo(Start.AddDays(5));
        Assert.Single(world.History, item => item.Type == "LeadershipVacancyDetected");
        Assert.Single(world.TriggeredEvents, item => item.DefinitionId.Value == "leadership-crisis" && item.OrganizationId == North);
        Assert.Contains("A vote needs at least two eligible candidates", simulator.LeadershipApproachUnavailableReason(North, LeadershipApproach.Vote), StringComparison.Ordinal);

        Assert.True(simulator.NegotiateLeadership(North, new LeadershipSettlementTerms(Aida, null, null)));

        Assert.Equal(Aida, world.Organizations[North].LeaderId);
        var succession = Assert.Single(world.History, item => item.Type == "LeadershipSuccession");
        Assert.Equal("Aida Karimova succeeded to leadership of North Stand Collective by a negotiated settlement.", succession.Description);
        Assert.Contains("takes the vacant office", world.History.Single(item => item.Type == "LeadershipDecisionConcluded").Description, StringComparison.Ordinal);
        var closed = world.TriggeredEvents.Single(item => item.Id == vacancy.Id);
        Assert.Equal((world.CurrentDate, (string?)null), (closed.ResolvedOn!.Value, closed.SelectedChoiceId));
        Assert.Contains(succession.Id.Value, world.History.Single(item => item.Type == "EventSuperseded").RelatedEntityIds);
        Assert.Empty(simulator.PendingPlayerEvents().Where(item => item.DefinitionId.Value == "leadership-crisis"));

        // The earlier vacancy route still works on its own afterwards.
        simulator.Execute(new ChangeMembershipStatusCommand(North, Aida, MembershipStatus.InactiveMember));
        simulator.Execute(new RecruitMemberCommand(North, Nikita));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var second = Assert.Single(simulator.PendingPlayerEvents(), item => item.DefinitionId.Value == "leadership-crisis");
        simulator.Execute(new ResolveEventCommand(second.Id, "elect-successor"));
        Assert.Equal(Nikita, world.Organizations[North].LeaderId);
        Assert.Equal(70, world.Organizations[North].LeadershipConfidence);
    }

    [Fact]
    public void Switching_position_reveals_nothing_and_leaves_the_decision_to_the_organizations_own_rules()
    {
        var (world, simulator) = NorthArguingAboutFunding();
        simulator.Execute(new NominateCandidateCommand(North, Dmitri));
        simulator.Execute(new CallLeadershipReviewCommand(North));

        world.SelectOrganization(Railway);

        // Railway Terrace reads its own members and records only.
        var railway = simulator.ViewGovernance(Railway);
        Assert.Equal(world.Organizations[Railway].Members.Keys.OrderBy(id => id.Value), railway.Authority.Select(item => item.CharacterId).OrderBy(id => id.Value));
        Assert.Null(railway.Dispute);
        Assert.Empty(railway.Factions);
        Assert.Null(simulator.ViewLeadership(Railway).Open);
        Assert.Empty(simulator.ViewLeadership(Railway).Record);
        Assert.DoesNotContain(simulator.VisibleHistory(Railway), item => InternalRecordTypes.Contains(item.Type));
        var iceberg = simulator.ViewIceberg(Railway, North);
        var icebergText = string.Join("\n", iceberg.AboveSurface.Concat(iceberg.BelowSurface).Select(entry => entry.Text).Append(iceberg.TheirView));
        Assert.DoesNotContain("club funding", icebergText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Nikita", icebergText, StringComparison.Ordinal);
        // It cannot act for the organization it no longer controls.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldLeadershipVoteCommand(North, new[] { Mikhail, Aida })));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AdmitCandidateCommand(North, Dmitri)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ConsultMembersCommand(North)));

        simulator.AdvanceTo(Start.AddDays(1));

        // North Stand concluded its own decision by a members' vote; its open bid simply waits.
        var outcome = world.LeadershipDecisions.Single().Outcome!;
        Assert.Equal((LeadershipApproach.Vote, Aida), (outcome.Approach, outcome.LeaderId));
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[North].Members[Dmitri]);
        Assert.True(world.MembershipCandidacies.Single(item => item.CharacterId == Dmitri).IsOpen);
        var seen = simulator.VisibleHistory(Railway);
        Assert.Contains(seen, item => item.Text == "Aida Karimova succeeded to leadership of North Stand Collective after a members' vote.");
        Assert.DoesNotContain(seen, item => InternalRecordTypes.Contains(item.Type));
        Assert.Contains("Led by Aida Karimova.", simulator.ViewIceberg(Railway, North).AboveSurface.Select(entry => entry.Text));

        // Railway Terrace runs the same systems for itself, by council rules, with its own known tie.
        simulator.Execute(new NominateCandidateCommand(Railway, Irina));
        Assert.Equal(new[] { Pavel }, simulator.ViewCandidacy(Railway, Irina).Recommenders.Select(item => item.MemberId));
        Assert.False(simulator.SeekRecommendation(Railway, Irina, Pavel));
        Assert.DoesNotContain(simulator.VisibleHistory(North), item => item.Text.Contains("Irina", StringComparison.Ordinal));
    }
}
