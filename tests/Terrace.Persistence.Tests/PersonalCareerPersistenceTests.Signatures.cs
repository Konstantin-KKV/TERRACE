using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Stamp_earns_a_choice_and_byline_survives_withdrawn_consent_before_publication()
    {
        var (world, sim, game) = ReportStart(false);
        var career = world.Career!;
        var person = world.Characters[career.CharacterId];
        Assert.Empty(Nameplate.Earned(world,career));
        Assert.Throws<InvalidOperationException>(() => sim.SetSignature("Front Row",true,NameOrigin.Stand,career.StartedId));
        sim.AdvanceTo(game.Date.AddDays(1));
        var stamp = Assert.Single(Nameplate.Earned(world,career));
        var before = world.PersonalBalance(person.Id);
        var hours = sim.PreviewDispatch(game.Id,PressDesk.InTheEnd);
        Assert.Null(career.CurrentName);
        sim.SetSignature(stamp.Russian,true,stamp.Origin,stamp.Source);
        Assert.Equal(hours,sim.PreviewDispatch(game.Id,PressDesk.InTheEnd));
        Assert.Equal(before,world.PersonalBalance(person.Id));
        var draft = sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"После свистка сектор ещё пел.");
        Assert.Equal(stamp.Russian,draft.Byline);
        sim.SetSignature(stamp.Russian,false,stamp.Origin,stamp.Source);
        Assert.Equal(person.Name,career.Signature(person));
        Assert.Equal(2,sim.PersonalHistory(person.Id).Count(e => e.Type == Nameplate.Evidence));
        Assert.DoesNotContain(sim.PersonalHistory(Mikhail),e => e.Type == Nameplate.Evidence);
        Assert.All(world.History.Where(e => e.Type == Nameplate.Evidence), e => Assert.Empty(e.RestrictedTo!));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var copy = store.Load(path);
            var reporter = new CampaignSimulator(copy);
            reporter.PublishDispatch(game.Id);
            var offer = Nameplate.Earned(copy,copy.Career!).Single(o => o.Origin == NameOrigin.Reporter);
            reporter.SetSignature(offer.English,true,offer.Origin,offer.Source);
            reporter.SetSignature("Ёж-42",false);
            store.Save(copy,path,compress:true);
            var reloaded = store.Load(path);
            var records = reloaded.Career!;
            Assert.Equal(4,records.Names!.Count);
            Assert.Equal(person.Id,records.CharacterId);
            Assert.Equal(person.Name,records.Signature(person));
            Assert.Equal(stamp.Russian,Assert.Single(records.Press!.Reports).Byline);
            Assert.Equal(person.Name,reloaded.Characters[person.Id].Name);
            Assert.Equal("Ёж-42",records.CurrentName!.Nickname);
        });
    }

    [Fact]
    public void Private_name_cannot_impersonate_a_record_or_take_another_person_s_evidence()
    {
        var (world,sim,game) = ReportStart(true);
        foreach (var value in new[] {"", " <bad>", "a\u202Eb", "\n", new string('b',27), "...."})
            Assert.Throws<InvalidOperationException>(() => sim.SetSignature(value,true));
        Assert.Null(world.Career!.Names);
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.SetSignature("Hidden",false));
        sim.SetPersonalMode(true);
        sim.SetSignature("Sparrow",false);
        sim.AdvanceTo(game.Date);
        var offer = Nameplate.Earned(world,world.Career).Single();
        Assert.Throws<InvalidOperationException>(() => sim.SetSignature("Something else",true,offer.Origin,offer.Source));
        Assert.Throws<InvalidOperationException>(() => sim.SetSignature(offer.English,true,offer.Origin,world.Career.StartedId));
        sim.SetSignature(offer.English,true,offer.Origin,offer.Source);
        sim.SetSignature("",false);
        Assert.Equal(3,world.Career.Names!.Count);
        Assert.Equal(world.Characters[Mikhail].Name,world.Career.Signature(world.Characters[Mikhail]));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            Assert.Equal(3,store.Load(path).Career!.Names!.Count);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(original)!;
                Assert.Equal(53,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["Names"]![1]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"]=52);
            Reject((root,_) => root["PersonalCareer"]!.AsObject().Remove("Names"));
            Reject((_,n) => n["Source"]=null);
            Reject((_,n) => n["Sequence"]=0);
            Reject((_,n) => n["Public"]=false);
            Reject((_,n) => n["From"]="2026-07-01");
            Reject((_,n) => n["Nickname"]="Changed");
            Reject((root,_) => root["History"]!.AsArray().First(e => e!["Type"]!.GetValue<string>()==Nameplate.Evidence)!["RestrictedTo"]=null);
        });
    }
}
