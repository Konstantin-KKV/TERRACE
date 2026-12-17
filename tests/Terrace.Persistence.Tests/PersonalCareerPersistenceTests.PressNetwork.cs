using System.Diagnostics;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Circuit_network_needs_eyewitnesses_and_creates_new_links_without_a_player_request()
    {
        var world=CircuitStarts.CreateLinked(99,EditorialRegister.Group(105));
        var player=world.SelectedOrganizationId!.Value;
        var start=world.CurrentDate;
        var clock=Stopwatch.StartNew();
        var output=Environment.GetEnvironmentVariable("TERRACE_QA_NETWORK_OUT");
        int[] years=string.IsNullOrEmpty(output) ? [2] : [2,5,10,25,50];
        if(!string.IsNullOrEmpty(output)) Assert.True(Path.IsPathFullyQualified(output) && Directory.Exists(output));
        foreach(int y in years)
        {
            var game=CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(new DateOnly(start.Year+y,7,31));
            var issues=world.TwinEditions.Where(i=>i.Origins!=null).ToArray();
            var pairs=issues.GroupBy(i=>(i.Home.Group,i.Guest.Group)).ToList();
            var fresh=pairs.Count(p=>p.First().Booked.Year>start.Year+y/2);
            var held=issues.Where(i=>i.Result==ReadingResult.Exchanged).ToArray();
            var repeated=pairs.Count(p=>p.Count(e=>e.Result==ReadingResult.Exchanged)>1);
            string measure=$"CIRCUIT_POST y={y} agreements={issues.Length} held={held.Length} titles={held.Count(i=>i.Announced)} pairs={pairs.Count} late={fresh} returning={repeated} fixtures={world.Fixtures.Count} ms={clock.ElapsedMilliseconds}";
            Console.WriteLine(measure);
            if(!string.IsNullOrEmpty(output))
            {
                string log=Path.Combine(output,$"year-{y}.txt");
                Assert.False(File.Exists(log)); File.WriteAllText(log,measure);
            }
            Assert.NotEmpty(held);
            var seen=game.VisibleHistory(player).Select(h=>h.Id).ToHashSet();
            Assert.All(issues,issue=>
            {
                Assert.NotEqual(player,issue.Home.Group);
                Assert.NotEqual(player,issue.Guest.Group);
                Assert.NotNull(world.RegisterFor(world.Organizations[issue.Home.Group].ClubId));
                Assert.NotNull(world.RegisterFor(world.Organizations[issue.Guest.Group].ClubId));
                Assert.NotEqual(world.CountryOf(world.Organizations[issue.Home.Group].ClubId)!.Id,
                    world.CountryOf(world.Organizations[issue.Guest.Group].ClubId)!.Id);
                Assert.DoesNotContain(issue.Agreement,seen);
                Assert.DoesNotContain(issue.Receipt!.Value,seen);
            });
            Assert.True(fresh>0,measure);
            if(y>=5) Assert.Contains(held,i=>i.Announced);
            Assert.True(repeated>0,measure);
            if(y==5 && !string.IsNullOrEmpty(output))
            {
                string slot=Path.Combine(output,"network.json");
                Assert.False(File.Exists(slot));
                new JsonCampaignStore().Save(world,slot,compress:true);
            }
            var restored=CoastsLoad(world);
            Assert.Equal(world.TwinEditions,restored.TwinEditions);
            world=restored;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Circuit_offers_show_only_installed_associations(bool linked)
    {
        var world=linked ? CircuitStarts.CreateLinked(99,EditorialRegister.Group(105))
            : CircuitStarts.CreateCountry(CircuitStarts.Serbia,99,EditorialRegister.Group(105));
        var game=CampaignSimulator.ForLivePilot(world);
        var g=world.SelectedOrganizationId!.Value;
        Assert.Empty(game.InternationalExchangePartners(g));
        Assert.Equal(linked,game.EditionPartners(g).Any());
        Assert.All(game.EditionPartners(g),id=>Assert.Equal(CircuitStarts.Germany,
            world.RegisterFor(world.Organizations[id].ClubId)!.Key));
        var sequence=world.IdentifierSequence;
        foreach(var kind in new[]{InternationalProgramKind.HostExchange,InternationalProgramKind.VisitAbroad,InternationalProgramKind.NationalMatch})
        {
            var offer=game.PreviewInternationalProgram(g,kind);
            Assert.NotNull(offer.UnavailableReason);
            Assert.Empty(offer.Destination);
            Assert.Throws<InvalidOperationException>(()=>game.ArrangeInternationalProgram(g,kind));
        }
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Empty(world.InternationalPrograms);
    }

    [Fact]
    public void Circuit_network_rechecks_the_reporter_and_the_public_notice_on_load()
    {
        var world=CircuitStarts.CreateLinked(99,EditorialRegister.Group(105));
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2027,7,31));
        var issue=Assert.Single(world.TwinEditions);
        Assert.NotNull(issue.Origins);
        Assert.Equal(PressCredit.Shared,issue.Credit);
        Assert.True(issue.Announced);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(136,j["FormatVersion"]!.GetValue<int>());
                change(j,j["TwinEditions"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=135);
            Reject((_,q)=>q["Origins"]=null);
            Reject((_,q)=>q["Origins"]!["Guest"]=q["Origins"]!["Home"]!.DeepClone());
        });
    }
}
