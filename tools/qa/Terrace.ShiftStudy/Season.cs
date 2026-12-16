using System.Globalization;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// The first registered group per visiting club, each game as an independent counterfactual.
// Use the generated calendar exactly as loaded. No fixture, health, plan or money injection.
internal static class Season
{
    internal static void Compare(string folder)
    {
        if (Path.Exists(folder)) throw new ArgumentException("Use an unused directory.");
        Directory.CreateDirectory(folder);
        var store = new JsonCampaignStore();
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.WriteLine("circuit,weekday,date,fixture,group,actor,approach,notice,previous_gap,health,sign_up,shift_hours,decision,result,transport,travellers,week_pay,short_at_signup,initial_cash,cash_before_deadline,lead_days,rail_quote,personal_cost");
        foreach (var key in new[] { CircuitStarts.Germany,CircuitStarts.Serbia })
        {
            var clubs = CircuitStarts.CountryOptions(key).DistinctBy(c => c.Club.Id).ToDictionary(c => c.Club.Id);
            var baseline = CircuitStarts.CreateCountry(key,94,null);
            foreach (var game in baseline.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club &&
                f.Date.DayOfWeek is DayOfWeek.Wednesday or DayOfWeek.Friday).OrderBy(f => f.Date).ThenBy(f => f.Id.Value))
            {
                if (!clubs.TryGetValue(game.AwayClubId,out var start)) continue;
                var id = start.Group;
                var w = CircuitStarts.CreateCountry(key,94,id);
                var sim = CampaignSimulator.ForLivePilot(w);
                var person = w.Organizations[id].Members.Where(p => WorldState.IsCurrentMember(p.Value) &&
                    w.Characters[p.Key].Age(w.CurrentDate) >= 18).Select(p => p.Key).OrderBy(p => p.Value).First();
                sim.BeginPersonalCareer(person,CareerOpening.Carer);
                var date = game.Date.AddDays(-7);
                while (w.CurrentDate < date)
                {
                    if (sim.PersonalActivityUnavailableReason(PersonalActionKind.Rest) == null)
                        sim.DoPersonalActivity(PersonalActionKind.Rest);
                    if (date.DayNumber - w.CurrentDate.DayNumber <= 7) break;
                    sim.AdvanceTo(w.CurrentDate.AddDays(7));
                }
                if (w.CurrentDate < date) sim.AdvanceTo(date);
                var gameId = game.Id.Value;
                var path = Path.Combine(folder,$"{gameId}.json.gz");
                store.Save(w,path,compress:true);
                var previous = w.Fixtures.Where(f => f.Date < game.Date && (f.HomeClubId == game.AwayClubId ||
                    f.AwayClubId == game.AwayClubId)).Select(f => f.Date.DayNumber).DefaultIfEmpty().Max();
                int gap = previous == 0 ? 0 : game.Date.DayNumber - previous;
                foreach (var strategy in new[] { "ordinary","transfer","part_time","ticket","ticket_transfer" })
                {
                    var world = store.Load(path);
                    var run = CampaignSimulator.ForLivePilot(world);
                    if (strategy == "part_time") run.ChangePersonalEmployment(PersonalEmployment.PartTime);
                    int health = world.Career!.Health;
                    var offer = run.PersonalAwayOffers(game.Id).SingleOrDefault(o => o.Group == id);
                    int moved = 0;
                    var privateTicket = strategy.StartsWith("ticket",StringComparison.Ordinal);
                    var rail = run.PreviewMatchdayOptions(id,game.Id).First(o => o.Option.Id == MatchdayPlanCatalog.AwayRail);
                    var openingCash = world.Organizations[id].Cash;
                    if (privateTicket)
                    {
                        var ticket = run.PersonalTripOffers(game.Id).Where(t => t.UnavailableReason == null ||
                            strategy == "ticket_transfer" && t.Shift != null).OrderBy(t => t.Cost).FirstOrDefault();
                        if (ticket?.Shift is { } swap)
                        {
                            moved = swap.Hours;
                            run.BookPersonalTripWithShift(game.Id,ticket.Travel);
                        }
                        else if (ticket != null) run.BookPersonalTrip(game.Id,ticket.Travel);
                    }
                    else if (offer is { Block:null })
                        run.CommitPersonalAwayDay(game.Id,AwayDayChoice.WithGroup,id);
                    else if (strategy == "transfer" && offer?.Shift is { } shift)
                    {
                        moved = shift.Hours;
                        run.CommitPersonalAwayShift(game.Id,id);
                    }
                    var monday = PersonalCareer.NextPayDay(game.Date);
                    run.AdvanceTo(game.Date.AddDays(-rail.BookingDays-1));
                    var budget = world.Organizations[id].Cash;
                    run.AdvanceTo(monday);
                    var receipt = world.Career.AwayDays?.SingleOrDefault(a => a.Fixture == game.Id);
                    var paid = world.Career.Trips.SingleOrDefault(a => a.FixtureId == game.Id);
                    var plan = run.MatchdayPlanFor(id,game.Id);
                    var pay = world.Transactions.Where(t => t.Date == monday && t.Category == "Personal: Weekly pay" &&
                        t.Destination == person.Value.ToString()).Sum(t => t.Amount);
                    if (plan != null && !world.Transactions.Any(t => t.Id == plan.TransactionId && t.Amount == -plan.Cost)
                        || (receipt?.Result == AwayDayResult.Travelled) != (plan?.Outcome?.Attendees.Contains(person) == true)
                        || (receipt?.Result == AwayDayResult.Travelled || paid?.Result == PersonalTripResult.Attended) != world.PassportStamps.Any(s => s.FixtureId == game.Id &&
                            s.CharacterId == person))
                        throw new InvalidDataException("Transport, passenger and attendance evidence disagree.");
                    var block = offer == null ? "Unavailable" : offer.Block?.ToString() ?? "Eligible";
                    var result = paid?.Result.ToString() ?? receipt?.Result.ToString() ?? "none";
                    var decision = paid?.Travel.ToString() ?? (receipt == null ? "none" : "signed");
                    int notice = game.Date.DayNumber - w.CurrentDate.DayNumber;
                    Console.WriteLine($"{key},{game.Date.DayOfWeek},{game.Date:yyyy-MM-dd},{gameId},{id.Value},{person.Value},{strategy},{notice},{gap},{health},{block},{moved},{decision},{result},{plan?.Cost ?? 0},{plan?.Outcome?.Attendance ?? 0},{pay},{offer?.TransportShortfall},{openingCash},{budget},{rail.BookingDays},{rail.Option.Cost},{paid?.Cost ?? 0}");
                }
            }
        }
    }
}
