using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Each row comes from the live pilot, both countries and the original dated
// paid trip. Re-read the same committed checkpoint before the next horizon.
internal static class CountryCampaign
{
    internal static void Run(string folder)
    {
        if(Directory.Exists(folder)) throw new ArgumentException("Supply an unused output directory.");
        Directory.CreateDirectory(folder);
        var codec=new JsonCampaignStore();
        using var rows=File.CreateText(Path.Combine(folder,"countries.csv"));
        rows.WriteLine("seed,pace,frequency,volatility,year,reviews,interruptions,repeals,restores,first_break,access,home_changes,away_changes,home_cabinets,away_cabinets,home_voice,away_voice,waivers,closed,agreement,entry,attendance,staff,transactions,archive,sha256");
        string Save(WorldState world,string path)
        {
            codec.Save(world,path,compress:true);
            using var file=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }
        foreach(int seed in new[]{0,3,21,23,99})
        foreach(var (pace,frequency,swings) in new[]{
            (AccessClimate.Standard,CivicRate.Preset,CivicRate.Preset),
            (AccessClimate.Deliberate,CivicRate.Low,CivicRate.Low),
            (AccessClimate.Volatile,CivicRate.High,CivicRate.High),
            (AccessClimate.Standard,CivicRate.Low,CivicRate.High),
            (AccessClimate.Standard,CivicRate.High,CivicRate.Low)})
        {
            var w=CivicPilot.Create(seed,pace,CoastStart.Application,frequency,swings);
            var id=w.SelectedOrganizationId!.Value;
            var start=w.CurrentDate;
            var sim=CampaignSimulator.ForLivePilot(w);
            var visit=sim.ArrangeInternationalProgram(id,InternationalProgramKind.VisitAbroad);
            var ticket=sim.ConfirmMatchdayPlan(id,visit.FixtureId,MatchdayPlanCatalog.InternationalRail);
            var policy=sim.FollowClubTransition(id,pace);
            sim.AdvanceTo(policy.TransferOn);
            sim.FileExchangeLicence(sim.ExchangeLicences(id).Single());
            foreach(var years in new[]{10,25,50})
            {
                sim.AdvanceTo(start.AddYears(years));
                var path=Path.Combine(folder,$"{seed}-{pace}-{frequency}-{swings}-{years}.json.gz");
                var signature=Save(w,path);
                var loaded=codec.Load(path);
                if(signature!=Save(loaded,Path.Combine(folder,"recheck.json.gz")) ||
                    loaded.Transactions.Count(t=>t.Id==ticket.TransactionId && t.Amount==-ticket.Cost)!=1 ||
                    loaded.InternationalPrograms.Single(p=>p.Id==visit.Id).Outcome!.Participants.Count!=2 ||
                    loaded.CoastAgreements.Count!=years+1 || loaded.CivicLife.Count!=2*(years+1))
                    throw new InvalidDataException($"Campaign changed after reload at {path}.");
                var history=loaded.ClubTransitions.Single();
                var decisions=history.AccessReviews!.Select(a=>a.Decision).OfType<AccessDecision>()
                    .Where(x=>x.EffectiveOn<=loaded.CurrentDate).ToArray();
                var route=loaded.CoastAgreements.Last();
                var home=loaded.CivicLife.Where(x=>x.Country==route.Origin).ToArray();
                var away=loaded.CivicLife.Where(x=>x.Country==route.Partner).ToArray();
                int Changes(NationalInstitutionalProfile[] reports)=>reports.Zip(reports.Skip(1)).Count(pair=>pair.First.Consultation!=pair.Second.Consultation);
                var stops=decisions.Where(x=>x.After is AccessScope.Suspended or AccessScope.Repealed).ToArray();
                var first=stops.FirstOrDefault()?.EffectiveOn;
                var restored=decisions.Count(d=>d.Ruling==AccessRuling.Restore);
                var attendance=loaded.MatchdayPlans.Sum(m=>m.Outcome?.Attendees.Count??0);
                rows.WriteLine(FormattableString.Invariant($"{seed},{pace},{frequency},{swings},{years},{decisions.Length},{stops.Length},{stops.Count(d=>d.After==AccessScope.Repealed)},{restored},{first:yyyy-MM-dd},{loaded.AccessOn(history,loaded.CurrentDate)},{Changes(home)},{Changes(away)},{home.Last().Cabinet},{away.Last().Cabinet},{home.Last().Mood.Voice},{away.Last().Mood.Voice},{loaded.CoastAgreements.Count(a=>a.Entry==VisitorRule.Facilitated)},{loaded.CoastAgreements.Count(a=>a.Entry==VisitorRule.Closed)},{route.ClubAccord},{route.Entry},{attendance},{loaded.Characters.Count},{loaded.Transactions.Count},{loaded.History.Count},{signature}"));
                rows.Flush();
                var next=CampaignSimulator.ForLivePilot(loaded);
                sim.AdvanceTo(w.CurrentDate.AddDays(1));
                next.AdvanceTo(w.CurrentDate);
                if(Save(w,Path.Combine(folder,"continued.json.gz"))!=Save(loaded,Path.Combine(folder,"resumed.json.gz")))
                    throw new InvalidDataException($"The next day diverged after {path}.");
                w=loaded;
                sim=next;
            }
            Console.WriteLine($"COUNTRY seed={seed} {pace} {frequency} {swings} OK");
        }
        Console.WriteLine("COUNTRY CAMPAIGNS PASS");
    }
}
