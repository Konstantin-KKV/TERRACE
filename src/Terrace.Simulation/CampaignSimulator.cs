using System.Security.Cryptography;
using Terrace.Core;

namespace Terrace.Simulation;

public sealed class CampaignSimulationResult
{
    public DateOnly FinalDate { get; init; }
    public int DaysAdvanced { get; init; }
    public int FixturesResolved { get; init; }
    public int SeasonsCompleted { get; init; }
    public decimal TotalMembershipIncome { get; init; }
    public int EventsTriggered { get; init; }
    public int EventsResolved { get; init; }
}

public sealed partial class CampaignSimulator
{
    private static readonly EventDefinitionId LeadershipCrisisDefinition = new("leadership-crisis");
    private static readonly EventDefinitionId DuesReviewDefinition = new("dues-review");
    private static readonly EventDefinitionId FixtureReflectionDefinition = new("fixture-reflection");
    private readonly WorldState _world;
    private readonly bool _recurringPilotSeasons;
    private readonly bool _autonomousMatchdayPlanning;
    private readonly bool _boundRecurringAgenda;
    private readonly bool _generateSupporterIntake;
    private readonly bool _autonomousRecruitment;
    private readonly bool _autonomousSuccession;
    private readonly bool _autonomousMentorship;
    private readonly bool _autonomousCommunityEvents;
    private readonly bool _autonomousSeasonReview;
    private readonly bool _participantDiaries;

    /// <param name="world">The campaign state this simulator advances.</param>
    /// <param name="recurringPilotSeasons">
    /// When true, the repository pilot league schedules its next season after each completed one (see
    /// <see cref="PilotLeagueCalendar"/>). Off by default so existing runs, harness modes and saves behave exactly as before.
    /// </param>
    /// <param name="autonomousMatchdayPlanning">Lets NPC organizations make paid domestic matchday commitments.</param>
    /// <param name="boundRecurringAgenda">
    /// When true, each organization holds at most one undecided "dues-review" and one undecided "fixture-reflection" prompt
    /// (see <see cref="HasOutstandingRecurringPrompt"/>). Independent of <paramref name="recurringPilotSeasons"/>; off by default.
    /// </param>
    /// <param name="generateSupporterIntake">
    /// When true, each generated pilot season from 2027 brings one newly adult simulated supporter per participant club on its
    /// first-round day (see <see cref="SupporterIntake"/>). Independent of the other options; off by default.
    /// </param>
    /// <param name="autonomousRecruitment">Lets NPC organizations process qualified bids around the opening round.</param>
    /// <param name="autonomousSuccession">Lets NPC leaders step back when a prepared successor is available.</param>
    /// <param name="autonomousMentorship">Lets NPC supporters meet hosts and earn matchday responsibilities.</param>
    /// <param name="autonomousCommunityEvents">Lets NPC groups fund a gathering after a completed pilot season.</param>
    /// <param name="autonomousSeasonReview">Lets groups react to repeated travel exclusions and recognize returning contingents.</param>
    public CampaignSimulator(WorldState world, bool recurringPilotSeasons = false, bool autonomousMatchdayPlanning = false,
        bool boundRecurringAgenda = false, bool generateSupporterIntake = false, bool autonomousRecruitment = false,
        bool autonomousSuccession = false, bool autonomousMentorship = false, bool autonomousCommunityEvents = false,
        bool autonomousSeasonReview = false, bool contextualEvents = false)
    {
        _world = world;
        _recurringPilotSeasons = recurringPilotSeasons;
        _autonomousMatchdayPlanning = autonomousMatchdayPlanning && world.Sandbox?.Rules?.AutomaticMatchdays != false;
        _boundRecurringAgenda = boundRecurringAgenda;
        _generateSupporterIntake = generateSupporterIntake && world.Sandbox?.Rules?.AnnualIntake != false;
        _autonomousRecruitment = autonomousRecruitment;
        _autonomousSuccession = autonomousSuccession;
        _autonomousMentorship = autonomousMentorship;
        _autonomousCommunityEvents = autonomousCommunityEvents;
        _autonomousSeasonReview = autonomousSeasonReview;
        _contextualEvents = contextualEvents;
        if (contextualEvents || world.EventDefinitions.ContainsKey(TraditionProject.Key)) ValidateProjectPrices();
        _participantDiaries = PilotPyramid.IsEnrolled(world);
        RegisterPilotEventDefinitions();
        foreach (var definition in _world.EventDefinitions.Values)
            ValidateEventDefinition(definition);
    }

    /// <summary>The rules used by the interactive pilot and reproducible live diagnostics.</summary>
    public static CampaignSimulator ForLivePilot(WorldState world) => ForLivePilot(world,true);

    // Reproducible counterfactuals can isolate the summer circulation round.
    // Previously booked readings always resolve, including under the earlier rules.
    private bool CirculationEnabled {get;init;}=true;
    public static CampaignSimulator ForLivePilot(WorldState world,bool circulateLetters) =>
        new(world, recurringPilotSeasons: true, autonomousMatchdayPlanning: true, boundRecurringAgenda: true,
            generateSupporterIntake: true, autonomousRecruitment: true, autonomousSuccession: true, autonomousMentorship: true,
            autonomousCommunityEvents: true, autonomousSeasonReview: true, contextualEvents: true)
            {CirculationEnabled=circulateLetters};

    public void Execute(CampaignCommand command)
    {
        switch (command)
        {
            case RecruitMemberCommand recruit:
                RecruitMember(recruit.OrganizationId, recruit.CharacterId);
                break;
            case NominateCandidateCommand candidate:
                NominateCandidate(candidate.OrganizationId, candidate.CharacterId);
                break;
            case ChangeMembershipStatusCommand membership:
                ChangeMembershipStatus(membership.OrganizationId, membership.CharacterId, membership.Status);
                break;
            case SetRelationshipCommand relationship:
                SetRelationship(relationship);
                break;
            case DecideGovernanceCommand governance:
                DecideGovernance(governance.OrganizationId, governance.Governance);
                break;
            case FileMaterialsCommand invoice:
                FileMaterials(invoice);
                break;
            case SpendCommand spend:
                Spend(spend.OrganizationId, spend.Amount, spend.Purpose);
                break;
            case SetLeadershipConfidenceCommand confidence:
                SetLeadershipConfidence(confidence.OrganizationId, confidence.Confidence);
                break;
            case SetLeaderCommand leader:
                SetLeader(leader.OrganizationId, leader.CharacterId);
                break;
            case ResolveEventCommand resolve:
                ResolveEvent(resolve.EventId, resolve.ChoiceId);
                break;
            case ConfirmMatchdayPlanCommand plan:
                ConfirmMatchdayPlan(plan.OrganizationId, plan.FixtureId, plan.OptionId);
                break;
            case ConfirmChoreographyCommand choreography:
                ConfirmChoreography(choreography.OrganizationId, choreography.FixtureId, choreography.LayoutId);
                break;
            case CancelChoreographyCommand withdrawal:
                CancelChoreography(withdrawal.OrganizationId, withdrawal.FixtureId, withdrawal.Reason);
                break;
            case ProposeJointChoreographyCommand proposal:
                ProposeJointChoreography(proposal.OrganizationId, proposal.FixtureId, proposal.LayoutId, proposal.PartnerOrganizationId);
                break;
            case InquireAboutOrganizationCommand inquiry:
                InquireAboutOrganization(inquiry.ObserverId, inquiry.SubjectId);
                break;
            case HoldOpenMeetingCommand meeting:
                HoldOpenMeeting(meeting.ObserverId, meeting.SubjectId);
                break;
            case CorroborateClaimCommand corroboration:
                CorroborateClaim(corroboration.ObserverId, corroboration.ClaimId, corroboration.Method);
                break;
            case SeekRecommendationCommand recommendation:
                SeekRecommendation(recommendation.OrganizationId, recommendation.CharacterId, recommendation.MemberId);
                break;
            case WaiveAdmissionRuleCommand waiver:
                WaiveAdmissionRule(waiver.OrganizationId, waiver.CharacterId);
                break;
            case AdmitCandidateCommand admit:
                AdmitCandidate(admit.OrganizationId, admit.CharacterId);
                break;
            case DeclineCandidateCommand decline:
                DeclineCandidate(decline.OrganizationId, decline.CharacterId);
                break;
            case RaisePolicyQuestionCommand policy:
                RaisePolicyQuestion(policy.OrganizationId, policy.PolicyId);
                break;
            case ConsultMembersCommand consult:
                ConsultMembers(consult.OrganizationId);
                break;
            case CallLeadershipReviewCommand review:
                CallLeadershipReview(review.OrganizationId);
                break;
            case DecideLeadershipByOfficeCommand decide:
                DecideLeadershipByOffice(decide.OrganizationId, decide.CandidateId);
                break;
            case NegotiateLeadershipCommand negotiate:
                NegotiateLeadership(negotiate.OrganizationId, negotiate.Terms);
                break;
            case HoldLeadershipVoteCommand vote:
                HoldLeadershipVote(vote.OrganizationId, vote.Ballot);
                break;
            case FoundBranchCommand found:
                FoundBranch(found.ParentId, found.SiteId, found.LocalLeaderId, found.Autonomy);
                break;
            case SetBranchAutonomyCommand autonomy:
                SetBranchAutonomy(autonomy.ParentId, autonomy.BranchId, autonomy.Autonomy);
                break;
            case AllocateBranchBudgetCommand allocation:
                AllocateBranchBudget(allocation.ParentId, allocation.BranchId, allocation.Amount, allocation.PurposeId);
                break;
            case HoldFundraiserCommand fundraiser:
                HoldFundraiser(fundraiser.OrganizationId, fundraiser.PurposeId);
                break;
            case PayBudgetExpenseCommand expense:
                PayBudgetExpense(expense.OrganizationId, expense.ExpenseId, expense.FundId);
                break;
            case RequestFundRedesignationCommand redesignation:
                RequestFundRedesignation(redesignation.BranchId, redesignation.FundId, redesignation.PurposeId);
                break;
            case ProposeBranchIndependenceCommand independence:
                ProposeBranchIndependence(independence.BranchId, independence.Settlement);
                break;
            case ConductFinancialReviewCommand review:
                ConductFinancialReview(review.OrganizationId);
                break;
            case SaveStandDesignCommand design:
                SaveStandDesign(design.OrganizationId, design.DesignId, design.Name, design.SectorId, design.Layers, design.DesignerId);
                break;
            case CreateBannerCommand banner:
                CreateBanner(banner.OrganizationId, banner.Specification);
                break;
            case BookBannerCommand booking:
                BookBanner(booking.OrganizationId, booking.BannerId, booking.FixtureId, booking.HandFlag);
                break;
            case RestoreBannerCommand restore:
                RestoreBanner(restore.OrganizationId, restore.BannerId);
                break;
            case RetireBannerCommand retirement:
                RetireBanner(retirement.OrganizationId, retirement.BannerId);
                break;
            case PrepareChantCommand chant:
                PrepareChant(chant.OrganizationId, chant.FixtureId, chant.MotifId, chant.PairPractice);
                break;
            case ScheduleCommunityEventCommand community:
                ScheduleCommunityEvent(community.OrganizationId, community.Kind, community.Scale, community.Date, community.FundId);
                break;
            case SetPlayerTierCommand tier:
                SetPlayerTier(tier.OrganizationId, tier.Kind, tier.TargetId, tier.Tier);
                break;
            case ArrangeInternationalProgramCommand international:
                ArrangeInternationalProgram(international.OrganizationId, international.Kind, international.PartnerId);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(command), command, "Unsupported campaign command.");
        }
    }

    public CampaignSimulationResult AdvanceTo(DateOnly targetDate) => AdvanceToCore(targetDate, interruptible: false);

    private CampaignSimulationResult AdvanceToCore(DateOnly targetDate, bool interruptible)
    {
        if (targetDate < _world.CurrentDate) throw new ArgumentOutOfRangeException(nameof(targetDate));

        // Avoid indexing small campaigns or idle commands. Never retain indexes between controls or after a failure.
        if (targetDate == _world.CurrentDate ||
            (_world.Fixtures.Count < 384 && targetDate.DayNumber - _world.CurrentDate.DayNumber < 365))
            return AdvanceDays(targetDate, interruptible);
        _advancing = new AdvanceRecords(_world);
        try { return AdvanceDays(targetDate, interruptible); }
        finally { _advancing = null; }
    }

    private CampaignSimulationResult AdvanceDays(DateOnly targetDate, bool interruptible)
    {
        var start = _world.CurrentDate;
        var fixturesResolved = 0;
        var seasonsCompleted = 0;
        decimal membershipIncome = 0;
        // A per-advance index, reconstructed on a mid-month resume. No mutable cache
        // survives a switch, interrupted advance or reload.
        HashSet<ClubId>? reported = null;
        if (_world.LinkedCircuit != null && !_participantDiaries)
        {
            reported = [];
            var first = start.AddDays(1-start.Day);
            foreach (var f in _world.Fixtures.Where(f => f.Date >= first && f.Date <= start && f.Result != null))
            {
                reported.Add(f.HomeClubId);
                reported.Add(f.AwayClubId);
            }
        }
        var consignments = _world.GoodsRuns.Count==0 ? null : _world.GoodsRuns.Where(r=>r.Stall!=null && r.Returned==null)
            .ToLookup(r=>r.Stall!.Due);
        var goodsQueue = _world.GoodsRuns.Count == 0 ? null
            : Enumerable.Range(0, _world.GoodsRuns.Count).Where(i => _world.GoodsRuns[i].Open).ToList();
        var eventsTriggeredBefore = _world.TriggeredEvents.Count;
        var eventsResolvedBefore = _world.TriggeredEvents.Count(e => e.ResolvedOn is not null);

        for (var date = start; date < targetDate;)
        {
            date = date.AddDays(1);
            _world.AdvanceDate(date);
            if (date.Day == 1) _world.Wire?.CloseMonth(_world);
            AdvanceCharters(date);
            AdvanceHarbour(date);
            ReissueHarbourCup(date);
            ReviewHarbourReturn(date);
            SettleEnd(date);
            ReopenGate(date);
            SettleTrust(date);
            DecideRoom(date);
            ReviewPrintGuest(date);
            if (date.Day == 1) reported?.Clear();
            // A save whose pilot season completed before recurring seasons existed resumes on the first day advanced.
            if (date.DayNumber == start.DayNumber + 1)
            {
                PlanNextPilotSeason();
                PlanNextVeylandSeason();
                PlanNextNorhavenSeason();
            }
            // Newcomers arrive before anything else happens on the day, and in particular before its fixtures are settled.
            AdmitSupporterIntake(date, firstDayAdvanced: date.DayNumber == start.DayNumber + 1);
            AdvanceNpcRecruitment(date);
            AnswerGuestPetitions(date);
            AnswerHomePrices(date);
            AdvanceClubInstitutions(date);
            AdvanceRegionalEconomy(date);
            DeliverPantry(date);
            _world.NorthernFile?.Publish(_world,date);
            AdvancePersonalCareer(date);
            TakePlannedRest(date);
            if (goodsQueue is { Count: > 0 }) DeliverGoods(goodsQueue, date);
            var resolvedToday = new List<(Fixture Fixture, HistoricalEvent History)>();
            foreach (var (index,fixture) in FixturesDue(date))
            {
                var resolved = ResolveFixture(fixture);
                _world.Fixtures[index] = resolved;
                var history = AddHistory(date, "FixtureResult",
                    $"{ClubName(resolved.HomeClubId)} v {ClubName(resolved.AwayClubId)}: {resolved.Result!.Value.HomeGoals}-{resolved.Result!.Value.AwayGoals}",
                    resolved.Id.Value, resolved.HomeClubId.Value, resolved.AwayClubId.Value);
                if (!_participantDiaries)
                {
                    ShareRoutineResult(resolved.HomeClubId, history, reported);
                    ShareRoutineResult(resolved.AwayClubId, history, reported);
                }
                ResolveMatchdayPlans(resolved, history);
                ReadClubResults(resolved,history);
                SignDerbyCaptions(resolved);
                RecordNpcMatchdayIntroductions(resolved);
                AdvanceNpcMatchdayRoles(resolved);
                ResolvePersonalTrip(resolved);
                ResolveWelcome(resolved);
                ResolveInterval(resolved);
                ResolveScarf(resolved);
                ResolvePersonalAwayDay(resolved,history.Id);
                ResolveChoreographies(resolved, history);
                // Draws identifiers only when a banner was booked for this fixture.
                ResolveBannerBookings(resolved, history);
                ResolveChants(resolved, history);
                ResolveInternationalProgram(resolved, history);
                ResolveBoycotts(resolved);
                MarkFarewell(resolved,history);
                TriggerEvents(EventTriggerKind.FixtureResolved, history,
                    onlyClubs: new[] { resolved.HomeClubId, resolved.AwayClubId });
                OfferStandReturns(resolved);
                ReviewServiceVisits(fixture.Id);
                resolvedToday.Add((resolved, history));
                fixturesResolved++;
            }
            if (_world.Career is { } applicantCareer)
                ReviewPersonalApplications(applicantCareer, date, afterMatches: true);

            SettleNorthport(date);
            SettlePort(date);
            SettleSectionPrints(date);
            if (consignments is { Count:>0 })
                foreach (var stock in consignments[date]) CloseShopWindow(stock.Id);
            ResolveSocietyGame(date);
            ResolveGuestJourney(date);

            // Competitions are updated once all of the day's fixtures are in, before finances and organization activity.
            if (resolvedToday.Count > 0)
            {
                foreach (var calendar in _world.Calendars)
                    if (calendar.Cut(_world,date) is { } split)
                        AddHistory(date,LeagueCalendar.CutRecord,$"{split.DisplayName} · {calendar.PoolSize(split)} / {split.Participants.Count-calendar.PoolSize(split)}",
                            [split.Id.Value,..split.FixtureIds.Skip(calendar.RegularGames(split)).Select(id=>id.Value)]);
                var completedToday = CompleteSeasons(date, resolvedToday);
                seasonsCompleted += completedToday;
                foreach(var calendar in _world.Calendars)
                    if(calendar.DrawPlayoff(_world,date) is { } scheduled)
                    {
                        var round=scheduled.Draw;
                        AddHistory(date,LeagueCalendar.PlayoffRecord,$"{scheduled.Owner.DisplayName} · {round.Stage}",
                            [round.Games[0].Id.Value,scheduled.Owner.Id.Value,..round.Games.Skip(1).Select(f=>f.Id.Value)]);
                    }
                // The next season is planned right after the final result, so the next fixture is known at once.
                if (completedToday > 0 || resolvedToday.Any(pair=>LeagueCalendar.IsChallengeGame(pair.Item1)))
                    foreach (var calendar in _world.Calendars)
                        if (calendar.Next(_world,date) is { } change)
                            AddHistory(date,LeagueCalendar.MoveRecord,
                                $"{change.First.DisplayName} · ↑ {string.Join(", ",change.Up.Select(ClubName))} · ↓ {string.Join(", ",change.Down.Select(ClubName))}",
                                [change.First.Id.Value,change.Second.Id.Value,..change.Up.Concat(change.Down).Select(c=>c.Value)]);
                if (completedToday > 0)
                {
                    ReviewNpcSeason(date);
                    PlanNextPilotSeason();
                    PlanNextVeylandSeason();
                    PlanNextNorhavenSeason();
                    PlanNpcRegionalExchanges(date);
                    PlanNpcCommunityEvents(date);
                }
            }

            if (date.Day == 1)
            {
                foreach (var organization in _world.Organizations.Values.OrderBy(o => o.Id.Value).ToList())
                {
                    if (_world.IsDissolved(organization.Id)) continue;
                    if (PauseCollection(organization, date))
                    {
                        PayMonthlyOperatingCosts(organization.Id, date);
                        continue;
                    }
                    var income = CollectMemberDues(organization, date);
                    if (income == 0) continue;

                    _world.Organizations[organization.Id] = organization with { Cash = organization.Cash + income };
                    var transactionId = _world.NextDeterministicGuid();
                    _world.Transactions.Add(new FinancialTransaction(transactionId, date, income, "Members", organization.Id.Value.ToString(), "Membership dues"));
                    var history = AddHistory(date, "MembershipIncome",
                        $"{organization.Name} received {income:0.00} in membership dues.", organization.Id.Value, transactionId);
                    if (!_participantDiaries)
                        RememberForOrganization(organization, history, "Membership dues were collected.");
                    PayMonthlyOperatingCosts(organization.Id, date);
                    TriggerEvents(EventTriggerKind.MembershipIncome, history, organization.Id);
                    membershipIncome += income;
                }

                // Draws identifiers only when an affiliated branch exists and remits.
                RemitBranchDues();
                ConsiderNpcBranchSplits(date);
            }

            // Consumes identifiers only when an inter-organization obligation falls due.
            SettleDueObligations(date);
            SettleDueHeadquarters(date);
            CloseFoodCalls(date);
            ResolveCommunityEvents(date);
            DeliverProgrammes(date);
            DeliverEditions(date);
            if(CirculationEnabled && date is {Month:7,Day:1}) CirculateLetters(date);
            ConveneStandCouncils(date);
            SettleStandDebates(date);
            ReviewStandDuty(date);
            SettleArchiveLessons(date);
            CloseMissingHandoverReviews(date);
            SettleStandReturns(date);
            AdvanceMuseumCorrespondence(date);
            CheckLeadershipCrises(date);
            // Both steps consume identifiers only when a policy dispute or a leadership decision is open.
            CheckLeadershipChallenges();
            ResolvePendingEventsForNpcs();
            ResolveLeadershipDecisionsForNpcs();
            AdvanceOrganizationContinuity(date);
            PlanNpcMatchdays(date);
            AdvanceCityOutings(date);
            // Return only after *all* work due today, even if the first fixture
            // or the first organization already generated a reason to stop.
            if (interruptible && DecisionStop(afterAdvance: true) != null)
            {
                targetDate = date;
                break;
            }
        }

        _world.AdvanceDate(targetDate);
        return new CampaignSimulationResult
        {
            FinalDate = targetDate,
            DaysAdvanced = targetDate.DayNumber - start.DayNumber,
            FixturesResolved = fixturesResolved,
            SeasonsCompleted = seasonsCompleted,
            TotalMembershipIncome = membershipIncome,
            EventsTriggered = _world.TriggeredEvents.Count - eventsTriggeredBefore,
            EventsResolved = _world.TriggeredEvents.Count(e => e.ResolvedOn is not null) - eventsResolvedBefore
        };
    }

    public void RecruitMember(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = OperatingOrganization(organizationId);
        var character = GetCharacter(characterId);
        ValidateRecruitment(organization, character);
        organization.Members[characterId] = MembershipStatus.RegularMember;
        RecordOrganizationEvent(organization, "MemberRecruited", $"{character.Name} joined {organization.Name}.",
            new[] { characterId.Value, organizationId.Value }, new[] { characterId });
    }

    public void NominateCandidate(OrganizationId organizationId, CharacterId characterId) =>
        NominateCandidate(organizationId, characterId, nominatedByNpc: false);

    private void NominateCandidate(OrganizationId organizationId, CharacterId characterId, bool nominatedByNpc)
    {
        var organization = OperatingOrganization(organizationId);
        var character = GetCharacter(characterId);
        ValidateRecruitment(organization, character);
        organization.Members[characterId] = MembershipStatus.Candidate;
        var nomination = RecordInternal(organization, "CandidateNominated", $"{character.Name} became a candidate for {organization.Name}.",
            new[] { characterId }, characterId.Value, organizationId.Value);
        // The record and memories keep their earlier identifiers; the bid itself is drawn after them.
        OpenCandidacyFor(organization, character, nomination, nominatedByNpc);
    }

    public void ChangeMembershipStatus(OrganizationId organizationId, CharacterId characterId, MembershipStatus status) =>
        ChangeMembershipStatus(organizationId, characterId, status, retirement: false);

    private void ChangeMembershipStatus(OrganizationId organizationId, CharacterId characterId, MembershipStatus status, bool retirement)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        var organization = OperatingOrganization(organizationId);
        var character = GetCharacter(characterId);
        if (!organization.Members.TryGetValue(characterId, out var current))
            throw new InvalidOperationException($"{character.Name} is not recorded as a member of {organization.Name}.");
        if (!CanTransition(current, status) && !(retirement && current == MembershipStatus.RegularMember
            && status == MembershipStatus.Veteran && character.SteppedBackOn == _world.CurrentDate))
            throw new InvalidOperationException($"Membership cannot transition from {current} to {status}.");
        // An open bid is decided by admission, which checks that it qualifies; a status change must not bypass that.
        var openBid = current == MembershipStatus.Candidate ? OpenCandidacy(organizationId, characterId) : null;
        if (openBid is not null && status == MembershipStatus.RegularMember)
            throw new InvalidOperationException($"{character.Name} has an open bid for membership; admit or decline it through the admission decision.");

        organization.Members[characterId] = status;
        var change = RecordOrganizationEvent(organization, "MembershipChanged",
            new RosterTransition(current,status).Describe(character.Name,organization.Name),
            new[] { characterId.Value, organizationId.Value }, new[] { characterId });
        if (openBid is not null)
            CloseCandidacyAsDeclined(openBid, change);
        if (organization.LeaderId == characterId && !IsEligibleLeader(organization, characterId))
            VacateLeadership(organization);
    }

    public void SetRelationship(SetRelationshipCommand command)
    {
        if (command.From == command.To) throw new ArgumentException("A character cannot have a relationship edge to themself.", nameof(command));
        if (command.Trust is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(command), "Trust must be between -100 and 100.");
        if (command.Affinity is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(command), "Affinity must be between -100 and 100.");
        var from = GetCharacter(command.From);
        GetCharacter(command.To);
        var index = _world.Relationships.FindIndex(r => r.From == command.From && r.To == command.To);
        var relationship = index >= 0
            ? new Relationship(command.From, command.To, command.Trust, command.Affinity, command.IsKnown || _world.Relationships[index].IsKnown)
            : new Relationship(command.From, command.To, command.Trust, command.Affinity, command.IsKnown);
        if (index >= 0)
            _world.Relationships[index] = relationship;
        else
            _world.Relationships.Add(relationship);

        var history = AddHistory(_world.CurrentDate, "RelationshipChanged",
            $"{from.Name}'s relationship with {_world.Characters[command.To].Name} changed.", command.From.Value, command.To.Value);
        AddMemory(command.From, history, "A relationship changed.", 2, command.IsKnown);
    }

    public void DecideGovernance(OrganizationId organizationId, GovernanceKind governance)
    {
        if (!Enum.IsDefined(governance)) throw new ArgumentOutOfRangeException(nameof(governance));
        var organization = OperatingOrganization(organizationId);
        if (organization.Governance == governance)
            throw new InvalidOperationException($"{organization.Name} already uses {governance} governance.");

        // A bare world under construction has no electorate yet.
        if (organization.Members.Count==0 && _world.History.All(e=>e.Type!="CampaignStarted"))
        {
            InstallCharter(organization,governance,[organizationId.Value]);
            return;
        }
        SubmitCharter(CharterProposal(organizationId,governance) ??
            throw new InvalidOperationException("The group cannot change its rules during another review or without a chair."));
    }

    public void Spend(OrganizationId organizationId, decimal amount, string purpose)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Spending amount must be positive.");
        if (string.IsNullOrWhiteSpace(purpose)) throw new ArgumentException("A spending purpose is required.", nameof(purpose));
        var organization = OperatingOrganization(organizationId);
        if (amount > organization.Cash)
            throw new InvalidOperationException($"{organization.Name} does not have enough funds.");

        _world.Organizations[organizationId] = organization with { Cash = organization.Cash - amount };
        var transactionId = _world.NextDeterministicGuid();
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -amount,
            organizationId.Value.ToString(), purpose.Trim(), "Organizational expense"));
        RecordOrganizationEvent(organization, "OrganizationalExpense",
            $"{organization.Name} spent {amount:0.00} on {purpose.Trim()}.", new[] { organizationId.Value, transactionId });
    }

    public void SetLeadershipConfidence(OrganizationId organizationId, int confidence)
    {
        if (confidence is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(confidence), "Leadership confidence must be between 0 and 100.");
        var organization = OperatingOrganization(organizationId);
        if (organization.LeadershipConfidence == confidence) return;
        _world.Organizations[organizationId] = organization with { LeadershipConfidence = confidence };
        RecordOrganizationEvent(organization, "LeadershipConfidenceChanged",
            $"Confidence in {organization.Name}'s leadership changed from {organization.LeadershipConfidence} to {confidence}.",
            new[] { organizationId.Value }, organization.LeaderId is { } leaderId ? new[] { leaderId } : null);
    }

    public void SetLeader(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = OperatingOrganization(organizationId);
        if (OpenLeadershipDecision(organizationId) is not null)
            throw new InvalidOperationException($"{organization.Name} has an open leadership decision; the office is filled by concluding it.");
        AppointLeader(organization, characterId);
    }

    /// <summary>
    /// The single leadership eligibility rule: an existing character who supports the organization's club and holds a
    /// regular, active, organizer, or veteran membership in it. A personal refusal or retirement still takes precedence.
    /// </summary>
    public bool IsEligibleLeader(OrganizationId organizationId, CharacterId characterId) =>
        IsEligibleLeader(GetOrganization(organizationId), characterId);

    /// <summary>
    /// Returns null when the choice can currently be applied to the pending event, otherwise a player-facing reason.
    /// <see cref="ResolveEvent"/> rejects unavailable choices before any mutation.
    /// </summary>
    public string? ChoiceUnavailableReason(TriggeredEventId eventId, string choiceId)
    {
        var triggered = _world.TriggeredEvents.FirstOrDefault(e => e.Id == eventId)
            ?? throw new KeyNotFoundException($"Triggered event {eventId.Value} does not exist.");
        if ((StandHandover.Applies(triggered.DefinitionId) || StandReturn.Applies(triggered.DefinitionId) || triggered.DefinitionId == GroupService.Key)
            && !IsPlayerControlled(triggered.OrganizationId))
            return "This decision belongs to another council.";
        if (triggered.DefinitionId == MuseumCollaborationPolicy.Invitation && !IsPlayerControlled(triggered.OrganizationId))
            return OnlySelected;
        if (triggered.DefinitionId == ArchiveCustody.Key && !IsPlayerControlled(triggered.OrganizationId))
            return "This archive decision belongs to another council.";
        if (triggered.ResolvedOn is not null) return "This event has already been resolved.";
        if (!_world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition))
            throw new InvalidDataException($"Event definition {triggered.DefinitionId.Value} is missing.");
        var choice = definition.Choices.SingleOrDefault(c => c.Id == choiceId)
            ?? throw new ArgumentException($"Choice '{choiceId}' is not available for event '{definition.Id.Value}'.", nameof(choiceId));
        return ChoiceUnavailableReason(triggered, choice);
    }

    private string? ChoiceUnavailableReason(TriggeredEvent triggered, EventChoice choice, bool automatic = false)
    {
        // Effects are checked in application order against a projected cash balance and leader, so a composite
        // choice is accepted only if every effect will succeed when applied in sequence.
        if (StandHandover.Applies(triggered.DefinitionId)) return HandoverProblem(triggered,choice.Id,automatic);
        if (triggered.DefinitionId == GroupService.Key) return ServiceProblem(triggered,choice.Id,automatic);
        if (StandReturn.Applies(triggered.DefinitionId)) return StandProblem(triggered,choice.Id);
        if (triggered.DefinitionId == ArchiveCustody.Key) return ArchiveProblem(triggered,choice.Id);
        if (MuseumCollaborationChoiceReason(triggered, choice) is { } blocked) return blocked;
        if (ProjectOption(triggered, choice) is { } plan) return ProjectTerms(triggered, plan).Reason;
        var organization = GetOrganization(triggered.OrganizationId);
        if (!IsChoiceOffered(triggered, choice))
            return $"{organization.Name} has no corroborated grounds for this option.";
        var projectedCash = organization.Cash;
        var projectedLeader = organization.LeaderId;
        foreach (var effect in choice.Effects)
        {
            switch (effect.Kind)
            {
                case EventEffectKind.OrganizationFinance:
                    projectedCash += effect.FinancialDelta;
                    if (projectedCash < 0) return "An event consequence cannot overdraw organization funds.";
                    break;
                case EventEffectKind.CounterpartRelationship or EventEffectKind.AdvanceFunds
                    when triggered.CounterpartOrganizationId is not { } counterpart || !_world.Organizations.ContainsKey(counterpart):
                    return "This option needs another organization, and none is recorded for this event.";
                case EventEffectKind.AdvanceFunds:
                    if (effect.FinancialDelta >= 0 || effect.Days <= 0)
                        return "An advance must move a positive amount with a repayment period.";
                    if (effect.Days > DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber)
                        return "The repayment date falls outside the campaign calendar.";
                    projectedCash += effect.FinancialDelta;
                    if (projectedCash < 0) return "An event consequence cannot overdraw organization funds.";
                    break;
                case EventEffectKind.LeadershipConfidence when projectedLeader is null:
                    return $"{organization.Name} has no leader to express confidence in.";
                case EventEffectKind.LeadershipSuccession:
                    if (OpenLeadershipDecision(organization.Id) is not null)
                        return $"{organization.Name} has an open leadership decision; the office is filled by concluding it.";
                    var candidates = EventSuccessors(organization, projectedLeader);
                    if (candidates.Count == 0)
                        return $"{organization.Name} has no member currently eligible to lead.";
                    projectedLeader = candidates[0];
                    break;
            }
        }

        return null;
    }

    private bool IsEligibleLeader(Organization organization, CharacterId characterId) =>
        _world.Characters.TryGetValue(characterId, out var character)
        && _world.PrimaryClub(character.Id) == organization.ClubId
        && organization.Members.TryGetValue(characterId, out var status)
        && CanLead(status)
        && character.SteppedBackOn is null
        && !(_world.Career is { } career && career.CharacterId==characterId &&
            (career.IsRetired || career.DeclinedOffice(organization.Id)));

    /// <summary>Eligible members other than the current leader, in deterministic NPC preference order.</summary>
    private IReadOnlyList<CharacterId> SuccessionCandidates(Organization organization) =>
        SuccessionCandidates(organization, organization.LeaderId);

    private IReadOnlyList<CharacterId> SuccessionCandidates(Organization organization, CharacterId? leader) =>
        organization.Members.Keys
            .Where(id => id != leader && IsEligibleLeader(organization, id))
            .OrderByDescending(id => LeadershipRank(organization.Members[id]))
            .ThenBy(id => id.Value)
            .ToList();

    /// <summary>The only code path that fills leadership; used by direct commands and event consequences.</summary>
    private HistoricalEvent AppointLeader(Organization organization, CharacterId characterId, int confidence = 70, string? description = null)
    {
        var character = GetCharacter(characterId);
        if (_world.PrimaryClub(character.Id) != organization.ClubId)
            throw new InvalidOperationException($"{character.Name} does not support {organization.Name}'s club.");
        if (_world.Career?.CharacterId==characterId && _world.Career.DeclinedOffice(organization.Id))
            throw new InvalidOperationException("This member declined the leadership role.");
        if (!IsEligibleLeader(organization, characterId))
            throw new InvalidOperationException($"{character.Name} must be a current member to lead {organization.Name}.");
        if (organization.LeaderId == characterId)
            throw new InvalidOperationException($"{character.Name} already leads {organization.Name}.");

        _world.Organizations[organization.Id] = organization with { LeaderId = characterId, LeadershipConfidence = confidence };
        var appointment = RecordOrganizationEvent(organization, "LeadershipSuccession",
            description ?? $"{character.Name} succeeded to leadership of {organization.Name}.",
            new[] { characterId.Value, organization.Id.Value }, new[] { characterId });
        // A chair cannot also be the extra desk on a paid journey. Close only
        // their own assignment, through the same audited return as a recall.
        if (ReturnsTravelList(organization.Id,characterId))
            SetTravelDelegate(organization.Id,null);
        SupersedePendingOfficeEvents(organization, appointment);
        return appointment;
    }

    /// <summary>
    /// Once the office is filled, a vacancy question and, in live play, a confidence question about
    /// the previous mandate no longer apply. Preserve the cause, the replacement and the absence of a vote.
    /// </summary>
    private void SupersedePendingOfficeEvents(Organization organization, HistoricalEvent appointment)
    {
        foreach (var stale in _world.TriggeredEvents
                     .Where(e => e.OrganizationId == organization.Id && e.ResolvedOn is null)
                     .OrderBy(e => e.Id.Value)
                     .ToList())
        {
            var cause = _world.History.FindLast(h => h.Id == stale.TriggeringHistoryId);
            var vacancy = cause?.Type == "LeadershipVacancyDetected";
            if (!vacancy && !(_autonomousSuccession && stale.DefinitionId == LeadershipCrisisDefinition
                && cause?.Type == "LeadershipCrisisDetected")) continue;
            var index = _world.TriggeredEvents.IndexOf(stale);
            _world.TriggeredEvents[index] = stale with { ResolvedOn = _world.CurrentDate };
            var title = _world.EventDefinitions.TryGetValue(stale.DefinitionId, out var definition) ? definition.Title : stale.DefinitionId.Value;
            var history = AddHistory(_world.CurrentDate, "EventSuperseded",
                vacancy ? $"{title}: closed without a decision because the vacant office was filled."
                    : $"{title}: closed without a decision because a new leader took office.",
                stale.Id.Value, organization.Id.Value, stale.TriggeringHistoryId.Value, appointment.Id.Value);
            AddMemories(stale.EligibleCharacters, history, "The leadership question was settled by an appointment.", 2, true);
        }
    }

    private void VacateLeadership(Organization organization)
    {
        var current = GetOrganization(organization.Id);
        if (current.LeaderId is not { } leaderId) return;
        _world.Organizations[organization.Id] = current with { LeaderId = null, LeadershipConfidence = 0 };
        var name = _world.Characters.TryGetValue(leaderId, out var leader) ? leader.Name : leaderId.Value.ToString();
        RecordOrganizationEvent(current, "LeadershipVacated",
            $"{name} no longer leads {current.Name}; the office is vacant.",
            new[] { leaderId.Value, current.Id.Value }, new[] { leaderId });
    }

    public void ResolveEvent(TriggeredEventId eventId, string choiceId) => ResolveEvent(eventId, choiceId, automatic: false);

    private void ResolveEvent(TriggeredEventId eventId, string choiceId, bool automatic)
    {
        if (string.IsNullOrWhiteSpace(choiceId)) throw new ArgumentException("An event choice is required.", nameof(choiceId));
        var index = _world.TriggeredEvents.FindIndex(e => e.Id == eventId);
        if (index < 0) throw new KeyNotFoundException($"Triggered event {eventId.Value} does not exist.");
        var triggered = _world.TriggeredEvents[index];
        if (triggered.ResolvedOn is not null) throw new InvalidOperationException("This event has already been resolved.");
        if (triggered.DefinitionId == MuseumCollaborationPolicy.Invitation && !automatic && !IsPlayerControlled(triggered.OrganizationId))
            throw new InvalidOperationException(OnlySelected);
        if (StandReturn.Applies(triggered.DefinitionId) && (StandExpired(triggered) || !automatic && !IsPlayerControlled(triggered.OrganizationId)))
            throw new InvalidOperationException("This decision needs an open invitation in the selected council.");
        if (triggered.DefinitionId == ArchiveCustody.Key && (ArchiveExpired(triggered) ||
            !automatic && !IsPlayerControlled(triggered.OrganizationId)))
            throw new InvalidOperationException("This archive decision belongs to the selected council.");
        if (triggered.DefinitionId == TraditionProject.Key && (ProjectExpired(triggered) ||
            !automatic && !IsPlayerControlled(triggered.OrganizationId)))
            throw new InvalidOperationException("This project requires an open council decision in the selected group.");
        if (!_world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition))
            throw new InvalidDataException($"Event definition {triggered.DefinitionId.Value} is missing.");
        ValidateEventDefinition(definition);
        var choice = definition.Choices.SingleOrDefault(c => c.Id == choiceId)
            ?? throw new ArgumentException($"Choice '{choiceId}' is not available for event '{definition.Id.Value}'.", nameof(choiceId));
        foreach (var characterId in triggered.EligibleCharacters)
            GetCharacter(characterId);
        if (ChoiceUnavailableReason(triggered, choice, automatic) is { } reason)
            throw new InvalidOperationException(reason);

        ApplyMuseumCollaborationChoice(triggered, choice);
        if (StandHandover.Applies(triggered.DefinitionId)) RecordHandover(triggered,choice.Id);
        if (triggered.DefinitionId == GroupService.Key) RecordGroupService(triggered,choice.Id);
        if (triggered.DefinitionId == ArchiveCustody.Key && choice.Id == ArchiveCustody.Copy) BuyArchiveCopy(triggered);
        if (ProjectOption(triggered, choice) is { } project) BookTraditionProject(triggered, project);
        _world.TriggeredEvents[index] = triggered with { SelectedChoiceId = choice.Id, ResolvedOn = _world.CurrentDate };
        foreach (var effect in choice.Effects)
            ApplyEffect(triggered, effect);

        // A counterpart learns the answer to its own request, so the record names it; internal events are unchanged.
        var related = new List<Guid> { triggered.Id.Value, triggered.OrganizationId.Value, triggered.TriggeringHistoryId.Value };
        if (triggered.CounterpartOrganizationId is { } counterpartId)
            related.Add(counterpartId.Value);
        var history = StandHandover.Applies(triggered.DefinitionId) || triggered.DefinitionId == GroupService.Key || StandReturn.Applies(triggered.DefinitionId)
            || triggered.DefinitionId == TraditionProject.Key || triggered.DefinitionId == ArchiveCustody.Key
            ? AddRestrictedHistory("EventResolved",$"{definition.Title}: {choice.Label}.",[triggered.OrganizationId],related.ToArray())
            : AddHistory(_world.CurrentDate, "EventResolved", $"{definition.Title}: {choice.Label}.", related.ToArray());
        AddMemories(EventMemoryRecipients(triggered, choice, automatic), history, choice.Label, 3, true);
        // Inter-organization consequences reference the resolution record, so they are applied after it exists.
        foreach (var effect in choice.Effects)
            ApplyCounterpartEffect(triggered, effect, history);
    }

    private IEnumerable<CharacterId> EventMemoryRecipients(TriggeredEvent triggered, EventChoice choice, bool automatic)
    {
        var eligible = triggered.EligibleCharacters;
        if (!_participantDiaries || !automatic
            || (triggered.DefinitionId != DuesReviewDefinition && triggered.DefinitionId != FixtureReflectionDefinition)
            || choice.Effects.Any(effect => effect.Kind != EventEffectKind.RelationshipChange))
            return eligible;

        // The group keeps the full record. Personal diaries keep the leader, active career and the people affected by the choice.
        var leader = GetOrganization(triggered.OrganizationId).LeaderId;
        var career = _world.Career?.CharacterId;
        var affected = choice.Effects.Count > 0 ? eligible.Take(2) : Enumerable.Empty<CharacterId>();
        return affected.Concat(eligible.Where(id => id == leader || id == career));
    }

    private static bool CanLead(MembershipStatus status) =>
        status is MembershipStatus.RegularMember or MembershipStatus.ActiveMember
            or MembershipStatus.Organizer or MembershipStatus.Veteran;

    private static void ValidateEventDefinition(EventDefinition definition)
    {
        if ((definition.Trigger == EventTriggerKind.StandHandover || StandHandover.Applies(definition.Id)) && !StandHandover.Matches(definition))
            throw new InvalidDataException("Invalid handover terms.");
        if ((definition.Trigger == EventTriggerKind.GroupService || definition.Id == GroupService.Key) && !GroupService.Matches(definition))
            throw new InvalidDataException("Invalid service milestone terms.");
        if ((definition.Trigger == EventTriggerKind.StandReturn || StandReturn.Applies(definition.Id)) && !StandReturn.Matches(definition))
            throw new InvalidDataException("Invalid return invitation terms.");
        if ((definition.Trigger == EventTriggerKind.ArchiveCustody || definition.Id == ArchiveCustody.Key)
            && !ArchiveCustody.Matches(definition))
            throw new InvalidDataException("Invalid archive custody terms.");
        if ((definition.Trigger == EventTriggerKind.CommunityTradition || definition.Id == TraditionProject.Key)
            && !TraditionProject.Current.Matches(definition))
            throw new InvalidDataException("This tradition project is incompatible with its published definition.");
        if (string.IsNullOrWhiteSpace(definition.Id.Value) || string.IsNullOrWhiteSpace(definition.Title))
            throw new InvalidDataException("An event definition must have a stable ID and title.");
        if (!Enum.IsDefined(definition.Trigger) || !Enum.IsDefined(definition.Eligibility))
            throw new InvalidDataException($"Event definition '{definition.Id.Value}' has an unsupported trigger or eligibility rule.");
        if (definition.Choices.Count == 0
            || definition.Choices.Any(choice => string.IsNullOrWhiteSpace(choice.Id) || string.IsNullOrWhiteSpace(choice.Label))
            || definition.Choices.Select(choice => choice.Id).Distinct(StringComparer.Ordinal).Count() != definition.Choices.Count)
            throw new InvalidDataException($"Event definition '{definition.Id.Value}' must have choices with unique IDs and non-empty labels.");
        if (definition.Choices.SelectMany(choice => choice.Effects).Any(effect => !Enum.IsDefined(effect.Kind)))
            throw new InvalidDataException($"Event definition '{definition.Id.Value}' contains an unsupported consequence.");
    }

    private static bool CanTransition(MembershipStatus from, MembershipStatus to)
    {
        if (from == to) return false;
        return from switch
        {
            MembershipStatus.Candidate => to is MembershipStatus.RegularMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.NewMember => to is MembershipStatus.RegularMember or MembershipStatus.InactiveMember or MembershipStatus.FormerMember,
            MembershipStatus.RegularMember => to is MembershipStatus.ActiveMember or MembershipStatus.InactiveMember or MembershipStatus.FormerMember,
            MembershipStatus.ActiveMember => to is MembershipStatus.Organizer or MembershipStatus.Veteran or MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.Organizer => to is MembershipStatus.ActiveMember or MembershipStatus.Veteran or MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.Veteran => to is MembershipStatus.ActiveMember or MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.InactiveMember => to is MembershipStatus.RegularMember or MembershipStatus.ActiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            _ => false
        };
    }

    private void ValidateRecruitment(Organization organization, Character character)
    {
        if (RecruitmentBlockedReason(organization, character) is { } reason)
            throw new InvalidOperationException(reason);
    }

    private string? RecruitmentBlockedReason(Organization organization, Character character)
    {
        if (_world.PrimaryClub(character.Id) != organization.ClubId)
            return "The character does not support this organization's club.";
        if (_world.Organizations.Values.Any(other => other.Id != organization.Id && other.Members.TryGetValue(character.Id, out var status) && WorldState.IsCurrentMember(status)))
            return $"{character.Name} already belongs to another organization.";
        if (organization.Members.TryGetValue(character.Id, out var existing) && existing is not MembershipStatus.FormerMember and not MembershipStatus.ExpelledMember)
            return $"{character.Name} is already a member of {organization.Name}.";
        if (organization.Members.TryGetValue(character.Id, out var terminalStatus)
            && terminalStatus is MembershipStatus.FormerMember or MembershipStatus.ExpelledMember)
            return $"{character.Name} cannot rejoin {organization.Name} after {terminalStatus} status.";
        return null;
    }

    private void CheckLeadershipCrises(DateOnly date)
    {
        foreach (var listed in _world.Organizations.Values.OrderBy(o => o.Id.Value).ToList())
        {
            var organization = listed;
            if (_world.IsDissolved(organization.Id)) continue;
            // States that predate the vacancy rule (or were edited outside commands) may hold an ineligible leader.
            if (organization.LeaderId is { } heldBy && !IsEligibleLeader(organization, heldBy))
            {
                VacateLeadership(organization);
                organization = GetOrganization(organization.Id);
            }

            if (organization.LeaderId is not { } leaderId)
            {
                CheckLeadershipVacancy(date, organization);
                continue;
            }

            var leader = _world.Characters[leaderId];
            if (TryStepBackNpcLeader(organization, leader, date))
            {
                CheckLeadershipVacancy(date, GetOrganization(organization.Id));
                continue;
            }
            if (organization.LeadershipConfidence > LeadershipCrisisConfidence && leader.Age(date) < RetirementCrisisAge)
                continue;
            if (!organization.Members.Any(entry => WorldState.IsCurrentMember(entry.Value)))
                continue;
            if (!MayRaiseLeadershipCrisis(organization)) continue;

            var history = AddHistory(date, "LeadershipCrisisDetected",
                $"{organization.Name} faced a leadership confidence or retirement crisis.", organization.Id.Value, leaderId.Value);
            TriggerEvents(EventTriggerKind.LeadershipCrisis, history, organization.Id, repeatAfterResolution: _autonomousSuccession);
        }
    }

    /// <summary>
    /// A vacant office raises a leadership event only when someone can fill it and no leadership event is already pending.
    /// A vacancy can recur independently of confidence in the previous officeholder.
    /// </summary>
    private void CheckLeadershipVacancy(DateOnly date, Organization organization)
    {
        if (EventSuccessors(organization, organization.LeaderId).Count == 0) return;
        // An open leadership decision is already the pending process for filling the office.
        if (LeadershipQuestionPending(organization.Id)) return;

        var history = AddHistory(date, "LeadershipVacancyDetected",
            $"{organization.Name} has a vacant leadership office.", organization.Id.Value);
        TriggerEvents(EventTriggerKind.LeadershipCrisis, history, organization.Id, repeatAfterResolution: true);
    }

    private void TriggerEvents(
        EventTriggerKind trigger,
        HistoricalEvent source,
        OrganizationId? onlyOrganization = null,
        IReadOnlyCollection<ClubId>? onlyClubs = null,
        bool repeatAfterResolution = false)
    {
        foreach (var organization in _world.Organizations.Values
                     .Where(o => !_world.IsDissolved(o.Id))
                     .Where(o => onlyOrganization is null || o.Id == onlyOrganization)
                     .Where(o => onlyClubs is null || onlyClubs.Contains(o.ClubId))
                     .OrderBy(o => o.Id.Value))
        {
            foreach (var definition in _world.EventDefinitions.Values.Where(d => d.Trigger == trigger).OrderBy(d => d.Id.Value))
            {
                if (!definition.Repeatable && _world.TriggeredEvents.Any(e => e.OrganizationId == organization.Id && e.DefinitionId == definition.Id
                        && (!repeatAfterResolution || definition.Id != LeadershipCrisisDefinition || e.ResolvedOn is null)))
                    continue;
                if (_world.TriggeredEvents.Any(e => e.OrganizationId == organization.Id && e.DefinitionId == definition.Id && e.TriggeringHistoryId == source.Id))
                    continue;
                if (HasOutstandingRecurringPrompt(organization, definition))
                    continue;
                var eligible = EligibleCharacters(organization, definition.Eligibility);
                eligible = RoutineMeeting(organization, definition, source, eligible);
                if (eligible.Length == 0) continue;

                var instance = new TriggeredEvent(new TriggeredEventId(_world.NextDeterministicGuid()), definition.Id,
                    organization.Id, _world.CurrentDate, source.Id, eligible, null, null);
                _world.TriggeredEvents.Add(instance);
                AddHistory(_world.CurrentDate, "EventTriggered", $"{definition.Title} was triggered for {organization.Name}.",
                    instance.Id.Value, organization.Id.Value, source.Id.Value);
            }
        }
    }

    /// <summary>
    /// Bounded repeating agenda (opt-in via boundRecurringAgenda). Over a long live campaign the monthly dues review and
    /// the post-match reflection would otherwise pile up without limit for the player's organization. A new prompt of either kind
    /// is not raised while the same organization still has one of that kind awaiting a decision: the oldest item is kept as
    /// it is (never overwritten or closed), and the next eligible trigger raises a new one once it has been resolved.
    /// For NPC organizations only an item carried over from an earlier day counts, so prompts that NPCs resolve within the
    /// same day are never suppressed. Nothing is recorded when a prompt is held back, so no identifier is drawn.
    /// Items already pending in an older save stay as they are; new ones resume when all of them have been decided.
    /// Every other definition, and any simulator without the option (whether or not recurring seasons are on), is unaffected.
    /// </summary>
    private bool HasOutstandingRecurringPrompt(Organization organization, EventDefinition definition)
    {
        if (!_boundRecurringAgenda) return false;
        if (definition.Id != DuesReviewDefinition && definition.Id != FixtureReflectionDefinition) return false;
        var playerControlled = IsPlayerControlled(organization.Id);
        return _world.TriggeredEvents.Any(e => e.OrganizationId == organization.Id && e.DefinitionId == definition.Id
            && e.ResolvedOn is null && (playerControlled || e.TriggeredOn < _world.CurrentDate));
    }

    private CharacterId[] EligibleCharacters(Organization organization, EventEligibilityKind eligibility) =>
        organization.Members
            .Where(entry => eligibility switch
            {
                EventEligibilityKind.OrganizationMembers => WorldState.IsCurrentMember(entry.Value),
                EventEligibilityKind.ActiveMembers => entry.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran,
                EventEligibilityKind.OrganizersAndVeterans => entry.Value is MembershipStatus.Organizer or MembershipStatus.Veteran,
                EventEligibilityKind.CurrentLeader => entry.Key == organization.LeaderId,
                _ => false
            })
            .Select(entry => entry.Key)
            .OrderBy(id => id.Value)
            .ToArray();

    /// <summary>
    /// The selected organization is player-controlled; every other organization is resolved by deterministic NPC choices.
    /// </summary>
    public bool IsPlayerControlled(OrganizationId organizationId) => _world.SelectedOrganizationId == organizationId
        && _world.Career?.IsPersonalMode != true && !_world.IsDissolved(organizationId);

    /// <summary>
    /// Unresolved events awaiting the player's decision for the selected organization, oldest first.
    /// </summary>
    public IReadOnlyList<TriggeredEvent> PendingPlayerEvents() =>
        _world.SelectedOrganizationId is not { } organizationId || !IsPlayerControlled(organizationId)
            ? Array.Empty<TriggeredEvent>()
            : _world.TriggeredEvents
                .Where(e => e.ResolvedOn is null && e.OrganizationId == organizationId)
                .OrderBy(e => e.TriggeredOn)
                .ThenBy(e => e.Id.Value)
                .ToList();

    private void ResolvePendingEventsForNpcs()
    {
        var pendingIndices = _world.TriggeredEvents
            .Select((item, index) => (Item: item, Index: index))
            .Where(entry => entry.Item.ResolvedOn is null &&
                (StandHandover.Applies(entry.Item.DefinitionId) ? HandoverExpired(entry.Item) :
                entry.Item.DefinitionId == GroupService.Key ? ServiceExpired(entry.Item) :
                    !IsPlayerControlled(entry.Item.OrganizationId) || ProjectExpired(entry.Item) || ArchiveExpired(entry.Item) || StandExpired(entry.Item)))
            .OrderBy(entry => entry.Item.Id.Value)
            .Select(entry => entry.Index)
            .ToArray();
        foreach (var index in pendingIndices)
        {
            // An earlier appointment in this pass can supersede another pending vacancy.
            var pending = _world.TriggeredEvents[index];
            if (pending.ResolvedOn is not null) continue;
            if (StandHandover.Applies(pending.DefinitionId) || StandExpired(pending) || pending.DefinitionId == GroupService.Key)
            {
                _world.TriggeredEvents[index] = pending with { ResolvedOn = _world.CurrentDate };
                AddRestrictedHistory("EventSuperseded",$"{_world.EventDefinitions[pending.DefinitionId].Title}: The invitation expired.",
                    [pending.OrganizationId],pending.Id.Value,pending.OrganizationId.Value,pending.TriggeringHistoryId.Value);
                continue;
            }
            if (ArchiveExpired(pending))
            {
                _world.TriggeredEvents[index] = pending with { ResolvedOn = _world.CurrentDate };
                AddRestrictedHistory("EventSuperseded",$"{ArchiveCustody.Title}: The invitation expired.",
                    [pending.OrganizationId],pending.Id.Value,pending.OrganizationId.Value,pending.TriggeringHistoryId.Value);
                continue;
            }
            if (ProjectExpired(pending))
            {
                CloseProjectWindow(index,pending);
                continue;
            }

            var definition = _world.EventDefinitions[pending.DefinitionId];
            if (_autonomousSuccession && definition.Id == LeadershipCrisisDefinition
                && OpenLeadershipDecision(pending.OrganizationId) is not null) continue;
            var available = definition.Choices.Where(choice => ChoiceUnavailableReason(pending, choice) is null).ToList();
            if (available.Count == 0) continue; // stays pending until a choice becomes viable (e.g. a member becomes eligible)
            var preferredChoice = definition.Id == LeadershipCrisisDefinition
                ? NpcLeadershipChoice(GetOrganization(pending.OrganizationId), available)
                : StandReturn.Applies(pending.DefinitionId) ? NpcStandChoice(pending,available)
                : pending.DefinitionId == ArchiveCustody.Key ? NpcArchiveChoice(pending,available)
                : pending.DefinitionId == TraditionProject.Key ? NpcProjectChoice(pending,available)
                : NpcRoutineChoice(pending, available);
            ResolveEvent(pending.Id, preferredChoice.Id, automatic: true);
        }
    }

    private void ApplyEffect(TriggeredEvent triggered, EventEffect effect)
    {
        var organization = GetOrganization(triggered.OrganizationId);
        switch (effect.Kind)
        {
            case EventEffectKind.RelationshipChange:
                if (triggered.EligibleCharacters.Count < 2) break;
                var reverse = RoutineReverse(triggered, effect);
                var source = triggered.EligibleCharacters[reverse ? 1 : 0];
                var target = triggered.EligibleCharacters[reverse ? 0 : 1];
                var index = _world.Relationships.FindIndex(r => r.From == source && r.To == target);
                var current = index < 0
                    ? new Relationship(source, target, 0, 0, false)
                    : _world.Relationships[index];
                var changed = current.WithDelta(effect.TrustDelta, effect.AffinityDelta);
                if (index < 0)
                    _world.Relationships.Add(changed);
                else
                    _world.Relationships[index] = changed;
                break;
            case EventEffectKind.LeadershipConfidence:
                _world.Organizations[organization.Id] = organization with
                {
                    LeadershipConfidence = (int)Math.Clamp((long)organization.LeadershipConfidence + effect.ConfidenceDelta, 0L, 100L)
                };
                break;
            case EventEffectKind.OrganizationFinance:
                ApplyEventFinance(organization, effect.FinancialDelta);
                break;
            case EventEffectKind.LeadershipSuccession:
                // Availability was checked before any mutation, so an eligible candidate exists.
                if(!ContestRetirement(organization,triggered))
                    AppointLeader(organization, EventSuccessors(organization, organization.LeaderId)[0]);
                break;
            case EventEffectKind.CounterpartRelationship or EventEffectKind.AdvanceFunds:
                break; // applied by ApplyCounterpartEffect once the resolution record exists
            default:
                throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "Unsupported event effect.");
        }
    }

    private void ApplyEventFinance(Organization organization, decimal delta)
    {
        if (delta == 0) return;
        if (organization.Cash + delta < 0) throw new InvalidOperationException("An event consequence cannot overdraw organization funds.");
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash + delta };
        _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, delta,
            delta > 0 ? "Event" : organization.Id.Value.ToString(),
            delta > 0 ? organization.Id.Value.ToString() : "Event consequence", "Simulation event"));
    }

    private static int LeadershipRank(MembershipStatus status) => status switch
    {
        MembershipStatus.Organizer => 3,
        MembershipStatus.Veteran => 2,
        MembershipStatus.ActiveMember => 1,
        _ => 0
    };

    private void RegisterPilotEventDefinitions()
    {
        AddDefinition(new EventDefinition(new EventDefinitionId("fixture-reflection"), "A fixture brings members together",
            EventTriggerKind.FixtureResolved, EventEligibilityKind.ActiveMembers,
            new[]
            {
                new EventChoice("share-support", "Share the experience", new[] { new EventEffect(EventEffectKind.RelationshipChange, 5, 2) }),
                new EventChoice("keep-distance", "Keep to familiar circles", Array.Empty<EventEffect>())
            }, Repeatable: true));
        AddDefinition(new EventDefinition(new EventDefinitionId("dues-review"), "Members discuss the monthly contribution",
            EventTriggerKind.MembershipIncome, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("keep-transparent", "Keep the contribution transparent",
                    new[] { new EventEffect(EventEffectKind.RelationshipChange, 2, 1) }),
                new EventChoice("record-only", "Record the payment and move on", Array.Empty<EventEffect>())
            }, Repeatable: true));
        AddDefinition(new EventDefinition(new EventDefinitionId("leadership-crisis"), "The organization considers its leadership",
            EventTriggerKind.LeadershipCrisis, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("renew-confidence", "Renew confidence",
                    new[] { new EventEffect(EventEffectKind.LeadershipConfidence, ConfidenceDelta: 40) }),
                new EventChoice("elect-successor", "Choose a successor",
                    new[] { new EventEffect(EventEffectKind.LeadershipSuccession) })
            }));
        AddDefinition(RelationshipIcebergPolicy.AdvanceRequestDefinition());
    }

    private void AddDefinition(EventDefinition definition)
    {
        if (!_world.EventDefinitions.ContainsKey(definition.Id))
            _world.EventDefinitions.Add(definition.Id, definition);
    }

    // Only the generic, non-participant echo of a result is batched. Settlement,
    // passport stamps, individual duties, disputes and actual witnesses always run.
    private void ShareRoutineResult(ClubId club, HistoricalEvent history, HashSet<ClubId>? reported)
    {
        if (reported != null && !reported.Add(club) && _world.IsBackgroundClub(club)) return;
        RememberForClubOrganizations(club,history,"A fixture was played.");
    }

    private void RememberForClubOrganizations(ClubId clubId, HistoricalEvent history, string summary)
    {
        foreach (var organization in _world.Organizations.Values.Where(o => o.ClubId == clubId))
            RememberForOrganization(organization, history, summary);
    }

    private void RememberForOrganization(Organization organization, HistoricalEvent history, string summary)
    {
        var characters = organization.Members
            .Where(entry => WorldState.IsCurrentMember(entry.Value))
            .Select(entry => entry.Key);
        AddMemories(characters, history, summary, 2, true);
    }

    private HistoricalEvent RecordOrganizationEvent(
        Organization organization,
        string type,
        string description,
        IReadOnlyCollection<Guid> relatedIds,
        IEnumerable<CharacterId>? additionalCharacters = null)
    {
        var history = AddHistory(_world.CurrentDate, type, description, relatedIds.ToArray());
        var characters = organization.Members
            .Where(entry => WorldState.IsCurrentMember(entry.Value))
            .Select(entry => entry.Key)
            .Concat(additionalCharacters ?? Array.Empty<CharacterId>())
            .Distinct();
        AddMemories(characters, history, description, 3, true);
        return history;
    }

    private HistoricalEvent AddHistory(DateOnly date, string type, string description, params Guid[] relatedIds)
    {
        var history = new HistoricalEvent(new EventId(_world.NextDeterministicGuid()), date, type, description, relatedIds)
        {
            Provenance = DataProvenance.Simulated
        };
        _world.History.Add(history);
        return history;
    }

    private void AddMemories(IEnumerable<CharacterId> characters, HistoricalEvent history, string summary, int significance, bool known)
    {
        foreach (var characterId in characters.Distinct().OrderBy(id => id.Value))
            AddMemory(characterId, history, summary, significance, known);
    }

    private void AddMemory(CharacterId characterId, HistoricalEvent history, string summary, int significance, bool known)
    {
        _world.Memories.Add(new PersonalMemory(new MemoryId(_world.NextDeterministicGuid()), characterId,
            history.Date, history.Id, summary, Math.Clamp(significance, 1, 5), known));
    }

    private Fixture ResolveFixture(Fixture fixture)
    {
        var seedBytes = SHA256.HashData(BitConverter.GetBytes(_world.RandomSeed).Concat(fixture.Id.Value.ToByteArray()).ToArray());
        var random = new Random(BitConverter.ToInt32(seedBytes, 0));
        return fixture with { Result = (random.Next(0, 5), random.Next(0, 5)) };
    }

    private Organization GetOrganization(OrganizationId organizationId) =>
        _world.Organizations.TryGetValue(organizationId, out var organization)
            ? organization
            : throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");

    private Character GetCharacter(CharacterId characterId) =>
        _world.Characters.TryGetValue(characterId, out var character)
            ? character
            : throw new KeyNotFoundException($"Character {characterId.Value} does not exist.");

    private string ClubName(ClubId id) => _world.Clubs.TryGetValue(id, out var club) ? club.Name : id.Value.ToString();
}
