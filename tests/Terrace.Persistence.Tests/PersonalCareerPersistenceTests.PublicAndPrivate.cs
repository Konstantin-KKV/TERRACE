using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Court_and_personal_signature_still_need_independent_receipts_in_a_combined_save()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.SetSignature("Сектор 12",true);
        var visit = sim.RegisterForCourt(sim.CourtCalendar().First());
        Assert.Equal(CourtResult.Completed,visit.Result);
        sim.SetSignature("Сектор 12",false);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            var copy = store.Load(path);
            Assert.Equal(visit, Assert.Single(copy.Career!.Sport!));
            Assert.Equal(world.PersonalBalance(Nikita),copy.PersonalBalance(Nikita));
            Assert.Equal(2,copy.Career.Names!.Count);
            Assert.Equal(copy.Characters[Nikita].Name,copy.Career.Signature(copy.Characters[Nikita]));
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(original)!;
                Assert.Equal(54,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"]=53);
            Reject((_,person) => person["Names"]![1]!["Public"]=true);
            Reject((_,person) => person.AsObject().Remove("Sport"));
            Reject((_,person) => person.AsObject().Remove("Names"));
        });
    }
}
