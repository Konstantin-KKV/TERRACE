using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Paired campaigns fork at the same dated consultation, after the cooperative
// is seated. Both use the real schedule, NPC decisions and serialization.
internal static class SeatCampaign
{
    internal static void Run(string folder)
    {
        if (Directory.Exists(folder)) throw new ArgumentException("Supply an unused output directory.");
        Directory.CreateDirectory(folder);
        using var rows=new StreamWriter(Path.Combine(folder,"mandates.csv"));
        rows.WriteLine("seed,mandate,hearing,first,window,eligible,without,with,extra_reports,changed");
        var store=new JsonCampaignStore();
        int paired=0, changed=0, same=0, closed=0, excluded=0;
        var donor=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        var friend=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        for(int seed=0;seed<256;seed++)
        {
            var w=CivicPilot.Create(seed,AccessClimate.Volatile);
            var id=w.SelectedOrganizationId!.Value;
            var sim=CampaignSimulator.ForLivePilot(w);
            var handover=sim.FollowClubTransition(id,AccessClimate.Volatile);
            sim.AdvanceTo(handover.TransferOn);
            var seat=sim.SubmitTrust(sim.ConsultTrust(id,false)!);
            sim.RequestSupporterCredentials(id);
            sim.ConfirmMatchdayPlan(id,seat.Fixture,MatchdayPlanCatalog.HomeBanner);
            sim.BeginPersonalCareer(donor);
            sim.SubscribeTrust(seat.Minutes);
            sim.SetPersonalMode(false);
            sim.AdvanceTo(seat.Hearing());
            if (w.ClubTrust?.Ruling?.Decision!=TrustDecision.Seated) throw new InvalidOperationException("No seat");
            sim.RecruitMember(id,friend);
            sim.RequestSupporterCredentials(id);
            ClubTransition Law()=>sim.DomesticInstitutionOf(id)!;
            sim.AdvanceTo(Law().AccessReviews!.Single().DecisionOn);
            var first=Law().AccessReviews!.Single().Decision!;
            void Skip(string label)
            {
                rows.WriteLine($"{seed},,,{first.After},{label},false,,,,");
                excluded++;
            }
            if(first.After is AccessScope.Repealed or AccessScope.Suspended) { Skip("already open"); continue; }
            sim.AdvanceTo(first.EffectiveOn);
            var match=sim.NextBoycottFixture(id);
            if(match==null || first.RevisitOn is not {} revisit || revisit<=match.Date ||
                revisit>=match.Date.AddDays(365)) { Skip("no recent case"); continue; }
            var plan=sim.ConfirmMatchdayPlan(id,match.Id,MatchdayPlanCatalog.HomeBanner);
            if (!sim.ProposeBoycott(id).Approved) { Skip("no vote"); continue; }
            sim.AdvanceTo(revisit);
            var hearing=Law().AccessReviews!.Last();
            var paper=w.CivicOn(Law().CountryId,revisit)!;
            var prefix=$"{seed},{paper.Priority()},{revisit:yyyy-MM-dd},{first.After},paid protest";
            if (sim.AccessEvidence(id)?.Id!=plan.Id)
            {
                if (paper.Priority()==PublicPriority.Consultation)
                    throw new InvalidOperationException($"Unexpected refusal {seed}");
                rows.WriteLine(prefix+",false,,,,");
                closed++;
                continue;
            }
            paired++;
            var path=Path.Combine(folder,$"seat-{seed}.json.gz");
            store.Save(w,path,compress:true);
            var control=store.Load(path);
            var other=CampaignSimulator.ForLivePilot(control);
            var report=sim.SubmitAccessEvidence(id,plan.Id);
            if (report.Testimony==null || !control.Transactions.SequenceEqual(w.Transactions))
                throw new InvalidOperationException("Wrong filing channel");
            sim.AdvanceTo(hearing.DecisionOn);
            other.AdvanceTo(hearing.DecisionOn);
            var a=control.ClubTransitions.Single().AccessReviews!.Last().Decision!;
            var b=Law().AccessReviews!.Last().Decision!;
            if (a.Indicators with {Submissions=a.Indicators.Submissions+1}!=b.Indicators)
                throw new InvalidOperationException($"Mismatched attendance {seed}");
            var difference=a.After!=b.After;
            if(difference) changed++; else same++;
            rows.WriteLine(prefix+$",true,{a.After},{b.After},1,{difference}");
            sim.AdvanceTo(b.EffectiveOn);
            other.AdvanceTo(a.EffectiveOn);
            foreach (var (world,terms,name) in new[]{(control,a,"without"),(w,b,"with")})
            {
                var file=Path.Combine(folder,$"{name}-{seed}.json.gz");
                store.Save(world,file,compress:true);
                var copy=store.Load(file);
                if (copy.AccessOn(copy.ClubTransitions.Single(),copy.CurrentDate)!=terms.After ||
                    !world.History.Select(e=>e.Id).SequenceEqual(copy.History.Select(e=>e.Id)))
                    throw new InvalidOperationException("Changed outcome on load");
            }
        }
        Console.WriteLine($"SEAT CAMPAIGNS paired={paired} changed={changed} same={same} closed={closed} excluded={excluded}");
        if (paired==0 || closed==0 || same==0 || paired+closed+excluded!=256)
            throw new InvalidOperationException("Missing comparison");
    }
}
