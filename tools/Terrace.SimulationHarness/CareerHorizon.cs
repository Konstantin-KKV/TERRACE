using System.Globalization;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>
/// A playable longitudinal sample. Only the player uses the personal action API.
/// Never resolves events as a committee, injects cash, or creates fictional participants.
/// </summary>
internal static partial class CareerHorizon
{
    private static readonly CharacterId Actor = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly OrganizationId Group = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    public static int Run(int years, int seed, string directory, string? strategy, string? cadence = null)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (Path.Exists(directory)) throw new IOException("Use a fresh output directory for this experiment.");
            Directory.CreateDirectory(directory);
            var sampling = cadence == null ? "sample every 14 days from 1 July" : $"daily observation, {cadence} decisions";
            Console.WriteLine($"Career horizon | pilot | {years} years | seed {seed} | {sampling}");
            Console.WriteLine("Interval counts. Membership, leadership and balances sampled on visits and at checkpoints.");
            Console.WriteLine("Primary options count available action kinds tested here. Preferred includes only this route's priorities at its chosen cadence.");
            Console.WriteLine("Trips grouped by booking interval and status at the checkpoint. Passport counts are cumulative.");
            foreach (string route in strategy == null ? new[] { "travel", "council" } : new[] { strategy })
                Play(years, seed, directory, route, cadence);
            Console.WriteLine("CAREER HORIZON PASS");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static void Play(int years, int seed, string directory, string route, string? cadence)
    {
        using var probe = cadence == null ? null : new CadenceProbe(directory, seed, route, cadence);
        var world = CampaignFactory.CreateNewCampaign(seed);
        world.SelectOrganization(Group);
        var game = CampaignSimulator.ForLivePilot(world);
        bool identity = route == "identity";
        bool city = IsCityPath(route);
        bool crewDeadline = route is "crew-watch" or "crew-cover" or "crew-city";
        bool payFare = route is "crew-cover" or "crew-city";
        var holder = world.Characters[Actor];
        if (identity)
        {
            game.BeginWithProfile(Actor, CareerOpening.Regular, new(new("Nora", "Рыбина", "Brest"),
                new(["Brazil", "France"], ["Bahia", "Brittany"], ["Italian", "French"], "Coat"),
                "Pier", true, CareerAim.None, 267, "Recife", "Brazil"));
            game.SetProfileSharing(new(["French"], []));
        }
        else
            game.BeginPersonalCareer(Actor, BasePath(route) switch
            {
                "press" or "press-reader" or "press-notes" => CareerOpening.Trainee,
                "recovery" => CareerOpening.Carer,
                _ => CareerOpening.Regular
            });
        var aim = BasePath(route) switch
        {
            "specialist" => CareerAim.Specialist,
            "historian" => CareerAim.Archive,
            "press" or "press-reader" or "press-notes" => CareerAim.Press,
            "regular" => CareerAim.Grounds,
            "comeback" or "return-sponsor" => CareerAim.Return,
            "household" or "recovery" => CareerAim.Home,
            _ => CareerAim.None
        };
        if (aim != CareerAim.None) game.SetPersonalAim(aim);
        var start = world.CurrentDate;
        var store = new JsonCampaignStore();
        var original = world.Characters.Keys.ToHashSet();
        HashSet<string> seenOptions = new(), seenEvents = new();
        int prior = 0, day = 0;
        var trace = Environment.GetEnvironmentVariable("TERRACE_QA_CONTRIBUTIONS");
        var firstSeen = new HashSet<(CharacterId,ContributionKind,bool)>();
        var teaching = TeachingProbe.Start(directory,route);
        var recent = start.AddYears(45);
        Console.WriteLine($"{route} | {world.Characters[Actor].Name} | {world.Organizations[Group].Name} | {world.Organizations.Count - 1} other groups");
        foreach (var target in new[] { 1, 5, 10, 25, 50 }.Where(y => y <= years))
        {
            var end = start.AddYears(target);
            int history = world.History.Count, events = world.TriggeredEvents.Count;
            int tripIndex = world.Career!.Trips.Count, people = world.Characters.Count;
            int ledger = world.Transactions.Count;
            var samples = new Samples(world.PersonalBalance(Actor));
            var observations = world.Organizations.Values.Select(o => new Roster(o)).ToArray();
            while (world.CurrentDate < end)
            {
                if (probe != null)
                    Act(world, game, route, probe.Visits, samples, null, firstSeen, null, probe, probe.Due(day, world, game));
                else if (day % 14 == 0) Act(world, game, identity ? "handover" : route, day / 14, samples,
                    world.CurrentDate >= recent ? trace : null,firstSeen,teaching);
                if (city && day % 14 == 7) ReturnToHost(world, game, samples);
                // The original fortnightly route is identical in both arms. Record
                // extra decisions and the actual time charged separately.
                if (crewDeadline && world.Career!.AwayDays?.Any(d => d.Group == Group && d.Result == null &&
                    d.Day.DayNumber - world.CurrentDate.DayNumber == 1) == true)
                {
                    var stop = game.DecisionJournal().FirstOrDefault(d => d.Topic == DecisionTopic.CrewBooking &&
                        d.On == world.CurrentDate && d.Group == Group);
                    if (stop?.Crew is { } fare)
                    {
                        Console.WriteLine($"CREW DESK {world.CurrentDate:yyyy-MM-dd} {fare.Fixture.Value} " +
                            $"fare={fare.Fare} remaining={fare.Remaining} hours={fare.Hours} paid={payFare}");
                        if (payFare)
                        {
                            var quote = game.PersonalGroupTravelOffers(Group, fare.Fixture).Single(o => o.Option.Id == fare.Option);
                            game.ArrangeFromQuote(new(Group, fare.Fixture, world.CurrentDate, fare.Hours, quote));
                            samples.Actions.Add("CrewDeadline");
                        }
                    }
                }
                int step = city ? 7 : 14;
                int span = probe != null || crewDeadline ? 1 : Math.Min(step - day % step, end.DayNumber - world.CurrentDate.DayNumber);
                game.AdvanceTo(world.CurrentDate.AddDays(span));
                day += span;
                samples.Low = Math.Min(samples.Low, world.PersonalBalance(Actor));
                foreach (var roster in observations) roster.Observe(world.Organizations[roster.Id]);
                if (game.SupporterIntakeProblem != null)
                    throw new InvalidDataException(game.SupporterIntakeProblem);
            }
            var key = $"{route} Y{prior + 1}-{target}";
            var days = (world.Career!.AwayDays ?? []).Where(d => d.Day > start.AddYears(prior) && d.Day <= end).ToArray();
            if (days.Any(d => d.Result == null)) throw new InvalidDataException("A past away day is still reserved.");
            Console.WriteLine($"{key} | awayDecisions={days.Length} outcomes={Counts(days.Select(d => d.Result.ToString()!))}");
            var career = world.Career!;
            var actor = world.Characters[Actor];
            var recognition = career.Recognition(world);
            Console.WriteLine($"{key} | {recognition} shared={career.Leases?.Count(l => l.Kind == LivingArrangement.SharedRoom) ?? 0}"
                + $" near={career.Leases?.Count(l => l.Kind == LivingArrangement.NearWork) ?? 0}");
            var historyDelta = world.History.Skip(history).ToArray();
            var triggers = world.TriggeredEvents.Skip(events).ToArray();
            var contacts = career.Commitments.Where(c => c.Counterpart.HasValue).Select(c => c.Counterpart).Distinct().Count();
            var group = world.Organizations[Group];
            var account = Actor.Value.ToString();
            var payments = world.Transactions.Skip(ledger).Where(t => t.Destination == account || t.Source == account).ToArray();
            decimal income = payments.Where(t => t.Amount > 0).Sum(t => t.Amount);
            decimal spent = -payments.Where(t => t.Amount < 0).Sum(t => t.Amount);
            if (samples.Opening + income - spent != world.PersonalBalance(Actor))
                throw new InvalidDataException($"Personal ledger mismatch at {key}.");
            var bills = payments.Where(t => t.Category == "Personal: " + PersonalCareer.HouseholdCategory)
                .ToDictionary(t => t.Date, t => -t.Amount);
            var outside = payments.Where(t => t.Category == "Personal: " + PersonalCareer.CoverCategory)
                .ToDictionary(t => t.Date, t => -t.Amount);
            int due = 0, underpaid = 0;
            decimal missed = 0;
            if (career.FirstHouseholdBill is { } first)
                for (var monday = PersonalCareer.NextPayDay(start.AddYears(prior)); monday <= end; monday = monday.AddDays(7))
                {
                    if (monday < first) continue;
                    due++;
                    var shortfall = career.WeeklyCost(monday, career.HasHousework(monday)) - bills.GetValueOrDefault(monday);
                    if (career.NeedsCover(monday)) shortfall += PersonalCareer.CoverCost - outside.GetValueOrDefault(monday);
                    if (shortfall < 0) throw new InvalidDataException($"Household overpayment on {monday:yyyy-MM-dd}.");
                    if (shortfall > 0) { underpaid++; missed += shortfall; }
                }
            var approved = group.Members.Count(e => !original.Contains(e.Key) &&
                e.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer);
            var activeLeader = group.LeaderId is { } incumbent && !original.Contains(incumbent);
            var rounds = (career.Duties ?? []).Where(d => d.Kind == CareerDutyKind.CouncilBallot)
                .GroupBy(d => d.Subject).Select(g => g.Count()).DefaultIfEmpty().Max();
            Console.WriteLine($"{key} | generatedActiveOrOrganizer={approved} generatedLeader={activeLeader} maxBallotsOneIssue={rounds}"
                + $" sharedStories={career.Commitments.Count(c => c.Kind == CareerCommitmentKind.ShareHistory)}"
                + $" distinctDebriefs={career.Commitments.Count(c => c.Kind == CareerCommitmentKind.MatchDebrief)}"
                + $" exits={historyDelta.Count(h => h.Type == "NpcAwayMemberLeft")}");
            Console.WriteLine($"{key} | billsDue={due} essentialsPaid={bills.Values.Sum()} shortWeeks={underpaid} unmet={missed} homeHelp={outside.Values.Sum()}");
            Console.WriteLine($"{key} | {end:yyyy-MM-dd} age={actor.Age(end)} job={career.Employment} savings={world.PersonalBalance(Actor)}"
                + $" health={career.Health} family={career.FamilySupport} reputation={career.Reputation}"
                + $" study={career.EducationSessions} contactsTotal={contacts}");
            Console.WriteLine($"{key} | samples={samples.Ticks} noPrimary={samples.Empty} longestRunWithoutPrimary={samples.Longest}"
                + $" atLeastTwoPrimary={samples.Alternatives} opportunities={Counts(samples.Offers)}"
                + $" actions={Counts(samples.Actions)}");
            Console.WriteLine($"{key} | noPreferred={samples.NoPreferred} longestRunWithoutPreferred={samples.LongestPreferredGap}"
                + $" newPrimaryKinds={samples.Offers.Count(seenOptions.Add)}"
                + $" newEventKinds={triggers.Count(t => seenEvents.Add(t.DefinitionId.Value))}"
                + $" membership={group.Members.GetValueOrDefault(Actor, MembershipStatus.FormerMember)}"
                + $" leader={group.LeaderId == Actor}"
                + $" savingsOpenMinEnd={samples.Opening}/{samples.Low}/{world.PersonalBalance(Actor)} income={income} spent={spent}");
            Console.WriteLine($"{key} | tripsBooked={Counts(career.Trips.Skip(tripIndex).Select(t => t.Result?.ToString() ?? "Pending"))}"
                + $" passportTotal={game.IndividualPassport(Actor).Matches} newPeople={world.Characters.Count - people}"
                + $" history={historyDelta.Length} types={historyDelta.Select(e => e.Type).Distinct().Count()}"
                + $" eventDefinitions={Counts(triggers.Select(t => t.DefinitionId.Value))}"
                + $" pendingTotal={world.TriggeredEvents.Count(t => t.ResolvedOn == null)}");
            foreach (var roster in observations) roster.Print(key, world, original, start.AddYears(prior));
            if (identity && target == 10)
            {
                game.SetSignature("Jetty", false);
                game.RecordCareerPortrait(266);
            }
            var slot = Path.Combine(directory, $"{route}-{target}.json");
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            store.Save(world, slot, compress: true);
            var saved = System.Diagnostics.Stopwatch.GetElapsedTime(began);
            string hash = Digest(slot);
            world = store.Load(slot, out var loaded);
            game = CampaignSimulator.ForLivePilot(world);
            var copy = Path.Combine(directory, "reload.json");
            store.Save(world, copy, compress: true);
            if (Digest(copy) != hash || world.CurrentDate != end || world.Career?.CharacterId != Actor)
                throw new InvalidDataException($"Save/reload mismatch at {key}.");
            probe?.Check(target, day, saved, loaded, hash);
            Console.WriteLine($"{key} | reload=identical bytes={new FileInfo(slot).Length} sha256={hash}");
            if (identity)
            {
                var person = world.Characters[Actor];
                var profile = world.Career!;
                var dates = game.BiographyOf(Actor);
                var former = dates[profile.Portraits!.First().Entry(profile).Id];
                var current = dates.Values.MaxBy(row => row.Order)!;
                bool revised = target >= 10;
                if (person.Name != holder.Name || person.BirthDate != holder.BirthDate ||
                    profile.PersonalLabel(person) != "Nora Рыбина" ||
                    profile.Signature(person) != (revised ? person.Name : "Pier") ||
                    !game.IntroductionOf(Actor).Languages.SequenceEqual(["French"]) ||
                    dates[profile.StartedId].Names != null || former.Nickname != "Pier" ||
                    !former.PublicName || former.Portrait != 267 || former.Birthplace != "Recife" ||
                    current.Nickname != (revised ? "Jetty" : "Pier") || current.PublicName == revised ||
                    current.Names?.Hometown != "Brest" || current.Portrait != (revised ? 266 : 267) ||
                    current.Retired != profile.IsRetired || current.Age != person.Age(current.Day) ||
                    world.PassportStamps.Any(s => s.CharacterId == Actor && !dates.ContainsKey(s.HistoryId)))
                    throw new InvalidDataException($"Identity history changed at {key}.");
                Console.WriteLine($"{key} | identity intact, {dates.Count} dated sources, age {current.Age}, portrait {current.Portrait}, retired {current.Retired}");
            }
            prior = target;
        }
    }

    private sealed class Samples(decimal opening)
    {
        public readonly decimal Opening = opening;
        public decimal Low = opening;
        public int Ticks, Empty, Longest, Alternatives, NoPreferred, LongestPreferredGap;
        private int _gap, _preferredGap;
        public List<string> Offers { get; } = new();
        public List<string> Actions { get; } = new();

        public void Record(IEnumerable<string> available, string? selected)
        {
            var kinds = available.Distinct().ToArray();
            Ticks++;
            Offers.AddRange(kinds);
            if (kinds.Length == 0) { Empty++; Longest = Math.Max(Longest, ++_gap); }
            else _gap = 0;
            if (kinds.Length >= 2) Alternatives++;
            if (selected == null) { NoPreferred++; LongestPreferredGap = Math.Max(LongestPreferredGap, ++_preferredGap); }
            else _preferredGap = 0;
        }
    }

    private static void Act(WorldState world, CampaignSimulator game, string path, int tick, Samples s,
        string? trace, HashSet<(CharacterId,ContributionKind,bool)> firstSeen, TeachingProbe? teaching,
        CadenceProbe? probe = null, bool execute = true)
    {
        var career = world.Career!;
        var city = IsCityPath(path);
        var calendar = path is "family-calendar" or "family-city";
        path = BasePath(path);
        var notes = path == "press-notes";
        var readership = notes || path == "press-reader";
        if (readership) path = "press";
        bool travel = path is "travel" or "crew";
        bool plansAway = path is "crew" or "household";
        bool passive = path == "passive";
        bool handover = path is "handover" or "defer";
        // Paired control: keep the same aim, action budget, employment, sampling
        // and priorities. Only a supporter who has actually returned may vouch.
        bool afterReturn = path == "return-sponsor" && career.Commitments.Any(c =>
            c.Kind == CareerCommitmentKind.ReturnToActivity);
        if (path == "return-sponsor") path = "comeback";
        decimal cash = world.PersonalBalance(Actor);
        var job = cash < 100 || !travel && cash < 400 ? PersonalEmployment.FullTime : PersonalEmployment.PartTime;
        // The stress case lives without shifts for twelve weeks and then
        // rebuilds income through actual work. The editor keeps the placement.
        if (path == "press") job = PersonalEmployment.PartTime;
        if (path == "recovery" && tick < 6) job = PersonalEmployment.Unemployed;
        if (execute && !passive && job != career.Employment && game.PersonalEmploymentUnavailableReason(job) == null
            && game.PreviewPersonalEmployment(job).ConflictDay == null)
        {
            game.ChangePersonalEmployment(job);
            s.Actions.Add(job.ToString());
        }
        if (execute && path is ("household" or "recovery" or "specialist"))
        {
            var room = cash < 150 ? LivingArrangement.SharedRoom : LivingArrangement.NearWork;
            if ((cash < 150 || path == "specialist" && job == PersonalEmployment.FullTime)
                && game.PreviewLease(room).Block == null)
            {
                game.SignLease(room);
                s.Actions.Add(room.ToString());
            }
        }
        var options = new Dictionary<string, Action>();
        var possible = game.PersonalProgressionChoices(Group).Where(c => c.UnavailableReason == null).ToArray();
        foreach (var c in possible.Where(c => c.Outreach != null))
            options.TryAdd(c.Kind == CareerCommitmentKind.Mentor ? "Teach" : "Introduce",
                () => game.DoCareerChoice(c.Kind, Group, c.Counterpart));
        foreach (var c in possible.Where(c => c.Kind is CareerCommitmentKind.Promote or CareerCommitmentKind.Apply or
                     CareerCommitmentKind.SeekSponsor or CareerCommitmentKind.StandForOffice or CareerCommitmentKind.Mentor or
                     CareerCommitmentKind.SpeakAtAssembly or CareerCommitmentKind.VouchForTrainee or CareerCommitmentKind.MatchDebrief or
                     CareerCommitmentKind.ShareHistory).Where(c => c.Outreach == null))
            options.TryAdd(c.Kind.ToString(), () => game.DoCareerChoice(c.Kind, Group, c.Counterpart, c.Position));
        if (game.PersonalActivityUnavailableReason(PersonalActionKind.Study) == null)
            options.Add("Study", () => game.DoPersonalActivity(PersonalActionKind.Study));
        if (game.PersonalRegistrationBlockedReason() == null)
            options.Add("Register", () => game.RegisterPersonalCredential());
        var trip = game.UpcomingPersonalFixtures().Where(f => f.Date <= world.CurrentDate.AddDays(28))
            .SelectMany(f => game.PersonalTripOffers(f.Id)).FirstOrDefault(o => o.UnavailableReason == null);
        if (trip != null) options.Add("Ticket", () => game.BookPersonalTrip(trip.FixtureId, trip.Travel));
        if (game.PersonalDutyBlock(Group, CareerDutyKind.ArrangeTravel) == null)
            foreach (var f in game.UpcomingMatchdays(Group).Where(f => game.MatchdayVenueFor(Group, f.Id) == MatchdayVenue.Away
                         && game.MatchdayPlanFor(Group, f.Id) == null))
            {
                var offer = game.PersonalGroupTravelOffers(Group, f.Id).Where(o => o.UnavailableReason == null).MinBy(o => o.Option.Cost);
                if (offer == null) continue;
                options.Add("GroupTravel", () => game.ArrangePersonalGroupTravel(Group, f.Id, offer.Option.Id));
                break;
            }
        var title = $"Railway dispatch {world.CurrentDate:yyyy-MM-dd}";
        var body = "Members are collecting memories of the latest season. Bring your notes to the station cafe.";
        if (notes && world.PassportStamps.LastOrDefault(s => s.CharacterId == Actor &&
            world.CurrentDate.DayNumber - s.Date.DayNumber is > 0 and <= FanzineCatalog.DistributionDays) is { } stamp)
            body = $"I was at {stamp.Ground} in {stamp.City} on {stamp.Date:yyyy-MM-dd}. What do you remember from that day?";
        if (game.PersonalPrintQuote(Group, title, body, 20).UnavailableReason == null)
            options.Add("Issue", () => game.EditPersonalIssue(Group, title, body, 20));
        if (game.OpenDispute(Group) is { } dispute && game.PersonalBallotBlock(Group) == null)
        {
            var position = dispute.DeclaredStances.FirstOrDefault(p => p.CharacterId != Actor && p.Position != PolicyPosition.Uncommitted);
            options.Add("Vote", () => game.VoteInPersonalCouncil(Group, position?.Position ?? PolicyPosition.For));
        }
        var policy = GovernancePolicy.PilotPolicies.FirstOrDefault(p => game.PersonalAgendaBlock(Group, p.Id) == null);
        if (policy != null) options.Add("Motion", () => game.TablePersonalQuestion(Group, policy.Id));
        if (handover && world.Characters[Actor].Age(world.CurrentDate) >= 55 &&
            possible.Any(c => c.Kind == CareerCommitmentKind.Retire) &&
            world.Organizations[Group].Members.Any(m => m.Key != Actor && m.Value == MembershipStatus.Organizer
                && game.HasTaughtNewcomer(Group, m.Key)))
            options.Add("Handover", () => game.DoCareerChoice(CareerCommitmentKind.Retire, Group));
        // Preserve the five historic controls. Pair two additional policies on the
        // same calendar, with the same action budget and fortnightly sampling.
        if (plansAway)
        {
            foreach (var f in game.UpcomingPersonalFixtures().Where(f => f.Date <= world.CurrentDate.AddDays(PersonalAwayDay.NoticeDays)))
                foreach (var o in game.PersonalAwayOffers(f.Id).Where(o => o.Block == null && (o.Group == null || o.Group == Group)))
                    options.TryAdd(o.Choice.ToString(), () => game.CommitPersonalAwayDay(f.Id, o.Choice, o.Group));
        }
        if (path == "press" && game.PersonalActivityUnavailableReason(PersonalActionKind.Volunteer) == null)
            options.Add("Workshop", () => game.DoPersonalActivity(PersonalActionKind.Volunteer));
        if (passive || path == "recovery" && tick < 6)
        {
            s.Record(options.Keys, null);
            return;
        }
        var priority = travel
            ? new[] { "Study", "Register", "GroupTravel", "Ticket", "Promote", "Apply", "SeekSponsor", "Teach", "Introduce", "Mentor" }
            : new[] { "Handover", "Promote", "StandForOffice", "Apply", "SeekSponsor", "VouchForTrainee", "Vote", "SpeakAtAssembly", "Study", "Teach",
                "Introduce", "MatchDebrief", "ShareHistory", "Motion", "Mentor", "Issue", "Register", "Ticket" };
        if (plansAway)
        {
            string[] intent = travel ? ["Study", "Register", "WithGroup", "AtHome"]
                : ["Study", career.FamilySupport < 50 || career.Health < 55 ? "AtHome" : "StationShift", "WithGroup"];
            priority = intent.Concat(priority).Distinct().ToArray();
        }
        if (path is "historian" or "comeback")
        {
            var files = (career.Keepsakes ?? []).Select(m => m.FixtureId).ToHashSet();
            // The archive selects one original visit per calendar year.
            if (game.PersonalFreeHours(world.CurrentDate) > 0 && (career.Keepsakes?.LastOrDefault()?.FiledOn.Year ?? 0) < world.CurrentDate.Year
                && world.PassportStamps.LastOrDefault(s => s.CharacterId == Actor && !files.Contains(s.FixtureId)) is { } visit)
                options.Add("File",() => game.FilePassportKeepsake(visit.FixtureId,PassportKeepsakeKind.MatchMemory,
                    $"{visit.Ground}. Our visit on {visit.Date:yyyy-MM-dd}."));
            var year = world.CurrentDate.Year - career.StartedOn.Year;
            if (year >= 5 && career.Commitments.All(c => c.Kind != CareerCommitmentKind.Retire)
                && possible.Any(c => c.Kind == CareerCommitmentKind.Retire))
                options.Add("StepBack",() => game.DoCareerChoice(CareerCommitmentKind.Retire,Group));
            if (year >= 12 && path == "comeback" && possible.Any(c => c.Kind == CareerCommitmentKind.ReturnToActivity))
                options.Add("Return",() => game.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,Group));
        }
        priority = path switch
        {
            "regular" => ["Register","Ticket","Apply","SeekSponsor"],
            "specialist" => ["Study","Register","GroupTravel","Ticket","MatchDebrief","Teach","Introduce","Apply","SeekSponsor"],
            "historian" => ["StepBack","ShareHistory","File","Mentor","Teach","Introduce","Register","Ticket","Issue"],
            "comeback" when career.IsRetired => ["Return","Mentor","Teach","ShareHistory","File"],
            "comeback" => ["StepBack","Study","Register","Vote","Ticket","Issue","File","ShareHistory","Mentor","Teach","Introduce"],
            "press" => ["Study","Register","Issue","Apply","SeekSponsor","MatchDebrief","Ticket","Workshop"],
            "household" or "recovery" => priority.Where(k => k is not ("StandForOffice" or "Promote")).ToArray(),
            _ => priority
        };
        if (afterReturn) priority = ["VouchForTrainee", .. priority];
        // Replace a primary visit. The reader path never gets an extra turn.
        if (readership && game.ReaderCopyOffers(Group).FirstOrDefault() is { } copy)
        {
            options.Add("ReaderCopy", () => game.DiscussReaderCopy(copy));
            priority = ["ReaderCopy", .. priority];
        }
        // Hold employment, lease and family priorities fixed. In an accepting
        // fork just the primary activity competes with the optional lesson.
        if (trace is "observe" or "accept")
        {
            foreach (var work in game.PersonalContributions(Group).Where(o => o.Block == null))
            {
                if (firstSeen.Add((work.Guest,work.Source.Kind,work.Requested)))
                    Console.WriteLine($"PROJECT {world.CurrentDate:yyyy-MM-dd} {work.Source.Kind} {work.Guest.Value} requested={work.Requested}");
                if (trace != "accept") continue;
                options.TryAdd("Contribute",() =>
                {
                    game.CompleteContribution(Group,work);
                    Console.WriteLine($"TOOK {world.CurrentDate:yyyy-MM-dd} {work.Source.Kind} {work.Guest.Value} requested={work.Requested}");
                });
            }
            if (options.ContainsKey("Contribute")) priority = ["Contribute", ..priority];
        }
        if (city || calendar)
            priority = NeighbourChoices(world, game, s, calendar, city, priority, options);
        // Preserve the choice for a native user at year 50. It still counts as offered.
        var selected = priority.FirstOrDefault(kind => options.ContainsKey(kind)
            && (kind != "ShareHistory" || path != "defer") && (kind != "Issue" || tick % 3 == 0));
        probe?.Observe(world, game, execute, tick, options.Keys, priority, selected);
        if (!execute) return;
        s.Record(options.Keys, selected);
        if (teaching?.VisitArchive(world,game) == true) s.Actions.Add("ArchiveReturn");
        else if (teaching?.Visit(world,game,Group) == true) s.Actions.Add("TeachingReferral");
        else if (selected != null) { options[selected](); s.Actions.Add(selected); }
        else if (tick % 4 == 0 && possible.FirstOrDefault(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Outreach == null) is { } meet)
        {
            game.DoCareerChoice(meet.Kind, Group, meet.Counterpart, meet.Position);
            s.Actions.Add("Meet");
        }
        var housework = (travel && cash < 200 || game.PreviewHousehold() is { Shortfall: > 0 })
            && game.PersonalActivityUnavailableReason(PersonalActionKind.Housework) == null;
        var care = career.Health < 75 ? PersonalActionKind.Rest : housework ? PersonalActionKind.Housework : PersonalActionKind.Family;
        if ((career.Health < 75 || career.FamilySupport < 55 || housework) && game.PersonalActivityUnavailableReason(care) == null)
        {
            game.DoPersonalActivity(care);
            s.Actions.Add(care.ToString());
        }
    }

    private sealed class Roster
    {
        public OrganizationId Id { get; }
        private HashSet<CharacterId> _members;
        private CharacterId? _leader;
        private int _joined, _departed, _changes, _vacancies;
        private readonly decimal _opening;
        private decimal _minimum;
        private readonly int _size;
        public Roster(Organization organization)
        {
            Id = organization.Id;
            _members = Current(organization);
            _size = _members.Count;
            _leader = organization.LeaderId;
            _minimum = _opening = organization.Cash;
        }
        private static HashSet<CharacterId> Current(Organization group) =>
            group.Members.Where(m => WorldState.IsCurrentMember(m.Value)).Select(m => m.Key).ToHashSet();

        public void Observe(Organization group)
        {
            var current = Current(group);
            _joined += current.Count(id => !_members.Contains(id));
            _departed += _members.Count(id => !current.Contains(id));
            if (group.LeaderId != _leader)
            {
                if (group.LeaderId == null) _vacancies++; else _changes++;
                _leader = group.LeaderId;
            }
            _minimum = Math.Min(_minimum, group.Cash);
            _members = current;
        }

        public void Print(string key, WorldState world, HashSet<CharacterId> original, DateOnly start)
        {
            var o = world.Organizations[Id];
            var fixtures = world.Fixtures.Where(f => f.Date > start && f.Date <= world.CurrentDate && f.Result != null)
                .Select(f => f.Id).ToHashSet();
            var visits = world.MatchdayPlans.Where(p => p.OrganizationId == Id && fixtures.Contains(p.FixtureId) && p.Outcome != null).ToList();
            var ties = world.OrganizationRelationships.Where(t => t.From == Id).ToArray();
            var people = _members.Select(id => world.Characters[id]).ToArray();
            var fellowMembers = world.Relationships.Where(r => _members.Contains(r.From) && _members.Contains(r.To)).ToArray();
            Console.WriteLine($"{key} | {o.Name} confidence={o.LeadershipConfidence} steppedBack={people.Count(p => p.SteppedBackOn != null)}"
                + $" ageUnder26={people.Count(p => p.Age(world.CurrentDate) < 26)}"
                + $" age65Plus={people.Count(p => p.Age(world.CurrentDate) >= 65)} memberTies={fellowMembers.Length}"
                + $" memberTrustSum={fellowMembers.Sum(r => r.Trust)}");
            Console.WriteLine($"{key} | {(Id == Group ? "own" : "npc")} {o.Name} {world.LifecycleStageOf(Id)} members={_size}->{_members.Count}"
                + $" joins={_joined} exits={_departed} postStartMembers={_members.Count(id => !original.Contains(id))}"
                + $" veterans={o.Members.Count(e => e.Value == MembershipStatus.Veteran)} leadersInstalled={_changes}"
                + $" vacancies={_vacancies} newGenerationLeader={_leader is { } leader && !original.Contains(leader)}"
                + $" cashOpenMinEnd={_opening}/{_minimum}/{o.Cash} matchOutcomes={visits.Count}"
                + $" attendees={visits.Sum(p => p.Outcome!.Attendance)} outgoingTies={ties.Length} trustSum={ties.Sum(t => t.Trust)}"
                + $" affinitySum={ties.Sum(t => t.Affinity)}");
        }
    }

    private static string Counts(IEnumerable<string> series) => string.Join(",", series.GroupBy(v => v)
        .OrderBy(x => x.Key, StringComparer.Ordinal).Select(g => $"{g.Key}={g.Count()}").DefaultIfEmpty("none"));
    private static string Digest(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
