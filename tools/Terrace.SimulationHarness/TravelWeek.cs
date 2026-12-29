using System.Globalization;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

// Replay an earned July checkpoint. Booking and appointment are shared by all
// branches. Move the same food drive or hand it to another willing worker.
internal static class TravelWeek
{
    internal static int Inspect(string source, string destination)
    {
        if (!Directory.Exists(source) || Path.Exists(destination)) return 1;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Directory.CreateDirectory(destination);
        var store = new JsonCampaignStore();
        using var rows = File.CreateText(Path.Combine(destination,"trips.csv"));
        rows.WriteLine("seed,policy,year,arm,departure,drive,lead,worker,task,committed,council,direct,extra_pairs,staffed,priced,seats,attended,worked,result,closing");
        foreach (var seed in new[]{99,2026})
        foreach (var policy in new[]{"expansion","controlled","targeted"})
        foreach (var year in new[]{5,10,25,50})
        {
            var slug = $"{seed}-{policy}-{year}";
            var path = Path.Combine(source,$"{seed}-{policy}",$"{policy}-{year}.json");
            var world = store.Load(path);
            var sim = CampaignSimulator.ForLivePilot(world);
            var owner = world.SelectedOrganizationId!.Value;
            var club = world.Organizations[owner].ClubId;
            var game = sim.UpcomingMatchdays(owner).FirstOrDefault(f => f.Kind==FootballFixtureKind.Club && f.AwayClubId==club);
            if (game==null || sim.AvailableDelegates(owner) is not [var coordinator,..])
            {
                Console.WriteLine($"SKIP {slug} no eligible officer or trip");
                continue;
            }
            if (sim.TravelDelegate(owner)!=coordinator) sim.SetTravelDelegate(owner,coordinator);
            var ticket = sim.PreviewMatchdayOptions(owner,game.Id).FirstOrDefault(p =>
                p.Option.Id == MatchdayPlanCatalog.AwayFleet && p.UnavailableReason == null);
            if (ticket==null)
            {
                Console.WriteLine($"SKIP {slug} no full-group quotation");
                continue;
            }
            var booking = sim.ConfirmMatchdayPlan(owner,game.Id,ticket.Option.Id);
            var common = Path.Combine(destination,slug+"-common.json");
            store.Save(world,common,compress:true);
            foreach (var (arm,offset,role) in new[]{("dispatch",3,CrewTask.Dispatch),("table",3,CrewTask.Table),
                ("earlier",7,CrewTask.Dispatch),("shared",3,CrewTask.Dispatch)})
            {
                var copy = store.Load(common);
                var play = CampaignSimulator.ForLivePilot(copy);
                var date = game.Date.AddDays(-offset);
                var preview = play.PreviewCommunityEvent(owner, CommunityEventKind.Charity,CommunityEventScale.Local,date);
                if (preview.Funding.First(f=>f.FundId==null).UnavailableReason!=null)
                {
                    Console.WriteLine($"SKIP {slug} {arm} calendar or funds");
                    continue;
                }
                var e = play.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,date,null);
                var candidates = play.CrewOffers(e.Id).Where(q => q.Block==null && q.Job.Task==role);
                var offer = arm=="shared" ? candidates.FirstOrDefault(q=>q.Job.Worker!=coordinator && q.Job.Skilled)
                    : candidates.FirstOrDefault(q=>q.Job.Worker==coordinator);
                if (offer==null)
                {
                    Console.WriteLine($"SKIP {slug} {arm} no consenting worker");
                    continue;
                }
                if (arm=="dispatch" && seed==99 && year==10)
                    store.Save(copy,Path.Combine(destination,slug+"-review.json"),compress:false);
                var projected = play.TravelEffect(offer);
                play.AssignCrew(offer);
                var work = play.TravelWorkload(owner,game.Id);
                if (projected != null && (projected.After!=Math.Min(work.Capacity,booking.Capacity!.Value) ||
                    projected.NewContacts!=work.LeadExtra || projected.Departure.Id!=game.Id))
                    throw new InvalidDataException("Shift quote disagrees with assigned list.");
                var balance = copy.Organizations[owner].Cash;
                var staged = Path.Combine(destination,slug+"-"+arm+".json");
                store.Save(copy,staged,compress:true);
                var run = store.Load(staged);
                var resumed = CampaignSimulator.ForLivePilot(run);
                if (resumed.TravelWorkload(owner,game.Id)!=work || run.Organizations[owner].Cash!=balance)
                    throw new InvalidDataException("Reload changed a travel quote.");
                resumed.AdvanceTo(game.Date);
                var used = resumed.MatchdayPlanFor(owner,game.Id)!;
                var result = used.Outcome!;
                var staffed = run.CommunityEvents.Single(m => m.Id==e.Id).Outcome!.Participants.Contains(offer.Job.Worker);
                var report = run.History.LastOrDefault(h => SeasonOffice.IsOutcome(h.Type) &&
                    h.Type!=SeasonOffice.Short && h.RelatedEntityIds.Contains(result.HistoryId.Value))?.Type;
                if (used.Cost!=booking.Cost || used.Capacity!=booking.Capacity ||
                    run.Transactions.Count(t=>t.Id==booking.TransactionId && t.Amount == -booking.Cost)!=1)
                    throw new InvalidDataException("Travel receipt changed.");
                var closed = Path.Combine(destination,slug+"-"+arm+"-end.json");
                store.Save(run,closed,compress:true);
                var final = store.Load(closed);
                if (final.Organizations[owner].Cash!=run.Organizations[owner].Cash ||
                    !final.MatchdayPlans.Single(p=>p.Id==used.Id).Outcome!.Attendees.SequenceEqual(result.Attendees))
                    throw new InvalidDataException("Lost attendance or cash.");
                rows.WriteLine($"{seed},{policy},{year},{arm},{game.Date:yyyy-MM-dd},{date:yyyy-MM-dd},{coordinator.Value:N},{offer.Job.Worker.Value:N},{role},{CrewJob.Terms(role).Hours},{work.Council},{work.LeadExtra},{work.Sections},{work.Capacity},{booking.Cost},{booking.Capacity},{result.Attendance},{staffed},{report},{run.Organizations[owner].Cash}");
                rows.Flush();
            }
        }
        Console.WriteLine("TRAVEL WEEK PASS");
        return 0;
    }
}
