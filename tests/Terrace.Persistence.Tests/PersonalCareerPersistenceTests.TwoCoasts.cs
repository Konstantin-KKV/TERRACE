using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState CoastsLoad(WorldState source)
    {
        WorldState? restored = null;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(source,path,compress:true);
            restored = store.Load(path);
            Assert.Equal(source.CoastAgreements,restored.CoastAgreements);
            Assert.Equal(source.Transactions,restored.Transactions);
        });
        return restored!;
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,false)]
    public void TwoCoasts_previously_issued_crossings_survive_a_pause_and_new_visits_stop(bool paid,bool withdraw)
    {
        var world = CivicPilot.Create(15,coast:CoastStart.Application);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,9,25));
        var reserve = world.Organizations[group].Cash;
        var proposal = sim.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        Assert.Equal(78m,proposal.Cost);
        Assert.Equal(14,proposal.BookingLeadDays);
        Assert.Equal(5,proposal.TravelDays);
        var project = sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var key = project.FixtureId;
        Assert.Equal(reserve-78m,world.Organizations[group].Cash);
        if (paid) sim.ConfirmMatchdayPlan(group,key,MatchdayPlanCatalog.InternationalRail);
        var opening = world.CoastAgreements.Single();
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var pending = world.CoastAgreements.Last();
        Assert.Equal(VisitorRule.Closed,pending.Entry);
        var stopped=sim.PreviewInternationalProgram(group,InternationalProgramKind.HostExchange);
        Assert.Equal(pending,stopped.Hold!.Source);
        Assert.Null(stopped.Hold.Reopening);
        Assert.Null(sim.PreviewInternationalProgram(group,InternationalProgramKind.NationalMatch).Hold);
        Assert.Null(world.CoastHoldAt(project.AgreedOn,proposal.Date));
        Assert.Equal(pending,world.CoastHoldAt(world.CurrentDate,proposal.Date)!.Source);
        Assert.Equal(DiplomaticContact.Strained,pending.Contact);
        Assert.Equal(opening,world.CoastOn(world.CurrentDate));
        Assert.Equal(new DateOnly(2026,10,8),pending.Effective);
        var restored = CoastsLoad(world);
        var run = CampaignSimulator.ForLivePilot(restored);
        var balance = restored.Organizations[group].Cash;
        if (!paid)
        {
            Assert.Equal(CoastAgreement.Notice,run.MatchdayPlanUnavailableReason(group,key,MatchdayPlanCatalog.InternationalRail));
            Assert.Throws<InvalidOperationException>(() => run.ConfirmMatchdayPlan(group,key,MatchdayPlanCatalog.InternationalRail));
            Assert.Equal(balance,restored.Organizations[group].Cash);
            run.BeginPersonalCareer(restored.Characters.Values.Single(c => c.Name == "Aida Karimova").Id);
            Assert.All(run.PersonalTripOffers(key),o => Assert.Equal(CoastAgreement.Notice,o.UnavailableReason));
            run.SetPersonalMode(false);
        }
        else if (withdraw)
        {
            var cancellation = run.CancelAwayTravel(group,key).Cancellation!;
            Assert.Equal(100m,cancellation.Refund);
            Assert.Equal(balance+cancellation.Refund,restored.Organizations[group].Cash);
            Assert.Throws<InvalidOperationException>(() => run.CancelAwayTravel(group,key));
        }
        run.AdvanceTo(proposal.Date);
        Assert.Equal(pending,restored.CoastOn(proposal.Date));
        var outcome = Assert.Single(restored.InternationalPrograms).Outcome!;
        Assert.Equal(paid && !withdraw ? 2 : 0,outcome.Participants.Count);
        Assert.Equal(CoastAgreement.Closed,run.PreviewInternationalProgram(group,InternationalProgramKind.HostExchange).UnavailableReason);
        Assert.Null(run.PreviewInternationalProgram(group,InternationalProgramKind.NationalMatch).UnavailableReason);
        if (paid && !withdraw)
            Assert.True(run.OrganizationRelationshipBetween(group,PilotWorldGeography.NorthportAssembly)!.Trust > 0);
        CoastsLoad(restored);
    }

    [Fact]
    public void TwoCoasts_one_issued_personal_ticket_is_not_a_group_right_or_a_diplomatic_score()
    {
        var world = CivicPilot.Create(15,coast:CoastStart.Application);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,9,25));
        var project = sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var funds = world.Organizations[group].Cash;
        sim.BeginPersonalCareer(world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id);
        sim.BookPersonalTrip(project.FixtureId,PersonalTravel.AwayExpress);
        Assert.Equal(funds,world.Organizations[group].Cash);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var restored = CoastsLoad(world);
        var resume = CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(CoastAgreement.Notice,resume.MatchdayPlanUnavailableReason(group,project.FixtureId,MatchdayPlanCatalog.InternationalRail));
        resume.AdvanceTo(new DateOnly(2026,10,9));
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(restored.Career!.Trips).Result);
        Assert.Empty(Assert.Single(restored.InternationalPrograms).Outcome!.Participants);
        Assert.Equal(0,restored.CoastVisits(new DateOnly(2026,10,1),new DateOnly(2027,10,1)));
        CoastsLoad(restored);
    }

    [Fact]
    public void TwoCoasts_paused_invitation_reopens_after_the_notice_with_actual_fees()
    {
        var world = CivicPilot.Create(56,coast:CoastStart.Suspended);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var count = world.Transactions.Count;
        var seq = world.IdentifierSequence;
        var old=world.CoastAgreements.Single();
        Assert.Null(sim.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).Hold!.Reopening);
        Assert.Equal(CoastAgreement.Frozen,sim.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad));
        Assert.Equal(count,world.Transactions.Count);
        Assert.Equal(seq,world.IdentifierSequence);
        sim.AdvanceTo(new DateOnly(2026,10,7));
        var notice=world.CoastAgreements.Last();
        Assert.Equal(old,sim.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).Hold!.Source);
        var loaded=CoastsLoad(world);
        var live=CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(notice,live.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).Hold!.Reopening);
        Assert.Null(loaded.CoastHoldAt(old.Issued,notice.Effective)!.Reopening);
        live.AdvanceTo(notice.Effective);
        Assert.Null(live.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).Hold);
        Assert.Equal(CoastAgreement.Frozen,sim.PreviewInternationalProgram(group,InternationalProgramKind.HostExchange).UnavailableReason);
        var restored = CoastsLoad(world);
        var run = CampaignSimulator.ForLivePilot(restored);
        run.AdvanceTo(new DateOnly(2026,10,8));
        var offer = run.PreviewInternationalProgram(group,InternationalProgramKind.HostExchange);
        Assert.Equal(52m,offer.Cost);
        Assert.Null(offer.UnavailableReason);
        var project = run.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        Assert.Equal(78m,project.Cost);
        var game = restored.Fixtures.Single(f => f.Id == project.FixtureId);
        Assert.Equal(new DateOnly(2026,10,22),game.Date);
        Assert.Equal(5,run.InternationalVisitBookingDays(project.FixtureId,group));
        run.AdvanceTo(game.Date.AddDays(-4));
        Assert.Equal(CoastAgreement.TooLate,run.MatchdayPlanUnavailableReason(group,game.Id,MatchdayPlanCatalog.InternationalRail));
        Assert.Equal(1,restored.Transactions.Count(t => t.Id == project.TransactionId && t.Amount == -78m));
        CoastsLoad(restored);
    }

    [Fact]
    public void TwoCoasts_enabled_terms_do_not_alter_legacy_quotes_or_national_friendly_rights()
    {
        foreach (var world in new[]{CampaignFactory.CreateNewCampaign(),CivicPilot.Create(2)})
        {
            var run = CampaignSimulator.ForLivePilot(world);
            var project = run.ArrangeInternationalProgram(world.SelectedOrganizationId!.Value,InternationalProgramKind.VisitAbroad);
            Assert.Equal(60m,project.Cost);
            Assert.Empty(CoastsLoad(world).CoastAgreements);
        }
        var active = CivicPilot.Create(2,coast:CoastStart.Partnership);
        var sim = CampaignSimulator.ForLivePilot(active);
        var group = active.SelectedOrganizationId!.Value;
        var visit = sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        Assert.Equal(60m,visit.Cost);
        var national = sim.ArrangeInternationalProgram(group,InternationalProgramKind.NationalMatch);
        Assert.Equal(25m,national.Cost);
        Assert.Equal(2,CoastsLoad(active).InternationalPrograms.Count);
    }

    [Fact]
    public void TwoCoasts_wrong_dates_forged_sources_and_underpaid_permits_fail_reload()
    {
        var world = CivicPilot.Create(15,coast:CoastStart.Application);
        var sim = CampaignSimulator.ForLivePilot(world);
        var order = sim.ArrangeInternationalProgram(world.SelectedOrganizationId!.Value,InternationalProgramKind.VisitAbroad);
        sim.AdvanceTo(new DateOnly(2026,10,1));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var data = File.ReadAllText(path);
            Assert.Equal(83,JsonNode.Parse(data)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonArray> mutate)
            {
                var node = JsonNode.Parse(data)!;
                mutate(node,node["CoastAgreements"]![1]!,node["History"]!.AsArray());
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_,_) => node["FormatVersion"] = 80);
            Reject((node,_,_) => node["CoastAgreements"] = null);
            Reject((_,entry,_) => entry["Effective"] = "2026-10-01");
            Reject((_,entry,_) => entry["CompletedExchanges"] = 15);
            Reject((_,entry,_) => entry["PartnerMandate"]!["Value"] = world.CoastAgreements.Last().OriginMandate.Value);
            Reject((_,_,history) => history.Single(h => h!["Type"]!.GetValue<string>() == "InternationalProgramAgreed")!
                ["RelatedEntityIds"]![4] = world.CoastAgreements.Last().Record.Value);
            Reject((node,_,_) =>
            {
                node["InternationalPrograms"]![0]!["Cost"] = 60;
                node["Transactions"]!.AsArray().Single(t => t!["Id"]!.GetValue<Guid>() == order.TransactionId)!["Amount"] = -60;
            });
        });
    }

    [Fact]
    public void TwoCoasts_fifty_years_diverge_and_keep_a_separate_history_from_sport()
    {
        var unique = new HashSet<string>();
        var context = new HashSet<DiplomaticContact>();
        var statuses = new HashSet<VisitorRule>();
        int separate = 0;
        foreach (var seed in new[]{0,7,23,99,2026})
        {
            var world = CivicPilot.Create(seed,coast:CoastStart.Application);
            var baseline = CivicPilot.Create(seed);
            var run = CampaignSimulator.ForLivePilot(world);
            var ordinary = CampaignSimulator.ForLivePilot(baseline);
            run.AdvanceTo(new DateOnly(2076,7,1));
            ordinary.AdvanceTo(world.CurrentDate);
            var series = world.CoastAgreements;
            Assert.Equal(51,series.Count);
            Assert.Equal(baseline.CivicLife,world.CivicLife);
            Assert.Equal(baseline.Transactions,world.Transactions);
            Assert.Equal(baseline.IdentifierSequence,world.IdentifierSequence);
            Assert.Equal(baseline.Relationships,world.Relationships);
            Assert.Equal(baseline.OrganizationRelationships,world.OrganizationRelationships);
            context.UnionWith(series.Select(r => r.Contact));
            statuses.UnionWith(series.Select(r => r.Entry));
            unique.Add(string.Join(",",series.Select(r => $"{r.Entry}/{r.ClubAccord}")));
            separate += series.Count(r => (r.Entry == VisitorRule.Closed) == r.ClubAccord);
            foreach (var year in new[]{10,25,50})
            {
                var sequence = series.Take(year+1).ToList();
                var changes = sequence.Zip(sequence.Skip(1)).ToList();
                static bool Open(CoastAgreement p) => p.ClubAccord && p.Entry != VisitorRule.Closed;
                var closed = sequence.Count(p => !Open(p));
                var reopened = changes.Count(p => !Open(p.First) && Open(p.Second));
                var levels = changes.Count(p => p.First.Contact != p.Second.Contact);
                Console.WriteLine($"COAST {seed} {year} {levels} {closed} {reopened} {sequence.Last().Contact} {sequence.Last().Entry} {sequence.Last().ClubAccord}");
            }
            if (seed == 99) CoastsLoad(world);
        }
        Assert.Equal(5,unique.Count);
        Assert.Equal(3,context.Count);
        Assert.Equal(3,statuses.Count);
        Assert.True(separate > 0);
    }
}
