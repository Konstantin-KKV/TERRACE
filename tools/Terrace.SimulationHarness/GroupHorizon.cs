using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

public static partial class StrategySeasonComparison
{
    // One common start, ordinary player commands, no injected skill, ties, admission, cash or office.
    internal static int Horizon(int seed, string directory, string policy, string? service = null)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (Path.Exists(directory) || service is not (null or "teach" or "decline") || policy is not ("conservative" or "expansion" or "travelclub"
            or "creative" or "community" or "neglect" or "rebuild" or "controlled" or "heritage" or "balanced"
            or "decentralized" or "targeted" or "consolidate" or "pivot" or "studio")) return 1;
        Directory.CreateDirectory(directory);
        var world = CampaignFactory.CreateNewCampaign(seed);
        var id = world.SelectedOrganizationId!.Value;
        var start = world.CurrentDate;
        var opening = world.Organizations[id].Cash;
        var store = new JsonCampaignStore();
        var clock = Stopwatch.StartNew();
        var book = new HashSet<int>();
        foreach (var year in new[] { 1, 5, 10, 25, 50 })
        {
            var end = start.AddYears(year);
            var run = new Playtest(Strategy.Baseline, world, CampaignSimulator.ForLivePilot(world), id, end, "");
            while (world.CurrentDate < end)
            {
                var sim = run.Simulator;
                var day = world.CurrentDate;
                var recover = policy == "rebuild" && day >= start.AddYears(5);
                var mature = day >= start.AddYears(10);
                var art = policy == "creative" || policy == "pivot" && mature || policy == "studio" && !mature;
                var growth = policy is "expansion" or "controlled" or "balanced" or "decentralized" or "targeted" or "consolidate"
                    || policy == "studio" && mature;
                var staffed = policy is "decentralized" or "balanced" or "controlled" || policy == "consolidate" && mature;
                var failing = policy == "neglect" || policy == "rebuild" && !recover;
                if (recover && sim.CanReviveSelectedOrganization(id)) sim.ReviveSelectedOrganization(id);
                if (sim.IsPlayerControlled(id))
                {
                    AnswerAgenda(run, service);
                    if (failing)
                    {
                        // Commit to a rented room without generating any activity or cutting costs.
                        if (day.Day == 1 && sim.PreviewHeadquarters(id).CanRent) sim.RentHeadquartersRoom(id);
                    }
                    else
                    {
                        if (staffed && sim.AvailableDelegates(id) is [var first, ..] available
                            && (sim.TravelDelegate(id) is not { } assigned || !available.Contains(assigned)))
                            sim.SetTravelDelegate(id,first);
                        if (recover && day.Day == 1 && sim.PreviewHeadquarters(id) is { RentedSince: not null, CanReturn: true })
                            sim.ReturnToInformalPremises(id);
                        if (day is { Day: 1, Month: 7 })
                        {
                            if (growth && !(policy == "consolidate" && mature)
                                || recover && run.Organization.Members.Count < 8)
                            {
                                if (policy is not ("controlled" or "balanced")) NominateProspects(run);
                                else if (run.Organization.Cash >= 6 * world.MonthlyDues(run.Organization, day)
                                    && !world.History.Any(h => h.Type == SeasonOffice.Short && h.Date.Year == day.Year - 1
                                        && h.RelatedEntityIds.First() == id.Value))
                                    NominateProspects(run, 1);
                            }
                            if (policy == "heritage" && run.Organization.LeaderId is { } author && (day.Year-start.Year)%5==0)
                            {
                                var banner = new BannerSpecification($"North {day.Year}", "TERRACE", BannerMaterial.PaintedCloth,
                                    DesignColour.Red,DesignColour.White,3,1,author);
                                if (sim.QuoteBanner(id,banner).UnavailableReason == null)
                                {
                                    var artifact = sim.CreateBanner(id,banner);
                                    if (sim.MuseumExhibitionsOf(id).LastOrDefault(e => e.ClosedOn == null) is { } last)
                                        sim.CloseMuseumExhibition(id,last.Id);
                                    sim.OpenMuseumExhibition(id,[artifact.Id.Value]);
                                }
                            }
                            if (art || policy == "heritage" || policy == "balanced" && day.Year%2==0)
                            {
                                string title = $"North · {day.Year}";
                                const string copy = "Our home end. A new season and a programme for the stand.";
                                if (sim.QuoteFanzine(id, title, copy, 20).UnavailableReason == null)
                                    sim.PublishFanzine(id, title, copy, 20);
                            }
                        }
                        if (growth || recover) AdvanceCandidacies(run);
                        if ((policy is "community" or "balanced" || recover) && day.Day == 1 && day.Month is 3 or 6 or 10 or 12)
                        {
                            if (day.Month == 6) HoldFundraiser(run);
                            ScheduleCommunityEvent(run, CommunityEventKind.Culture);
                        }
                        foreach (var match in FixturesOn(run, day.AddDays(1)))
                        {
                            var home = sim.MatchdayVenueFor(id, match.Id) == MatchdayVenue.Home;
                            if (policy == "targeted" && !home) CoverShortfall(run, match);
                            var previous = world.Fixtures.LastOrDefault(f => f.Result != null && f.Date < day &&
                                (f.HomeClubId == run.Organization.ClubId || f.AwayClubId == run.Organization.ClubId));
                            var beaten = previous?.Result is { } final && (previous.HomeClubId == run.Organization.ClubId
                                ? final.HomeGoals < final.AwayGoals : final.HomeGoals > final.AwayGoals);
                            // The balanced group protects a monthly call and prioritizes home work after a loss.
                            var willing = policy != "balanced" || home || (!beaten
                                && run.Organization.Cash >= 3 * world.MonthlyDues(run.Organization,day));
                            if (policy == "conservative" && home && run.Organization.Cash >= 6 * world.MonthlyDues(run.Organization, day)
                                && book.Add(day.Year) || (policy == "travelclub" || policy == "pivot" && !mature) && !home
                                || (art || policy == "heritage") && home || growth && willing || recover) BookMatchday(run, match);
                        }
                        if (art)
                            foreach (var match in FixturesOn(run, day.AddDays(ChoreographyCatalog.PartnerNoticeDays)))
                                if (sim.MatchdayVenueFor(id, match.Id) == MatchdayVenue.Home) PrepareChoreography(run, match);
                    }
                }
                var next = new DateOnly(day.Year,day.Month,1).AddMonths(1);
                foreach (var match in sim.UpcomingMatchdays(id).Take(2))
                {
                    var booking = match.Date.AddDays(-1);
                    var display = match.Date.AddDays(-ChoreographyCatalog.PartnerNoticeDays);
                    if (booking > day && booking < next) next = booking;
                    if (art && display > day && display < next) next = display;
                    if (match.Date > day && match.Date < next) next = match.Date;
                }
                sim.AdvanceTo(next > end ? end : next);
                if (run.Rejected.Count != 0 || sim.SupporterIntakeProblem != null)
                    throw new InvalidDataException(sim.SupporterIntakeProblem ?? run.Rejected[0]);
            }
            var account = id.Value.ToString();
            var pledged = world.RestrictedFunds.Where(f => f.HolderId == id)
                .SelectMany(f => f.Movements).Select(m => m.TransactionId).ToHashSet();
            var closing = opening + world.Transactions.Where(t => !pledged.Contains(t.Id)
                && (t.Source == account || t.Destination == account)).Sum(t => t.Amount);
            if (world.Organizations[id].Cash != closing || closing < 0) throw new InvalidDataException("Cash reconciliation failed.");
            var file = Path.Combine(directory, $"{policy}-{year}.json");
            var reload = Path.Combine(directory, "reload.json");
            store.Save(world, file, compress: true);
            world = store.Load(file);
            store.Save(world, reload, compress: true);
            var sha = SHA256.HashData(File.ReadAllBytes(file));
            if (!sha.SequenceEqual(SHA256.HashData(File.ReadAllBytes(reload)))) throw new InvalidDataException("Replay mismatch.");
            Console.WriteLine($"{policy} {year} {world.CurrentDate:yyyy-MM-dd} cash={closing} members={world.Organizations[id].Members.Values.Count(WorldState.IsCurrentMember)} stage={world.LifecycleStageOf(id)} elapsed={clock.ElapsedMilliseconds} sha256={Convert.ToHexString(sha)}");
        }
        Console.WriteLine("GROUP HORIZON PASS");
        return 0;
    }

    // Same recruitment, budget and ticket choice as expansion. Only appoint
    // when the council needs help. Let a busy officer finish their callbacks.
    private static void CoverShortfall(Playtest run, Fixture fixture)
    {
        var sim = run.Simulator;
        var owner = run.Group;
        var current = sim.TravelDelegate(owner);
        var staff = sim.TravelWorkload(owner, fixture.Id);
        if (sim.ProjectedMatchdayMembers(owner, fixture.Id).Count <= staff.Council)
        {
            if (current != null) sim.SetTravelDelegate(owner, null);
            return;
        }
        var pending = SeasonOffice.PendingContacts(run.World.History, owner, fixture.Date);
        var available = sim.AvailableDelegates(owner);
        if (current is { } lead && available.Contains(lead) && !pending.ContainsKey(lead.Value)) return;
        foreach (var candidate in available)
        {
            if (pending.ContainsKey(candidate.Value)) continue;
            sim.SetTravelDelegate(owner, candidate);
            return;
        }
    }
}
