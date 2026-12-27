using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void ExchangeReceipt_two_journeys_cannot_exchange_or_duplicate_paid_records()
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign();
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var visit=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad,
            InternationalExchangeCatalogue.BreakwaterUnion);
        var first=world.Fixtures.Single(f=>f.Id==visit.FixtureId);
        sim.AdvanceTo(first.Date.AddDays(-4));
        sim.ConfirmMatchdayPlan(group,first.Id,MatchdayPlanCatalog.InternationalRail);
        sim.AdvanceTo(first.Date);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var again=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad,
            PilotWorldGeography.NorthportAssembly);
        sim.AdvanceTo(world.Fixtures.Single(f=>f.Id==again.FixtureId).Date);
        WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var prior=store.Load(path);
            Assert.Equal(2,prior.InternationalPrograms.Count);
            Assert.Equal(2,prior.InternationalPrograms[0].Outcome!.Participants.Count);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                var rows=root["InternationalPrograms"]!.AsArray();
                change(root,rows[0]!,rows[1]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            JsonNode Record(JsonNode root,JsonNode id)=>root["History"]!.AsArray().Single(
                h=>h!["Id"]!.GetValue<string>()==id.GetValue<string>())!;
            Reject((_,a,b)=>a["AgreementHistoryId"]=b["AgreementHistoryId"]!.DeepClone());
            Reject((_,a,b)=>a["Outcome"]!["HistoryId"]=b["Outcome"]!["HistoryId"]!.DeepClone());
            Reject((root,a,b)=>Record(root,a["AgreementHistoryId"]!)["RelatedEntityIds"]![3]=b["TransactionId"]!.DeepClone());
            Reject((root,a,b)=>Record(root,a["Outcome"]!["HistoryId"]!)["RelatedEntityIds"]![3]=
                Record(root,b["Outcome"]!["HistoryId"]!)["RelatedEntityIds"]![3]!.DeepClone());
            Reject((root,a,b)=>Record(root,a["Outcome"]!["HistoryId"]!)["Date"]=b["AgreedOn"]!.DeepClone());
            Reject((root,_,_)=>root["InternationalPrograms"]!.AsArray().RemoveAt(1));
            Reject((root,a,_)=>root["Transactions"]!.AsArray().Single(tx=>
                tx!["Id"]!.GetValue<string>()==a["TransactionId"]!.GetValue<string>())!["Category"]="Other");
        });
    }
}
