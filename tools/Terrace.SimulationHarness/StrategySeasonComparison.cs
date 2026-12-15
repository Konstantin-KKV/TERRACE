using System.Globalization;
using System.Text;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>
/// B-006 one-season strategy playtest. Every run starts from a fresh eight-club two-division campaign
/// (<see cref="CampaignFactory.CreateTwoDivisionCampaign(int)"/>) built from the same seed, selects one group the way the native
/// client does (<see cref="WorldState.SelectOrganization"/>), and advances the live pilot rules
/// (<see cref="CampaignSimulator.ForLivePilot"/>) one day at a time to the final round of the founding season.
/// The selected group acts only through <see cref="CampaignSimulator.Execute"/> after the simulator's own preview and
/// unavailable-reason queries. Nothing is priced, granted or edited outside those commands. A rejected command is listed in
/// the report and fails the diagnostic. The report is deterministic and formatted with the invariant culture.
/// </summary>
public static partial class StrategySeasonComparison
{
    public const string Flag = "--strategy-season";
    public const string MultiSeasonFlag = "--strategy-years";

    public static IReadOnlyList<int> Seeds { get; } = new[] { 2026, 99 };

    // The player-facing hint in the candidacy view for a member who is known to think well of the candidate.
    private const string LikelyToVouch = "likely to vouch";

    public sealed record Outcome(string Report, int RejectedCommands, IReadOnlyList<string> ConsistencyProblems)
    {
        public bool Passed => RejectedCommands == 0 && ConsistencyProblems.Count == 0;
    }

    private enum Strategy { Baseline, HomeHospitality, AwayInternational, CommunityCulture, Headquarters }

    private sealed record StrategyPlan(Strategy Kind, string Id, string Description);

    private static readonly IReadOnlyList<StrategyPlan> Plans = new[]
    {
        new StrategyPlan(Strategy.Baseline, "baseline",
            "control run with no discretionary command. The agenda is answered as in the other strategies."),
        new StrategyPlan(Strategy.HomeHospitality, "home-hospitality",
            "home preparation for every home fixture and an open meeting with the visiting club's supporter groups before each home league "
            + "fixture. Hosts one international exchange, choosing the partner with the highest projected trust. No away travel, culture or recruitment spending."),
        new StrategyPlan(Strategy.AwayInternational, "away-international",
            "travel to every away fixture. Makes one visit abroad, choosing the partner with the highest projected trust, and books cross-border "
            + "travel on the day it is arranged. No home preparation, culture or recruitment spending."),
        new StrategyPlan(Strategy.CommunityCulture, "community-culture",
            "nominates every prospect and admits them by recommendation or the trial-match route. Holds a members' fundraiser for community events, "
            + "a culture evening and a charity drive between league rounds, and a choreography for each home league fixture. "
            + "The choreography is joint when a stand partner accepts. No matchday plans.")
    };

    private static readonly StrategyPlan PremisesPlan = new(Strategy.Headquarters, "headquarters",
        "balances the rented room, its fit-out, cultural evenings and one fanzine per season against cash reserved for rent.");

    public static Outcome Run(string campaign, int years = 1)
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        // The simulator formats its own reasons and amounts with the current culture; the report must not depend on the machine.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        try
        {
            return campaign switch
            {
                "--northern-circuit" => RunInvariant("the Northern Circuit", NorthernCircuitCampaign.Create, years),
                "--veyland" => RunInvariant("the two domestic divisions and Veyland", VeylandCampaign.Create, years),
                _ => RunInvariant("the two domestic divisions", CampaignFactory.CreateTwoDivisionCampaign, years)
            };
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    private static Outcome RunInvariant(string format, Func<int, WorldState> createCampaign, int years)
    {
        var report = new Report();
        var problems = new List<string>();
        var summaries = new List<Summary>();
        var rejected = 0;
        var plans = years == 1 ? Plans : Plans.Append(PremisesPlan).ToList();

        report.Line($"TERRACE strategy season comparison ({Flag}): {format}; seeds {string.Join(" and ", Seeds)}");
        report.Line($"Scope: each run applies the live pilot rules (CampaignSimulator.ForLivePilot) and advances daily. Seasons compared: {years}. One group is selected and the other groups remain autonomous.");
        report.Line($"Commands: only CampaignSimulator.Execute, after the simulator's own preview and unavailable-reason queries. Rejected commands are listed and fail the diagnostic.");
        report.Line($"Shared rules: discretionary spending keeps one month of the group's current dues in reserve, as autonomous matchday planning does. Each pending agenda prompt takes the first available choice in definition order, as autonomous groups do. Matchday options carry the most eligible members, then cost least.");
        report.Line($"Catalog prices, capacities and trust values are unmodified.");
        report.Line($"Strategies:");
        foreach (var plan in plans)
            report.Line($"  {plan.Id}: {plan.Description}");

        foreach (var seed in Seeds)
        {
            var probe = createCampaign(seed);
            var initial = Fingerprint(probe);
            var primary = probe.SelectedOrganizationId ?? throw new InvalidOperationException("The expanded campaign selects no group.");
            var primaryCash = probe.Organizations[primary].Cash;
            var lower = probe.Organizations.Values
                .Where(organization => organization.Id != primary && organization.Cash < primaryCash)
                .OrderBy(organization => organization.Cash).ThenBy(organization => organization.Id.Value)
                .Select(organization => organization.Id)
                .First();

            report.Line($"");
            report.Line($"== Seed {seed} ==");
            report.Line($"Initial world: {initial}");
            report.Line($"Groups: primary {probe.Organizations[primary].Name}, selected by the campaign. Lower-cash {probe.Organizations[lower].Name}, lowest opening ordinary cash ({Money(probe.Organizations[lower].Cash)} against {Money(primaryCash)}).");

            var seedRuns = new List<Playtest>();
            foreach (var group in new[] { primary, lower })
            {
                var runs = plans.Select(plan => Play(seed, group, plan.Kind, createCampaign, years)).ToList();
                seedRuns.AddRange(runs);
                foreach (var run in runs.Where(item => item.InitialFingerprint != initial))
                    problems.Add(Inv($"seed {seed} {Id(run.Strategy)} {run.Organization.Name}: initial world differs ({run.InitialFingerprint})"));
                WriteGroup(report, runs, summaries, problems);
                rejected += runs.Sum(item => item.Rejected.Count);
            }

            var scorelineVariants = seedRuns.Select(Scorelines).Distinct(StringComparer.Ordinal).Count();
            report.Line($"");
            report.Line($"League scorelines across all {seedRuns.Count} runs of seed {seed}: {(scorelineVariants == 1 ? "identical" : "DIFFERENT")}; initial worlds {(seedRuns.All(item => item.InitialFingerprint == initial) ? "identical" : "DIFFERENT")}");
            if (scorelineVariants != 1)
                problems.Add(Inv($"seed {seed}: league scorelines differ between strategies ({scorelineVariants} variants)"));
        }

        WriteSeedComparison(report, summaries);
        report.Line($"");
        report.Line($"Result: {rejected} rejected command(s); {problems.Count} consistency problem(s).");
        foreach (var problem in problems)
            report.Line($"  PROBLEM {problem}");
        return new Outcome(report.ToString(), rejected, problems);
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // One run
    // ------------------------------------------------------------------------------------------------------------------------

    private static Playtest Play(int seed, OrganizationId group, Strategy strategy, Func<int, WorldState> createCampaign, int years)
    {
        var world = createCampaign(seed);
        var fingerprint = Fingerprint(world);
        world.SelectOrganization(group);
        var simulator = CampaignSimulator.ForLivePilot(world);
        var end = years == 1 ? world.Seasons.Max(season => simulator.SeasonStatus(season.Id).FinalRoundDate)
            : world.CurrentDate.AddYears(years).AddDays(-1);
        var run = new Playtest(strategy, world, simulator, group, end, fingerprint);
        while (world.CurrentDate < end)
        {
            AnswerAgenda(run);
            Act(run);
            run.TrackCash();
            simulator.AdvanceTo(world.CurrentDate.AddDays(1));
            run.TrackCash();
            if (years > 1 && world.CurrentDate == run.Start.AddYears(1))
            {
                run.Reopen();
                world = run.World;
                simulator = run.Simulator;
            }
        }

        AnswerAgenda(run);
        run.TrackCash();
        return run;
    }

    private static void Act(Playtest run)
    {
        var today = run.World.CurrentDate;
        var tomorrow = today.AddDays(1);
        var openingDay = today.Month == run.Start.Month && today.Day == run.Start.Day;
        switch (run.Strategy)
        {
            case Strategy.Baseline:
                return;
            case Strategy.HomeHospitality:
                if (openingDay) ArrangeExchange(run, InternationalProgramKind.HostExchange);
                foreach (var fixture in FixturesOn(run, tomorrow))
                {
                    if (run.Simulator.MatchdayVenueFor(run.Group, fixture.Id) == MatchdayVenue.Home)
                    {
                        BookMatchday(run, fixture);
                        if (fixture.Kind == FootballFixtureKind.Club) HostVisitingSupporters(run, fixture);
                    }
                    else
                        ForgoMatchday(run, fixture, "away travel is outside this strategy");
                }
                return;
            case Strategy.AwayInternational:
                if (openingDay) ArrangeExchange(run, InternationalProgramKind.VisitAbroad);
                foreach (var fixture in FixturesOn(run, tomorrow))
                {
                    if (run.Simulator.MatchdayVenueFor(run.Group, fixture.Id) == MatchdayVenue.Away) BookMatchday(run, fixture);
                    else ForgoMatchday(run, fixture, "home preparation is outside this strategy");
                }
                return;
            case Strategy.CommunityCulture:
                if (openingDay) NominateProspects(run);
                AdvanceCandidacies(run);
                if (IsPlanningDay(run))
                {
                    HoldFundraiser(run);
                    ScheduleCommunityEvent(run, CommunityEventKind.Culture);
                    ScheduleCommunityEvent(run, CommunityEventKind.Charity);
                }
                foreach (var fixture in FixturesOn(run, today.AddDays(ChoreographyCatalog.PartnerNoticeDays)))
                    if (fixture.Kind == FootballFixtureKind.Club && run.Simulator.MatchdayVenueFor(run.Group, fixture.Id) == MatchdayVenue.Home)
                        PrepareChoreography(run, fixture);
                foreach (var fixture in FixturesOn(run, tomorrow))
                {
                    ForgoMatchday(run, fixture, "this strategy buys no matchday plans");
                    if (run.Simulator.MatchdayVenueFor(run.Group, fixture.Id) == MatchdayVenue.Home) NoteChant(run, fixture);
                }
                return;
            case Strategy.Headquarters:
                if (openingDay)
                    PlanHeadquartersSeason(run);
                var premises = run.Simulator.PreviewHeadquarters(run.Group);
                if (premises.RentedSince is not null && premises.CanReturn && premises.Cash < 2 * premises.WeeklyRent)
                {
                    run.Simulator.ReturnToInformalPremises(run.Group);
                    run.Actions.Add(run.Dated("returned the room and recovered the deposit before arrears"));
                }
                else if (IsPlanningDay(run) && premises.RentedSince is not null)
                    ScheduleCommunityEvent(run, CommunityEventKind.Culture);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(run), run.Strategy, "Unknown strategy.");
        }
    }

    private static void PlanHeadquartersSeason(Playtest run)
    {
        var offer = run.Simulator.PreviewHeadquarters(run.Group);
        if (offer.CanRent && run.Spendable >= offer.CostToRent + 4 * offer.WeeklyRent)
        {
            var rented = run.Simulator.RentHeadquartersRoom(run.Group);
            run.Actions.Add(run.Dated($"rented {rented.Decision.Place}"));
        }
        else if (offer.RentedSince is null)
        {
            run.HeldBack.Add(run.Dated("kept the informal meeting place to protect ordinary cash"));
        }

        if (run.World.HeadquartersTenancyOn(run.Group, run.World.CurrentDate) is null) return;
        var work = run.Simulator.PreviewHeadquartersFitOut(run.Group);
        if (work.CanFitOut && run.Spendable >= work.Cost + 4 * offer.WeeklyRent)
        {
            run.Simulator.FitOutHeadquartersRoom(run.Group);
            run.Actions.Add(run.Dated("paid for the room fit-out"));
        }
        const string title = "Season notebook";
        const string text = "The group recorded its meeting place and plans for the next season.";
        var copies = FanzineCatalog.CopyChoices.Min();
        var quote = run.Simulator.QuoteFanzine(run.Group, title, text, copies);
        if (quote.UnavailableReason is null && run.Spendable >= quote.Cost)
        {
            run.Simulator.PublishFanzine(run.Group, title, text, copies);
            run.Actions.Add(run.Dated("published a season notebook"));
        }
    }

    /// <summary>Runs one command. A rejection is recorded and counted; it is never retried or hidden.</summary>
    private static bool Execute(Playtest run, CampaignCommand command, Func<string>? describe)
    {
        try
        {
            run.Simulator.Execute(command);
        }
        catch (InvalidOperationException exception)
        {
            run.Rejected.Add(run.Dated(Inv($"{command.GetType().Name} rejected: {exception.Message}")));
            return false;
        }

        if (describe is not null) run.Actions.Add(run.Dated(describe()));
        return true;
    }

    private static void AnswerAgenda(Playtest run, string? service = null)
    {
        foreach (var pending in run.Simulator.PendingPlayerEvents())
        {
            if (run.World.TriggeredEvents.Single(item => item.Id == pending.Id).ResolvedOn is not null) continue;
            var definition = run.World.EventDefinitions[pending.DefinitionId];
            var choice = definition.Choices.FirstOrDefault(option => run.Simulator.ChoiceUnavailableReason(pending.Id, option.Id) is null);
            if (service != null && pending.DefinitionId == GroupService.Key)
            {
                var response = service == "teach" && run.Simulator.ChoiceUnavailableReason(pending.Id, GroupService.Teach) == null
                    ? GroupService.Teach : GroupService.Decline;
                choice = definition.Choices.Single(c => c.Id == response);
            }
            if (choice is null)
            {
                if (run.Notes.Add(Inv($"agenda:{pending.Id.Value}")))
                    run.Unavailable.Add(run.Dated(Inv($"agenda prompt '{definition.Title}' has no available choice and stays pending")));
                continue;
            }

            if (!Execute(run, new ResolveEventCommand(pending.Id, choice.Id), null)) continue;
            var key = Inv($"{pending.DefinitionId.Value} -> {choice.Id}");
            run.Agenda[key] = run.Agenda.TryGetValue(key, out var count) ? count + 1 : 1;
        }
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Matchday, exchange and hospitality decisions
    // ------------------------------------------------------------------------------------------------------------------------

    private static void BookMatchday(Playtest run, Fixture fixture)
    {
        if (run.Simulator.MatchdayPlanFor(run.Group, fixture.Id) is not null) return;
        var label = Label(run, fixture);
        var previews = run.Simulator.PreviewMatchdayOptions(run.Group, fixture.Id);
        var spendable = run.Spendable;
        var open = previews.Where(preview => preview.UnavailableReason is null).ToList();
        var choice = open
            .Where(preview => preview.Option.Cost <= spendable && preview.ProjectedAttendance > 0)
            .OrderByDescending(preview => preview.ProjectedAttendance)
            .ThenBy(preview => preview.Option.Cost)
            .ThenBy(preview => preview.Option.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        if (choice is null)
        {
            var target = open.Any(preview => preview.ProjectedAttendance > 0) ? run.HeldBack : run.Unavailable;
            target.Add(run.Dated(Inv($"matchday plan for {label}: {MatchdayReasons(previews, spendable)}")));
            return;
        }

        if (!Execute(run, new ConfirmMatchdayPlanCommand(run.Group, fixture.Id, choice.Option.Id),
                () => Inv($"booked {choice.Option.Label} for {label}: {Money(choice.Option.Cost)}{Capacity(choice.Option.Capacity)}; projected {choice.ProjectedAttendance} of {choice.EligibleRoster} members")))
            return;
        run.BookedAttendance[run.Simulator.MatchdayPlanFor(run.Group, fixture.Id)!.Id] = choice.ProjectedAttendance;
        foreach (var other in open.Where(preview => !ReferenceEquals(preview, choice)))
            run.Forgone.Add(run.Dated(Inv($"not chosen for {label}: {other.Option.Label} {Money(other.Option.Cost)} for {other.ProjectedAttendance} of {other.EligibleRoster} members")));
    }

    private static void ForgoMatchday(Playtest run, Fixture fixture, string why)
    {
        var previews = run.Simulator.PreviewMatchdayOptions(run.Group, fixture.Id);
        var best = previews.Where(preview => preview.UnavailableReason is null)
            .OrderByDescending(preview => preview.ProjectedAttendance)
            .ThenBy(preview => preview.Option.Cost)
            .ThenBy(preview => preview.Option.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        run.Forgone.Add(run.Dated(best is null
            ? Inv($"no plan for {Label(run, fixture)} ({why}); no option was open: {MatchdayReasons(previews, run.Spendable)}")
            : Inv($"no plan for {Label(run, fixture)} ({why}); forgone {best.Option.Label} {Money(best.Option.Cost)} for {best.ProjectedAttendance} of {best.EligibleRoster} members")));
    }

    private static string MatchdayReasons(IReadOnlyList<MatchdayPlanPreview> previews, decimal spendable) =>
        previews.Count == 0
            ? "no option serves this fixture"
            : string.Join("; ", previews.Select(preview => Inv($"{preview.Option.Label} {Money(preview.Option.Cost)}: {preview.UnavailableReason ?? (preview.ProjectedAttendance == 0 ? "no eligible member could attend" : Inv($"above the {Money(spendable)} spendable over the reserve"))}")));

    private static void HostVisitingSupporters(Playtest run, Fixture fixture)
    {
        var label = Label(run, fixture);
        var visitors = run.World.Organizations.Values
            .Where(organization => organization.Id != run.Group && organization.ClubId == fixture.AwayClubId)
            .OrderBy(organization => organization.Id.Value)
            .Select(organization => organization.Id)
            .ToList();
        if (visitors.Count == 0)
        {
            run.Unavailable.Add(run.Dated(Inv($"open meeting before {label}: no supporter group of {ClubName(run.World, fixture.AwayClubId)} exists in this campaign")));
            return;
        }

        foreach (var subjectId in visitors)
        {
            var subject = OrganizationName(run.World, subjectId);
            if (run.Simulator.MeetingUnavailableReason(run.Group, subjectId) is { } reason)
                run.Unavailable.Add(run.Dated(Inv($"open meeting with {subject} before {label}: {reason}")));
            else if (RelationshipIcebergPolicy.MeetingCost > run.Spendable)
                run.HeldBack.Add(run.Dated(Inv($"open meeting with {subject} before {label}: {Money(RelationshipIcebergPolicy.MeetingCost)} is above the {Money(run.Spendable)} spendable over the reserve")));
            else
                Execute(run, new HoldOpenMeetingCommand(run.Group, subjectId),
                    () => Inv($"hosted {subject} at an open meeting before {label}: {Money(RelationshipIcebergPolicy.MeetingCost)}"));
        }
    }

    private static void ArrangeExchange(Playtest run, InternationalProgramKind kind)
    {
        var attendance = run.Simulator.LowestExchangeAttendanceQuote(run.Group, kind);
        var spendable = run.Spendable;
        var options = run.Simulator.InternationalExchangePartners(run.Group)
            .Select(partner => (Partner: partner, Preview: run.Simulator.PreviewInternationalProgram(run.Group, kind, partner.Id)))
            .ToList();
        if (options.Count == 0)
        {
            run.Unavailable.Add(run.Dated(Inv($"{kind}: no exchange partner is offered to this group")));
            return;
        }

        var ranked = options
            .Where(option => option.Preview.UnavailableReason is null && option.Preview.Date <= run.End
                && option.Preview.Cost + attendance <= spendable)
            .OrderByDescending(option => option.Preview.ExpectedTrustGain + option.Preview.ExpectedPartnerTrustGain)
            .ThenBy(option => option.Preview.Cost)
            .ThenBy(option => option.Partner.Id.Value)
            .ToList();
        foreach (var (partner, preview) in options)
        {
            var terms = Inv($"{preview.Label} on {Day(preview.Date)}: {Money(preview.Cost)} plus at least {Money(attendance)} for attendance; projected trust +{preview.ExpectedTrustGain} toward {partner.Name}, +{preview.ExpectedPartnerTrustGain} back");
            if (preview.UnavailableReason is { } reason)
                run.Unavailable.Add(run.Dated(Inv($"{terms}: {reason}")));
            else if (preview.Date > run.End)
                run.Unavailable.Add(run.Dated(Inv($"{terms}: falls after the season horizon {Day(run.End)}")));
            else if (preview.Cost + attendance > spendable)
                run.HeldBack.Add(run.Dated(Inv($"{terms}: above the {Money(spendable)} spendable over the reserve")));
            else if (ranked.Count > 0 && ranked[0].Partner.Id != partner.Id)
                run.Forgone.Add(run.Dated(Inv($"not chosen: {terms}")));
        }

        if (ranked.Count == 0) return;
        var (chosen, chosenPreview) = ranked[0];
        if (!Execute(run, new ArrangeInternationalProgramCommand(run.Group, kind, chosen.Id),
                () => Inv($"arranged {chosenPreview.Label} for {Day(chosenPreview.Date)}: {Money(chosenPreview.Cost)}; projected trust +{chosenPreview.ExpectedTrustGain} toward {chosen.Name}, +{chosenPreview.ExpectedPartnerTrustGain} back")))
            return;

        var program = run.Simulator.InternationalProgramsOf(run.Group).Last(item => item.OrganizerId == run.Group && item.Kind == kind);
        run.ExpectedTrust[program.Id] = (chosenPreview.ExpectedTrustGain, chosenPreview.ExpectedPartnerTrustGain);
        // Arranging and attending are separate payments; without a plan nobody attends and no trust is earned.
        BookMatchday(run, run.World.Fixtures.Single(fixture => fixture.Id == program.FixtureId));
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Community, culture and member decisions
    // ------------------------------------------------------------------------------------------------------------------------

    private static bool IsPlanningDay(Playtest run)
    {
        var today = run.World.CurrentDate;
        if (today == run.Start) return true;
        var club = run.Organization.ClubId;
        var yesterday = today.AddDays(-1);
        return run.World.Fixtures.Any(fixture => fixture.Date == yesterday && fixture.Kind == FootballFixtureKind.Club
            && fixture.Result is not null && (fixture.HomeClubId == club || fixture.AwayClubId == club));
    }

    private static void NominateProspects(Playtest run, int limit = int.MaxValue)
    {
        var prospects = run.Simulator.RecruitmentProspects(run.Group);
        if (prospects.Count == 0)
        {
            run.Unavailable.Add(run.Dated(Inv($"recruitment: the campaign has no unaffiliated {run.Club} supporter to nominate")));
            return;
        }

        foreach (var prospect in prospects.Take(limit))
        {
            if (run.Simulator.NominationUnavailableReason(run.Group, prospect.Id) is { } reason)
                run.Unavailable.Add(run.Dated(Inv($"nomination of {prospect.Name}: {reason}")));
            else
                Execute(run, new NominateCandidateCommand(run.Group, prospect.Id), () => Inv($"nominated {prospect.Name} for membership"));
        }
    }

    private static void AdvanceCandidacies(Playtest run)
    {
        foreach (var candidate in run.Simulator.PendingCandidates(run.Group))
        {
            if (TryAdmit(run, candidate)) continue;
            if (run.Simulator.OpenCandidacy(run.Group, candidate.Id) is not { } candidacy || candidacy.Recommendation is not null) continue;

            var view = run.Simulator.ViewCandidacy(run.Group, candidate.Id);
            var likely = view.Recommenders
                .Where(option => option.UnavailableReason is null && option.KnownTie.Contains(LikelyToVouch, StringComparison.Ordinal))
                .ToList();
            if (likely.Count == 0)
            {
                if (run.Notes.Add(Inv($"wait:{candidate.Id.Value}")))
                {
                    var trial = view.Routes.FirstOrDefault(route => route.Route == AdmissionRoute.TrialMatchday)?.Status ?? "no trial-match route shown";
                    run.Unavailable.Add(run.Dated(Inv($"recommendation for {candidate.Name}: no member is shown as likely to vouch. {trial}")));
                }
                continue;
            }

            foreach (var recommender in likely)
            {
                if (!Execute(run, new SeekRecommendationCommand(run.Group, candidate.Id, recommender.MemberId), null)) continue;
                var vouched = run.Simulator.OpenCandidacy(run.Group, candidate.Id)?.Recommendation is not null;
                run.Actions.Add(run.Dated(vouched
                    ? Inv($"{recommender.Name} vouched for {candidate.Name}")
                    : Inv($"{recommender.Name} was asked and declined to vouch for {candidate.Name}")));
                if (!vouched) continue;
                TryAdmit(run, candidate);
                break;
            }
        }
    }

    private static bool TryAdmit(Playtest run, Character candidate)
    {
        if (run.Simulator.AdmissionUnavailableReason(run.Group, candidate.Id) is not null) return false;
        return Execute(run, new AdmitCandidateCommand(run.Group, candidate.Id), () =>
        {
            var bid = run.World.MembershipCandidacies.Last(item => item.OrganizationId == run.Group && item.CharacterId == candidate.Id);
            return Inv($"admitted {candidate.Name} by {RouteName(bid.AdmittedBy)}");
        });
    }

    private static void HoldFundraiser(Playtest run)
    {
        const string purpose = CommunityEventCatalog.FundingPurpose;
        if (run.Simulator.FundraiserUnavailableReason(run.Group, purpose) is { } reason)
        {
            run.Unavailable.Add(run.Dated(Inv($"members' fundraiser for community events: {reason}")));
            return;
        }

        var before = RestrictedCommunityBalance(run);
        Execute(run, new HoldFundraiserCommand(run.Group, purpose),
            () => Inv($"members' fundraiser raised {Money(RestrictedCommunityBalance(run) - before)} restricted to community events"));
    }

    private static decimal RestrictedCommunityBalance(Playtest run) => run.World.RestrictedFunds
        .Where(fund => fund.HolderId == run.Group && fund.IsOpen && fund.PurposeId == CommunityEventCatalog.FundingPurpose)
        .Sum(fund => fund.Balance);

    /// <summary>
    /// Takes the first date before the next league round on which the simulator accepts the event. A restricted community fund pays
    /// when it can; otherwise ordinary cash pays, subject to the reserve.
    /// </summary>
    private static void ScheduleCommunityEvent(Playtest run, CommunityEventKind kind)
    {
        var today = run.World.CurrentDate;
        var template = CommunityEventCatalog.Find(kind);
        var nextRound = run.Simulator.UpcomingMatchdays(run.Group)
            .Where(fixture => fixture.Kind == FootballFixtureKind.Club)
            .Select(fixture => (DateOnly?)fixture.Date)
            .FirstOrDefault();
        var last = new[] { today.AddDays(CommunityEventCatalog.MaximumPlanningDays), run.End, nextRound?.AddDays(-1) ?? run.End }.Min();
        CommunityEventPreview? first = null;
        for (var date = today.AddDays(1); date <= last; date = date.AddDays(1))
        {
            var preview = run.Simulator.PreviewCommunityEvent(run.Group, kind, CommunityEventScale.Local, date);
            first ??= preview;
            if (preview.ExpectedParticipants < preview.Required)
            {
                run.Unavailable.Add(run.Dated(Inv($"{template.Name} ({Money(preview.Cost)}): {preview.ExpectedParticipants} of the {preview.Required} participants it needs are available")));
                return;
            }

            var open = preview.Funding.Where(option => option.UnavailableReason is null).ToList();
            if (open.Count == 0) continue;
            var funding = open.FirstOrDefault(option => option.FundId is not null) ?? open[0];
            if (funding.FundId is null && preview.Cost > run.Spendable)
            {
                run.HeldBack.Add(run.Dated(Inv($"{template.Name} on {Day(date)}: {Money(preview.Cost)} is above the {Money(run.Spendable)} spendable over the reserve")));
                return;
            }

            Execute(run, new ScheduleCommunityEventCommand(run.Group, kind, CommunityEventScale.Local, date, funding.FundId),
                () => Inv($"scheduled {template.Name} for {Day(date)}: {Money(preview.Cost)} from {funding.Label}; projected {preview.EstimatedImpact} {template.ImpactLabel}"));
            return;
        }

        var reasons = first is null
            ? "the planning window is empty"
            : string.Join("; ", first.Funding.Select(option => Inv($"{option.Label}: {option.UnavailableReason}")).Distinct(StringComparer.Ordinal));
        run.Unavailable.Add(run.Dated(Inv($"{template.Name}: no date up to {Day(last)} was accepted ({reasons})")));
    }

    private static void PrepareChoreography(Playtest run, Fixture fixture)
    {
        var label = Label(run, fixture);
        var previews = run.Simulator.PreviewChoreographyOptions(run.Group, fixture.Id);
        if (!previews.Any(preview => preview.PartnerId is not null) && run.Notes.Add("no-stand-partner"))
            run.Unavailable.Add(run.Dated(Inv($"joint choreography: no other supporter group shares the {run.Club} home stand")));

        var spendable = run.Spendable;
        var candidates = previews
            .Where(preview => preview.UnavailableReason is null && preview.ProjectedResult == ChoreographyResult.Complete
                && preview.OrganizerCost <= spendable)
            .OrderBy(preview => preview.PartnerId is null ? 1 : 0)
            .ThenBy(preview => preview.OrganizerCost)
            .ThenBy(preview => preview.Layout.Id, StringComparer.Ordinal)
            .ThenBy(preview => preview.PartnerId?.Value ?? Guid.Empty)
            .ToList();
        foreach (var candidate in candidates)
        {
            if (candidate.PartnerId is { } partnerId)
            {
                var partner = OrganizationName(run.World, partnerId);
                if (!Execute(run, new ProposeJointChoreographyCommand(run.Group, fixture.Id, candidate.Layout.Id, partnerId), null)) continue;
                var proposal = run.Simulator.ChoreographyProposalsFor(run.Group, fixture.Id).Last();
                if (proposal.Response != ProposalResponse.Accepted)
                {
                    run.Unavailable.Add(run.Dated(Inv($"{partner} declined a joint {candidate.Layout.Label} for {label}: {proposal.DeclineReason}")));
                    continue;
                }

                run.Actions.Add(run.Dated(Inv($"{partner} accepted a joint {candidate.Layout.Label} for {label}: {Money(candidate.OrganizerCost)} from this group, {Money(candidate.PartnerCost)} from {partner}; projected {candidate.ProjectedParticipants} participants")));
                RecordOtherDisplays(run, label, previews, candidate);
                return;
            }

            if (!Execute(run, new ConfirmChoreographyCommand(run.Group, fixture.Id, candidate.Layout.Id),
                    () => Inv($"confirmed {candidate.Layout.Label} on its own for {label}: {Money(candidate.OrganizerCost)}; projected {candidate.ProjectedParticipants} participants")))
                continue;
            RecordOtherDisplays(run, label, previews, candidate);
            return;
        }

        var reasons = previews.Count == 0
            ? "no display can be prepared for this fixture"
            : string.Join("; ", previews.Select(preview => Inv($"{preview.Layout.Label}{(preview.PartnerId is { } id ? " with " + OrganizationName(run.World, id) : " alone")} {Money(preview.OrganizerCost)}: {preview.UnavailableReason ?? (preview.ProjectedResult != ChoreographyResult.Complete ? Inv($"projected {preview.ProjectedResult} with {preview.ProjectedParticipants} participants") : Inv($"above the {Money(spendable)} spendable over the reserve"))}")));
        var held = previews.Any(preview => preview.UnavailableReason is null && preview.ProjectedResult == ChoreographyResult.Complete);
        (held ? run.HeldBack : run.Unavailable).Add(run.Dated(Inv($"choreography for {label}: {reasons}")));
    }

    private static void RecordOtherDisplays(Playtest run, string label, IReadOnlyList<ChoreographyPreview> previews, ChoreographyPreview chosen)
    {
        foreach (var other in previews.Where(preview => preview.UnavailableReason is null && !ReferenceEquals(preview, chosen)))
            run.Forgone.Add(run.Dated(Inv($"not chosen for {label}: {other.Layout.Label}{(other.PartnerId is { } id ? " with " + OrganizationName(run.World, id) : " alone")} {Money(other.OrganizerCost)}, projected {other.ProjectedResult} with {other.ProjectedParticipants} participants")));
    }

    private static void NoteChant(Playtest run, Fixture fixture)
    {
        var option = run.Simulator.PreviewChant(run.Group, fixture.Id, ChantCatalog.NorthBankPulse);
        if (option.UnavailableReason is { } reason)
            run.Unavailable.Add(run.Dated(Inv($"chant {option.Motif.Name} ({Money(option.Motif.Cost)}) for {Label(run, fixture)}: {reason}")));
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Report
    // ------------------------------------------------------------------------------------------------------------------------

    private static void WriteGroup(Report report, IReadOnlyList<Playtest> runs, List<Summary> summaries, List<string> problems)
    {
        var reference = runs[0];
        var world = reference.World;
        var organization = reference.Organization;
        var club = organization.ClubId;
        var season = world.Seasons.First(item => item.Participants.Contains(club));
        var status = reference.Simulator.SeasonStatus(season.Id);

        report.Line($"");
        report.Line($"-- {organization.Name}: {ClubName(world, club)} in {season.DisplayName}; {organization.Governance} governance; opening cash {Money(reference.StartCash)}; {Day(reference.Start)} -> {Day(reference.End)}");
        report.Line($"   Opening roster: {Roster(world, reference.StartRoster)}");
        foreach (var fixture in world.Fixtures
                     .Where(item => season.FixtureIds.Contains(item.Id) && (item.HomeClubId == club || item.AwayClubId == club))
                     .OrderBy(item => item.Date).ThenBy(item => item.Id.Value))
            report.Line($"   Fixture {Label(reference, fixture)} [{(fixture.HomeClubId == club ? "home" : "away")}]: {Score(fixture)}");
        var row = status.Standings.Single(item => item.ClubId == club);
        var completion = season.CompletedOn is { } completed ? Inv($"completed {Day(completed)}") : "NOT complete";
        report.Line($"   Final table: {(row.SharedPosition ? "=" : string.Empty)}{row.Position} of {status.Standings.Count}, {row.Points} pts (W{row.Won} D{row.Drawn} L{row.Lost}, GD {row.GoalDifference:+0;-0;0}); season {completion}");
        if (!season.IsComplete)
            problems.Add(Inv($"seed {world.RandomSeed} {organization.Name}: {season.DisplayName} did not complete by {Day(reference.End)}"));

        var rows = runs.Select(run => Describe(report, run, problems)).ToList();
        summaries.AddRange(rows);
        WriteTable(report, Inv($"Comparison for {organization.Name}, seed {world.RandomSeed} (cash difference against baseline)"), rows);
    }

    private static Summary Describe(Report report, Playtest run, List<string> problems)
    {
        var world = run.World;
        var group = run.Group;
        var organization = run.Organization;
        var key = group.Value.ToString();
        var funds = world.RestrictedFunds.Where(fund => fund.HolderId == group).ToList();
        var restrictedTransactions = funds.SelectMany(fund => fund.Movements).Select(movement => movement.TransactionId).ToHashSet();
        var ordinary = world.Transactions.Skip(run.StartTransactions)
            .Where(transaction => (transaction.Source == key || transaction.Destination == key) && !restrictedTransactions.Contains(transaction.Id))
            .ToList();
        var spent = -ordinary.Where(transaction => transaction.Amount < 0).Sum(transaction => transaction.Amount);
        var raised = funds.SelectMany(fund => fund.Movements).Where(movement => movement.Kind == FundMovementKind.Credit).Sum(movement => movement.Amount);
        var restrictedSpent = funds.SelectMany(fund => fund.Movements).Where(movement => movement.Kind != FundMovementKind.Credit).Sum(movement => movement.Amount);
        var reconciled = run.StartCash + ordinary.Sum(transaction => transaction.Amount) == organization.Cash;
        if (!reconciled)
            problems.Add(Inv($"seed {world.RandomSeed} {Id(run.Strategy)} {organization.Name}: ledger does not reconcile with ordinary cash"));

        report.Line($"");
        report.Line($"   [{Id(run.Strategy)}] {organization.Name}");
        report.Line($"     Cash: {Money(run.StartCash)} -> {Money(organization.Cash)} (lowest {Money(run.MinCash)} on {Day(run.MinCashOn)}); ordinary spending {Money(spent)}; restricted fund raised {Money(raised)}, spent {Money(restrictedSpent)}; ledger {(reconciled ? "reconciles" : "DOES NOT reconcile")}");
        var categories = ordinary.GroupBy(transaction => transaction.Category).OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => Inv($"{item.Key} {Signed(item.Sum(transaction => transaction.Amount))}")).ToList();
        if (run.Strategy == Strategy.Headquarters)
        {
            var decisions = run.Simulator.HeadquartersDecisionsOf(group);
            var paid = run.Simulator.HeadquartersChargesOf(group).Where(item => item.Kind == HeadquartersChargeKind.WeeklyRent).Sum(item => item.Amount);
            report.Line($"     Headquarters: {decisions.Count(item => item.Kind == HeadquartersDecisionKind.RentRoom)} leases; {decisions.Count(item => item.Kind == HeadquartersDecisionKind.RoomLostForArrears)} losses; rent paid {Money(paid)}; fit-outs {world.HeadquartersImprovements.Count(item => item.OrganizationId == group)}; fanzines {world.FanzineIssues.Count(item => item.OrganizationId == group)}");
        }
        report.Line($"     Ledger by category: {(categories.Count == 0 ? "none" : string.Join("; ", categories))}");

        var plans = world.MatchdayPlans.Where(plan => plan.OrganizationId == group)
            .Select(plan => (Plan: plan, Fixture: world.Fixtures.Single(fixture => fixture.Id == plan.FixtureId)))
            .OrderBy(entry => entry.Fixture.Date).ThenBy(entry => entry.Plan.Id.Value)
            .ToList();
        var booked = plans.Sum(entry => run.BookedAttendance.TryGetValue(entry.Plan.Id, out var seats) ? seats : 0);
        var attended = plans.Sum(entry => entry.Plan.Outcome?.Attendance ?? 0);
        var eligible = plans.Sum(entry => entry.Plan.Outcome?.EligibleRoster ?? 0);
        report.Line($"     Matchday plans: {plans.Count} costing {Money(plans.Sum(entry => entry.Plan.Cost))}; booked {booked} (projected at confirmation); attended {attended} of {eligible} eligible on the day");
        foreach (var (plan, fixture) in plans)
        {
            var bookedSeats = run.BookedAttendance.TryGetValue(plan.Id, out var seats) ? seats.ToString(CultureInfo.InvariantCulture) : "?";
            var result = plan.Outcome is { } outcome
                ? Inv($"attended {outcome.Attendance} of {outcome.EligibleRoster}, {outcome.LeftBehind.Count} left behind")
                : "UNRESOLVED";
            report.Line($"       {Label(run, fixture)}: {OptionLabel(plan.OptionId)} {Money(plan.Cost)}{Capacity(plan.Capacity)}; booked {bookedSeats}; {result}");
        }

        foreach (var program in world.InternationalPrograms.Where(item => item.OrganizerId == group))
        {
            var fixture = world.Fixtures.Single(item => item.Id == program.FixtureId);
            var partner = program.PartnerId is { } partnerId ? OrganizationName(world, partnerId) : "(none)";
            var expected = run.ExpectedTrust.TryGetValue(program.Id, out var gains) ? Inv($"+{gains.Organizer}/+{gains.Partner}") : "?";
            var result = program.Outcome is { } outcome ? Inv($"{outcome.Participants.Count} participant(s)") : "UNRESOLVED";
            report.Line($"     Exchange: {program.Kind} with {partner} on {Day(fixture.Date)} ({Score(fixture)}): arranged for {Money(program.Cost)}; {result}; projected trust {expected}");
        }

        var endRoster = organization.Members.Select(entry => (Id: entry.Key, Status: entry.Value)).ToList();
        var paying = endRoster.Count(entry => Paying(entry.Status));
        report.Line($"     Roster: {endRoster.Count(entry => OnRoster(entry.Status))} able to attend (start {run.StartRoster.Count(entry => OnRoster(entry.Status))}); {paying} paying; {endRoster.Count(entry => entry.Status == MembershipStatus.Candidate)} candidates; dues {Money(world.MonthlyDues(organization, world.CurrentDate))}/month; operating cost {Money(run.Simulator.MonthlyOperatingCost(group, world.CurrentDate))}/month");
        report.Line($"       End roster: {Roster(world, endRoster)}");
        foreach (var bid in world.MembershipCandidacies.Where(item => item.OrganizationId == group && !item.NominatedByNpc)
                     .OrderBy(item => item.NominatedOn).ThenBy(item => world.Characters[item.CharacterId].Name, StringComparer.Ordinal))
        {
            var resolution = bid.ResolvedOn is { } resolved ? Inv($" {Day(resolved)}") : string.Empty;
            var route = bid.AdmittedBy is not null ? " by " + RouteName(bid.AdmittedBy) : string.Empty;
            var refusals = bid.Refusals.Count > 0 ? Inv($"; {bid.Refusals.Count} refusal(s) to vouch") : string.Empty;
            report.Line($"       Bid {world.Characters[bid.CharacterId].Name}: nominated {Day(bid.NominatedOn)}; {bid.Status}{resolution}{route}{refusals}");
        }

        var endEdges = world.OrganizationRelationships.Where(edge => edge.From == group || edge.To == group)
            .ToDictionary(edge => (edge.From, edge.To));
        var edgeKeys = run.StartEdges.Keys.Union(endEdges.Keys)
            .OrderBy(edge => edge.From == group ? 0 : 1)
            .ThenBy(edge => (edge.From == group ? edge.To : edge.From).Value)
            .ToList();
        int trustOut = 0, trustIn = 0;
        report.Line($"     Trust (directed, between organizations): {(edgeKeys.Count == 0 ? "no relationship involves this group" : Inv($"{edgeKeys.Count} edge(s)"))}");
        foreach (var edgeKey in edgeKeys)
        {
            run.StartEdges.TryGetValue(edgeKey, out var before);
            endEdges.TryGetValue(edgeKey, out var after);
            var (startTrust, endTrust) = (before?.Trust ?? 0, after?.Trust ?? 0);
            if (edgeKey.From == group) trustOut += endTrust - startTrust;
            else trustIn += endTrust - startTrust;
            report.Line($"       {OrganizationName(world, edgeKey.From)} -> {OrganizationName(world, edgeKey.To)}: trust {startTrust} -> {endTrust} ({endTrust - startTrust:+0;-0;0}); affinity {before?.Affinity ?? 0} -> {after?.Affinity ?? 0}; reliability {before?.Reliability ?? 0} -> {after?.Reliability ?? 0}{(before is null ? " [new]" : string.Empty)}");
        }

        var displays = world.Choreographies.Where(item => item.Involves(group))
            .Select(item => (Display: item, Fixture: world.Fixtures.Single(fixture => fixture.Id == item.FixtureId)))
            .OrderBy(entry => entry.Fixture.Date).ThenBy(entry => entry.Display.Id.Value)
            .ToList();
        var chants = world.ChantPlans.Where(item => item.OrganizationId == group)
            .Select(item => (Chant: item, Fixture: world.Fixtures.Single(fixture => fixture.Id == item.FixtureId)))
            .OrderBy(entry => entry.Fixture.Date).ThenBy(entry => entry.Chant.Id.Value)
            .ToList();
        var events = world.CommunityEvents.Where(item => item.OrganizationId == group)
            .OrderBy(item => item.EventDate).ThenBy(item => item.Id.Value)
            .ToList();
        var completedEvents = events.Where(item => item.Outcome?.Result == CommunityEventResult.Completed).ToList();
        var impact = completedEvents.Sum(item => item.Outcome!.Impact);
        var collectibles = world.Collectibles.Count(item => item.OwnerId == group);
        var traditions = events.Count(item => item.Outcome?.TraditionHistoryId is not null)
            + chants.Count(entry => entry.Chant.Outcome?.TraditionHistoryId is not null);
        var completeDisplays = displays.Count(entry => entry.Display.Outcome?.Result == ChoreographyResult.Complete);
        report.Line($"     Culture: displays {displays.Count} ({completeDisplays} complete); chants {chants.Count}; community events {completedEvents.Count} completed of {events.Count} (impact {impact}); collectibles {collectibles}; traditions {traditions}; banners {run.Simulator.BannersOf(group).Count}; community standing {run.Simulator.CommunityStanding(group)}");
        foreach (var (display, fixture) in displays)
        {
            var role = display.OrganizationId != group
                ? Inv($"partner of {OrganizationName(world, display.OrganizationId)}")
                : display.Partner is { } terms ? Inv($"with {OrganizationName(world, terms.OrganizationId)}") : "alone";
            var paid = display.OrganizationId == group ? display.Cost : display.Partner?.Cost ?? 0m;
            var result = display.Outcome is { } outcome
                ? Inv($"{outcome.Result}, {outcome.OrganizerParticipants.Count} organizer + {outcome.PartnerParticipants.Count} partner participants")
                : "UNRESOLVED";
            report.Line($"       Display {display.LayoutLabel} {role} at {Label(run, fixture)}, paid {Money(paid)}: {result}");
        }

        foreach (var (chant, fixture) in chants)
        {
            var result = chant.Outcome is { } outcome
                ? Inv($"{outcome.Performance}, {outcome.Voices.Count} voices, intensity {outcome.CrowdIntensity}{(outcome.TraditionHistoryId is null ? string.Empty : ", tradition established")}")
                : "UNRESOLVED";
            report.Line($"       Chant {chant.MotifName} at {Label(run, fixture)}, paid {Money(chant.Cost)}: {result}");
        }

        foreach (var item in events)
        {
            var source = item.FundId is null ? "ordinary cash" : "the restricted fund";
            var result = item.Outcome is { } outcome
                ? Inv($"{outcome.Result}, {outcome.Participants.Count} participants, impact {outcome.Impact}{(outcome.CollectibleId is null ? string.Empty : ", collectible archived")}{(outcome.TraditionHistoryId is null ? string.Empty : ", tradition established")}")
                : "UNRESOLVED";
            report.Line($"       Event {item.Name} {Day(item.EventDate)} ({item.Kind}, {Money(item.Cost)} from {source}): {result}");
        }

        var agenda = run.Agenda.Count == 0 ? "none" : string.Join("; ", run.Agenda.Select(entry => Inv($"{entry.Key} x{entry.Value}")));
        report.Line($"     Agenda answered: {agenda}; still pending {run.Simulator.PendingPlayerEvents().Count}");
        WriteList(report, "Actions", run.Actions);
        WriteList(report, "Explicitly unavailable", run.Unavailable);
        WriteList(report, "Held back by the reserve", run.HeldBack);
        WriteList(report, "Opportunity costs (open but not taken)", run.Forgone);
        WriteList(report, "Rejected commands", run.Rejected);

        var openPlans = plans.Count(entry => entry.Plan.Outcome is null);
        var openPrograms = world.InternationalPrograms.Count(item => item.OrganizerId == group && item.Outcome is null);
        var openEvents = events.Count(item => item.Outcome is null);
        var openDisplays = displays.Count(entry => entry.Display.Outcome is null);
        report.Line($"     Unresolved at the horizon: matchday plans {openPlans}; exchanges {openPrograms}; community events {openEvents}; displays {openDisplays}; open bids {run.Simulator.PendingCandidates(group).Count}");

        return new Summary(world.RandomSeed, organization.Name, Id(run.Strategy), organization.Cash, run.MinCash, spent, plans.Count, booked,
            attended, endRoster.Count(entry => OnRoster(entry.Status)), paying, trustOut, trustIn, completeDisplays, completedEvents.Count, impact,
            collectibles, traditions, run.Unavailable.Count, run.HeldBack.Count, run.Forgone.Count, run.Rejected.Count);
    }

    private static void WriteList(Report report, string title, IReadOnlyList<string> items)
    {
        report.Line($"     {title} ({items.Count}){(items.Count == 0 ? ": none" : ":")}");
        foreach (var item in items)
            report.Line($"       {item}");
    }

    private static void WriteTable(Report report, string title, IReadOnlyList<Summary> rows)
    {
        var baseline = rows.Single(row => row.Strategy == Id(Strategy.Baseline));
        report.Line($"");
        report.Line($"   {title}:");
        report.Line($"     {"strategy",-19}{"end cash",10}{"vs base",10}{"spent",9}{"lowest",9}{"plans",6}{"booked",7}{"went",6}{"roster",7}{"paying",7}{"trust out/in",13}{"displays",9}{"events",7}{"impact",7}{"items",6}{"trad.",6}{"unavail.",9}{"held",5}{"forgone",8}{"rejected",9}");
        foreach (var row in rows)
        {
            var trust = Inv($"{row.TrustOut:+0;-0;0}/{row.TrustIn:+0;-0;0}");
            report.Line($"     {row.Strategy,-19}{Money(row.EndCash),10}{Signed(row.EndCash - baseline.EndCash),10}{Money(row.Spent),9}{Money(row.LowestCash),9}{row.Plans,6}{row.Booked,7}{row.Attended,6}{row.Roster,7}{row.Paying,7}{trust,13}{row.Displays,9}{row.Events,7}{row.Impact,7}{row.Collectibles,6}{row.Traditions,6}{row.Unavailable,9}{row.HeldBack,5}{row.Forgone,8}{row.Rejected,9}");
        }
    }

    private static void WriteSeedComparison(Report report, IReadOnlyList<Summary> summaries)
    {
        report.Line($"");
        report.Line($"== Seed sensitivity ({string.Join(" vs ", Seeds)}) ==");
        foreach (var first in summaries.Where(item => item.Seed == Seeds[0]))
        {
            var matches = Seeds.Select(seed => summaries.SingleOrDefault(item => item.Seed == seed && item.Group == first.Group && item.Strategy == first.Strategy)).ToList();
            if (matches.Any(item => item is null))
            {
                report.Line($"  {first.Group} / {first.Strategy}: missing from a seed");
                continue;
            }

            var same = matches.All(item => (item! with { Seed = first.Seed }) == first);
            report.Line($"  {first.Group} / {first.Strategy}: end cash {string.Join(" vs ", matches.Select(item => Money(item!.EndCash)))}; went {string.Join(" vs ", matches.Select(item => item!.Attended))}; roster {string.Join(" vs ", matches.Select(item => item!.Roster))}; trust out {string.Join(" vs ", matches.Select(item => item!.TrustOut))}; event impact {string.Join(" vs ", matches.Select(item => item!.Impact))}; {(same ? "same outcome in every measured column" : "outcomes differ")}");
        }
    }

    // ------------------------------------------------------------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------------------------------------------------------------

    private static IReadOnlyList<Fixture> FixturesOn(Playtest run, DateOnly date) =>
        run.Simulator.UpcomingMatchdays(run.Group).Where(fixture => fixture.Date == date).ToList();

    private static string Label(Playtest run, Fixture fixture)
    {
        var kind = fixture.Kind switch
        {
            FootballFixtureKind.Club => run.Simulator.SeasonRoundOf(fixture.Id) is { } placement
                ? Inv($"{placement.Season.CompetitionName} R{placement.Round}")
                : "league",
            FootballFixtureKind.InternationalClubFriendly => "international friendly",
            _ => "national friendly"
        };
        return Inv($"{Day(fixture.Date)} {ClubName(run.World, fixture.HomeClubId)} v {ClubName(run.World, fixture.AwayClubId)} ({kind})");
    }

    private static string Score(Fixture fixture) =>
        fixture.Result is { } score ? Inv($"{score.HomeGoals}-{score.AwayGoals}") : "not played";

    private static string Scorelines(Playtest run) => string.Join(";", run.World.Fixtures
        .Where(fixture => fixture.Kind == FootballFixtureKind.Club && fixture.Result is not null)
        .OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value)
        .Select(fixture => Inv($"{fixture.Id.Value:N}={Score(fixture)}")));

    private static string Fingerprint(WorldState world) =>
        Inv($"date {Day(world.CurrentDate)}; seed {world.RandomSeed}; identifierSequence {world.IdentifierSequence}; organizations {world.Organizations.Count}; characters {world.Characters.Count}; clubs {world.Clubs.Count}; fixtures {world.Fixtures.Count}; seasons {world.Seasons.Count}; history {world.History.Count}; cash {string.Join("/", world.Organizations.Values.OrderBy(organization => organization.Id.Value).Select(organization => Money(organization.Cash)))}");

    private static string Roster(WorldState world, IEnumerable<(CharacterId Id, MembershipStatus Status)> entries)
    {
        var listed = entries.Where(entry => OnRoster(entry.Status) || entry.Status == MembershipStatus.Candidate)
            .OrderBy(entry => world.Characters[entry.Id].Name, StringComparer.Ordinal)
            .Select(entry => Inv($"{world.Characters[entry.Id].Name} ({entry.Status})"))
            .ToList();
        return listed.Count == 0 ? "nobody" : string.Join(", ", listed);
    }

    private static bool OnRoster(MembershipStatus status) => status is MembershipStatus.NewMember or MembershipStatus.RegularMember
        or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran;

    // The statuses that pay monthly dues (WorldState.MonthlyDues).
    private static bool Paying(MembershipStatus status) => status is MembershipStatus.RegularMember or MembershipStatus.ActiveMember
        or MembershipStatus.Organizer;

    private static string RouteName(AdmissionRoute? route) => route switch
    {
        AdmissionRoute.Recommendation => "recommendation",
        AdmissionRoute.TrialMatchday => "the trial-match route",
        AdmissionRoute.Waiver => "the leader's waiver",
        _ => "an untracked earlier bid"
    };

    private static string OptionLabel(string optionId) => MatchdayPlanCatalog.Find(optionId)?.Label ?? optionId;

    private static string Capacity(int? capacity) => capacity is { } seats ? Inv($" ({seats} seats)") : " (no seat limit)";

    private static string ClubName(WorldState world, ClubId id) => world.Clubs.TryGetValue(id, out var club) ? club.Name : id.Value.ToString();

    private static string OrganizationName(WorldState world, OrganizationId id) =>
        world.Organizations.TryGetValue(id, out var organization) ? organization.Name : id.Value.ToString();

    private static string Id(Strategy strategy) =>
        strategy == Strategy.Headquarters ? PremisesPlan.Id : Plans.Single(plan => plan.Kind == strategy).Id;

    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Signed(decimal value) => value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Inv(FormattableString text) => FormattableString.Invariant(text);

    private sealed class Report
    {
        private readonly StringBuilder _text = new();

        public void Line(FormattableString text) => _text.AppendLine(FormattableString.Invariant(text));

        public override string ToString() => _text.ToString();
    }

    private sealed record Summary(int Seed, string Group, string Strategy, decimal EndCash, decimal LowestCash, decimal Spent, int Plans,
        int Booked, int Attended, int Roster, int Paying, int TrustOut, int TrustIn, int Displays, int Events, int Impact, int Collectibles,
        int Traditions, int Unavailable, int HeldBack, int Forgone, int Rejected);

    private sealed class Playtest
    {
        public Playtest(Strategy strategy, WorldState world, CampaignSimulator simulator, OrganizationId group, DateOnly end, string initialFingerprint)
        {
            Strategy = strategy;
            World = world;
            Simulator = simulator;
            Group = group;
            End = end;
            InitialFingerprint = initialFingerprint;
            Start = world.CurrentDate;
            StartCash = Organization.Cash;
            MinCash = StartCash;
            MinCashOn = Start;
            StartRoster = Organization.Members.Select(entry => (Id: entry.Key, Status: entry.Value)).ToList();
            StartEdges = world.OrganizationRelationships.Where(edge => edge.From == group || edge.To == group)
                .ToDictionary(edge => (edge.From, edge.To));
            StartTransactions = world.Transactions.Count;
        }

        public Strategy Strategy { get; }
        public WorldState World { get; private set; }
        public CampaignSimulator Simulator { get; private set; }
        public OrganizationId Group { get; }
        public DateOnly Start { get; }
        public DateOnly End { get; }
        public string InitialFingerprint { get; }
        public decimal StartCash { get; }
        public int StartTransactions { get; }
        public IReadOnlyList<(CharacterId Id, MembershipStatus Status)> StartRoster { get; }
        public IReadOnlyDictionary<(OrganizationId From, OrganizationId To), OrganizationRelationship> StartEdges { get; }
        public decimal MinCash { get; private set; }
        public DateOnly MinCashOn { get; private set; }
        public List<string> Actions { get; } = new();
        public List<string> Unavailable { get; } = new();
        public List<string> HeldBack { get; } = new();
        public List<string> Forgone { get; } = new();
        public List<string> Rejected { get; } = new();
        public HashSet<string> Notes { get; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, int> Agenda { get; } = new(StringComparer.Ordinal);
        public Dictionary<MatchdayPlanId, int> BookedAttendance { get; } = new();
        public Dictionary<InternationalProgramId, (int Organizer, int Partner)> ExpectedTrust { get; } = new();

        public Organization Organization => World.Organizations[Group];
        public string Club => World.Clubs[Organization.ClubId].Name;
        // The autonomous matchday rule's reserve: one month of the group's current dues.
        public decimal Spendable => Organization.Cash - World.MonthlyDues(Organization, World.CurrentDate)
            - (Strategy == Strategy.Headquarters ? 4 * (World.HeadquartersTenancyOn(Group, World.CurrentDate)?.WeeklyRent ?? 0m) : 0m);

        public string Dated(string text) => Inv($"{Day(World.CurrentDate)} {text}");

        public void Reopen()
        {
            var directory = Directory.CreateTempSubdirectory("terrace-strategy-");
            try
            {
                var store = new JsonCampaignStore();
                var path = Path.Combine(directory.FullName, "campaign.json");
                store.Save(World, path, compress: true);
                World = store.Load(path);
                Simulator = CampaignSimulator.ForLivePilot(World);
                Actions.Add(Dated("reopened the first year's campaign from a compact slot"));
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }

        public void TrackCash()
        {
            if (Organization.Cash >= MinCash) return;
            MinCash = Organization.Cash;
            MinCashOn = World.CurrentDate;
        }
    }
}
