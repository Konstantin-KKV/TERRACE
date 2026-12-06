using System.Globalization;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class CareerComparison
{
    private static readonly CharacterId Actor = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly OrganizationId Group = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private enum Pathway { Travel, Press, Council }
    private sealed record Result(string[] Rows, string FinalHash, string CheckpointHash);

    public static int Run(int years, int seed, string? savePath = null, bool saveCouncil = false)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var directory = Directory.CreateTempSubdirectory("terrace-career-comparison-");
        try
        {
            var store = new JsonCampaignStore();
            var initial = Path.Combine(directory.FullName, "start.json");
            var world = CampaignFactory.CreateTwoDivisionCampaign(seed);
            world.SelectOrganization(Group);
            CampaignSimulator.ForLivePilot(world).BeginPersonalCareer(Actor);
            store.Save(world, initial);
            Console.WriteLine($"Career comparison | {years} seasons | seed {seed} | {world.Characters[Actor].Name} | {world.Organizations[Group].Name} | {Hash(initial)}");
            Console.WriteLine("Path | year | seasons | group bookings/attendances | signed issues/copies | motions/ballots/settled/reviews | stamps/away | personal cash | group cash | meetings/contacts | weekly samples with a feasible away booking/issue/motion/vote | duty hours | blocked/resumed");
            foreach (var path in Enum.GetValues<Pathway>())
            {
                var uninterrupted = Play(store, initial, directory.FullName, path, years, resume: false);
                var reopened = Play(store, initial, directory.FullName, path, years, resume: true);
                if (uninterrupted.FinalHash != reopened.FinalHash || uninterrupted.CheckpointHash != reopened.CheckpointHash
                    || !uninterrupted.Rows.SequenceEqual(reopened.Rows))
                    throw new InvalidDataException($"Save/reload diverged for {path}.");
                if (path == (saveCouncil ? Pathway.Council : Pathway.Press) && savePath is not null)
                    File.Copy(Path.Combine(directory.FullName, "final.json"), savePath, overwrite: false);
                foreach (var row in reopened.Rows) Console.WriteLine(row);
                Console.WriteLine($"{path} | checkpoint {reopened.CheckpointHash} | final {reopened.FinalHash}");
            }
            Console.WriteLine("CAREER COMPARISON PASS");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException) { Console.Error.WriteLine(ex.Message); return 1; }
        finally { directory.Delete(true); }
    }

    private static Result Play(JsonCampaignStore store, string original, string directory, Pathway path, int years, bool resume)
    {
        var world = store.Load(original);
        var game = CampaignSimulator.ForLivePilot(world);
        var firstDay = world.CurrentDate;
        var rows = new List<string>();
        var checkpoint = "";
        var interrupted = false;
        var blocked = false;
        var resumed = false;
        var afterReturn = 0;
        var seenSeasons = 0;
        var nextDutyDay = 0;
        for (var year = 1; year <= years; year++)
        {
            var end = firstDay.AddYears(year).AddDays(-1);
            var opportunityDays = new int[4];
            var priorSettlements = world.PolicyDisputes.Count(q => q.OrganizationId == Group && !q.IsOpen);
            while (world.CurrentDate < end)
            {
                var day = world.CurrentDate.DayNumber - firstDay.DayNumber;
                var career = world.Career!;
                var duty = path switch { Pathway.Travel => CareerDutyKind.ArrangeTravel, Pathway.Press => CareerDutyKind.EditIssue, _ => CareerDutyKind.ReviewPayment };
                if (day == 0 && path == Pathway.Travel && game.PersonalDutyBlock(Group, duty) is null)
                    throw new InvalidDataException("The inexperienced traveller was accidentally allowed to organize travel.");
                if (day == 155)
                {
                    if (TryChoice(game, CareerCommitmentKind.Retire)) interrupted = true;
                    blocked = game.PersonalDutyBlock(Group, duty) is not null;
                }
                if (interrupted && !resumed && day >= 162 && TryChoice(game, CareerCommitmentKind.ReturnToActivity)) resumed = true;
                if (path == Pathway.Travel && career.EducationSessions < PersonalCareer.EducationTarget &&
                    game.PersonalActivityUnavailableReason(PersonalActionKind.Study) is null)
                    game.DoPersonalActivity(PersonalActionKind.Study);
                if (career.Health < 75 && game.PersonalActivityUnavailableReason(PersonalActionKind.Rest) is null)
                    game.DoPersonalActivity(PersonalActionKind.Rest);
                if (day % 7 == 0)
                {
                    if (game.PersonalDutyBlock(Group, CareerDutyKind.ArrangeTravel) is null && game.UpcomingMatchdays(Group)
                        .Where(f => game.MatchdayVenueFor(Group, f.Id) == MatchdayVenue.Away && game.MatchdayPlanFor(Group, f.Id) is null)
                        .Any(f => game.PersonalGroupTravelOffers(Group, f.Id).Any(o => o.UnavailableReason is null))) opportunityDays[0]++;
                    if (game.PersonalPrintQuote(Group, "Weekly notes", "An editorial page.", 20).UnavailableReason is null) opportunityDays[1]++;
                    if (GovernancePolicy.PilotPolicies.Any(p => game.PersonalAgendaBlock(Group, p.Id) is null)) opportunityDays[2]++;
                    if (game.PersonalBallotBlock(Group) is null) opportunityDays[3]++;
                }
                if (day >= nextDutyDay && !career.IsRetired && game.PersonalDutyBlock(Group, duty) is null)
                {
                    var did = DoDuty(game, world, path);
                    if (did)
                    {
                        nextDutyDay = day + (path == Pathway.Travel ? 14 : path == Pathway.Press ? 35 : 28);
                        if (resumed) afterReturn++;
                    }
                }
                if (day % (path == Pathway.Council ? 28 : path == Pathway.Press ? 56 : 84) == 5)
                    TryChoice(game, CareerCommitmentKind.MeetSupporter);
                if (day % 28 == 3 && path != Pathway.Press)
                {
                    var match = game.UpcomingPersonalFixtures().FirstOrDefault(f => path != Pathway.Travel ||
                        f.AwayClubId == world.Characters[Actor].ClubAffinity);
                    if (match is not null)
                    {
                        var offer = game.PersonalTripOffers(match.Id).FirstOrDefault(item => item.UnavailableReason is null);
                        if (offer is not null) game.BookPersonalTrip(match.Id, offer.Travel);
                    }
                }
                game.AdvanceTo(world.CurrentDate.AddDays(1));
            }
            var completed = world.Seasons.Count(season => season.IsComplete && season.Participants.Contains(world.Characters[Actor].ClubAffinity));
            if (completed <= seenSeasons) throw new InvalidDataException($"No completed club season for {path}, year {year}.");
            seenSeasons = completed;
            var duties = world.Career!.Duties ?? [];
            var stamp = game.IndividualPassport(Actor);
            var paid = world.FanzineIssues.Where(issue => issue.EditorId == Actor).ToList();
            var meetings = world.Career.Commitments.Where(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Counterpart.HasValue).ToList();
            var contacts = meetings.Select(c => c.Counterpart!.Value).Distinct().Select(id =>
            {
                var tie = world.Relationships.SingleOrDefault(e => e.From == id && e.To == Actor && e.IsKnown);
                return $"{world.Characters[id].Name} {meetings.Count(c => c.Counterpart == id)}x trust {tie?.Trust.ToString() ?? "?"}";
            });
            var bookings = duties.Where(d => d.Kind == CareerDutyKind.ArrangeTravel).Select(d => d.Subject).ToHashSet();
            var passengers = world.MatchdayPlans.Where(p => bookings.Contains(p.Id.Value)).Sum(p => p.Outcome?.Attendance ?? 0);
            var ballots = duties.Count(d => d.Kind == CareerDutyKind.CouncilBallot);
            var settled = world.PolicyDisputes.Where(q => !q.IsOpen && q.OrganizationId == Group).ToArray();
            if (path == Pathway.Council && (world.Organizations[Group].LeaderId == Actor || settled.Length <= priorSettlements))
                throw new InvalidDataException($"No new member-led majority settlement in year {year} ({settled.Length} overall).");
            var trips = duties.Count(d => d.Kind == CareerDutyKind.ArrangeTravel);
            var motions = duties.Count(d => d.Kind == CareerDutyKind.TableQuestion);
            var reviews = duties.Count(d => d.Kind == CareerDutyKind.ReviewPayment);
            if ((path == Pathway.Travel && trips == 0) || (path == Pathway.Press && paid.Count == 0)
                || (path == Pathway.Council && (motions == 0 || reviews == 0)))
                throw new InvalidDataException($"The {path} path failed to produce its core records in year {year}: trips={trips}, issues={paid.Count}, motions={motions}, reviews={reviews}.");
            rows.Add($"{path} | {year} | {completed} | {trips}/{passengers} | {paid.Count}/{paid.Sum(i => i.Copies)} | {motions}/{ballots}/{settled.Length}/{reviews} | {stamp.Matches}/{stamp.AwayMatches} | {world.PersonalBalance(Actor):0.00} | {world.Organizations[Group].Cash:0.00} | {meetings.Count}/{meetings.Select(c => c.Counterpart).Distinct().Count()} | {string.Join("/", opportunityDays)} | {duties.Sum(d => d.Hours)} | {blocked}/{afterReturn}");
            rows.Add($"  {path} Y{year} contacts: {string.Join(", ", contacts)}; policies: {string.Join(", ", settled.Select(q => q.PolicyId + "=" + q.SettledPosition))}");
            if (year == 1)
            {
                var file = Path.Combine(directory, "checkpoint.json");
                store.Save(world, file);
                checkpoint = Hash(file);
                if (resume) { world = store.Load(file); game = CampaignSimulator.ForLivePilot(world); }
            }
        }
        if (!interrupted || !blocked || !resumed || afterReturn == 0)
            throw new InvalidDataException($"No genuine interruption and recovery for {path}: {interrupted}/{blocked}/{resumed}/{afterReturn}.");
        var final = Path.Combine(directory, "final.json");
        store.Save(world, final);
        store.Load(final);
        return new(rows.ToArray(), Hash(final), checkpoint);
    }

    private static bool DoDuty(CampaignSimulator game, WorldState world, Pathway path)
    {
        if (path == Pathway.Press)
        {
            var copies = world.Organizations[Group].Cash >= 500 ? 50 : 20;
            var date = world.CurrentDate.ToString("yyyy-MM-dd");
            var title = $"Railway register {date}";
            const string text = "The editorial collective invites members to bring their match notes to the next meeting.";
            if (game.PersonalPrintQuote(Group, title, text, copies).UnavailableReason is not null) return false;
            game.EditPersonalIssue(Group, title, text, copies);
            return true;
        }
        if (path == Pathway.Council)
        {
            if (game.OpenDispute(Group) is { } open && game.PersonalBallotBlock(Group) is null)
            {
                var lastTie = world.Career!.Duties?.LastOrDefault(d => d.Kind == CareerDutyKind.CouncilBallot && d.Subject == open.Id.Value)?.Ballot;
                var stated = open.DeclaredStances.FirstOrDefault(s => s.CharacterId != Actor && s.Position != PolicyPosition.Uncommitted);
                var vote = stated?.Position ?? (lastTie?.Vote == PolicyPosition.For ? PolicyPosition.Against : PolicyPosition.For);
                game.VoteInPersonalCouncil(Group, vote);
                return true;
            }
            foreach (var policy in GovernancePolicy.PilotPolicies)
            {
                if (game.PersonalAgendaBlock(Group, policy.Id) is not null) continue;
                game.TablePersonalQuestion(Group, policy.Id);
                TryChoice(game, CareerCommitmentKind.SpeakAtAssembly);
                return true;
            }
            if (game.PersonalCouncilPayments(Group).FirstOrDefault() is not { } entry) return false;
            game.ReviewPersonalCouncilPayment(Group, entry.Id);
            return true;
        }
        foreach (var fixture in game.UpcomingMatchdays(Group).Where(f => game.MatchdayVenueFor(Group, f.Id) == MatchdayVenue.Away))
        {
            if (game.MatchdayPlanFor(Group, fixture.Id) is not null) continue;
            var offers = game.PersonalGroupTravelOffers(Group, fixture.Id);
            var offer = offers.Where(item => item.UnavailableReason is null).OrderBy(item => item.Option.Cost).FirstOrDefault();
            if (offer is null) continue;
            game.ArrangePersonalGroupTravel(Group, fixture.Id, offer.Option.Id);
            return true;
        }
        return false;
    }

    private static bool TryChoice(CampaignSimulator game, CareerCommitmentKind kind)
    {
        var choice = game.PersonalProgressionChoices(Group).FirstOrDefault(item => item.Kind == kind && item.UnavailableReason is null);
        if (choice is null) return false;
        game.DoCareerChoice(kind, Group, choice.Counterpart, choice.Position);
        return true;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
