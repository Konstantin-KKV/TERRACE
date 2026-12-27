using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// The organizations pay the same fees and start from the same real booking.
// Only the day on which they apply for a licence differs.
internal static class CrossingCampaign
{
    internal static void Run(string folder)
    {
        if (Directory.Exists(folder)) throw new ArgumentException("Supply an unused output directory.");
        Directory.CreateDirectory(folder);
        var codec=new JsonCampaignStore();
        using var rows=new StreamWriter(Path.Combine(folder,"crossings.csv"));
        rows.WriteLine("seed,terms,file_days,attended,guest_offer,club_accord,rule,completed,host_fee,available");
        int flipped=0,offerCount=0,visits=0;
        foreach(var opening in new[]{CoastStart.Application,CoastStart.Partnership})
        for(int seed=0;seed<128;seed++)
        {
            var w=CivicPilot.Create(seed,coast:opening);
            var id=w.SelectedOrganizationId!.Value;
            var sim=CampaignSimulator.ForLivePilot(w);
            var trip=sim.ArrangeInternationalProgram(id,InternationalProgramKind.VisitAbroad);
            sim.ConfirmMatchdayPlan(id,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
            sim.FollowClubTransition(id);
            var game=w.Fixtures.Single(f=>f.Id==trip.FixtureId);
            sim.AdvanceTo(game.Date.AddDays(-2));
            string slot=Path.Combine(folder,$"{opening}-{seed}.json.gz");
            codec.Save(w,slot,compress:true);
            bool? previous=null;
            foreach(var days in new[]{2,1})
            {
                var copy=codec.Load(slot);
                var play=CampaignSimulator.ForLivePilot(copy);
                play.AdvanceTo(game.Date.AddDays(-days));
                if(days==2) play.FileExchangeLicence(play.ExchangeLicences(id).Single());
                else play.RequestFederationReview(id);
                play.AdvanceTo(game.Date.AddDays(7));
                var guests=play.PrintStayOffer(id)!=null;
                var attended=copy.InternationalPrograms.Single(p=>p.Id==trip.Id).Outcome!.Participants.Count;
                if(attended!=(days==2 ? 2 : 0)) throw new InvalidDataException("Incorrect attendance");
                if(guests) offerCount++;
                visits+=attended;
                play.AdvanceTo(new DateOnly(2026,10,8));
                var paper=copy.CoastOn(copy.CurrentDate)!;
                var destination=Path.Combine(folder,$"{opening}-{seed}-{days}.json.gz");
                codec.Save(copy,destination,compress:true);
                var stored=codec.Load(destination);
                if(stored.CoastOn(copy.CurrentDate)!=paper || stored.ClubCompetitionSuspended(w.Organizations[id].ClubId,game.Date)!=(days==1) ||
                    !stored.Transactions.SequenceEqual(copy.Transactions) || stored.CoastAgreements.Count!=2)
                    throw new InvalidDataException("Failed crossing replay");
                var offer=CampaignSimulator.ForLivePilot(stored).PreviewInternationalProgram(id,InternationalProgramKind.HostExchange);
                rows.WriteLine(FormattableString.Invariant($"{seed},{opening},{days},{attended},{guests},{paper.ClubAccord},{paper.Entry},{paper.CompletedExchanges},{offer.Cost},{offer.UnavailableReason==null}"));
                if(previous!=null && previous!=paper.ClubAccord) flipped++;
                previous=paper.ClubAccord;
            }
        }
        Console.WriteLine($"CROSSINGS paired=256 changed={flipped} residency={offerCount} participants={visits}");
    }
}
