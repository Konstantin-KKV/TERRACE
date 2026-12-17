using System.Text;
using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class EditorialRegisterTests
{
    private static byte[] Source(string key)
    {
        using var stream=typeof(EditorialRegister).Assembly.GetManifestResourceStream(
            $"Terrace.Core.Content.editors-{key}-v1.json")!;
        using var copy=new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [Theory]
    [InlineData("rhine",3,13,"3088ED695B7F76842746613F8B589547AB0FE28BDCDEB089CE73B9A3AA271755")]
    [InlineData("berezina",12,48,"B8BC98B2AF2BC27F55CEB171AEA96DEFB5300490E76741695158185BDFA5FD54")]
    public void Editorial_sources_hold_the_original_fictional_cohorts_and_verifiable_context(string key,int groups,int people,string digest)
    {
        var pack=EditorialRegister.Parse(Source(key));
        Assert.Equal(digest,pack.Digest);
        var w=CircuitStarts.CreateCountry(pack.Circuit,99,null);
        var sim=CampaignSimulator.ForLivePilot(w);
        var pilots=w.Organizations.Values.Where(o=>EditorialRegister.Context(w,o.Id)!=null).ToArray();
        Assert.Equal(groups,pilots.Length);
        Assert.Equal(people,pilots.Sum(o=>o.Members.Count));
        foreach(var org in pilots)
        {
            var c=EditorialRegister.Context(w,org.Id)!;
            Assert.Equal(c.Club,org.ClubId);
            Assert.Equal(c.City,w.Venues[w.Clubs[c.Club].HomeVenueId!.Value].CityId);
            Assert.All(c.History,h=>Assert.True(h.Published<=w.CurrentDate && h.Checked>=h.Published && h.En!=h.Ru));
            Assert.Equal(key=="rhine" ? new[]{"de"} : new[]{"be","ru"},c.Languages);
            if(c.SharesCosts)
            {
                var declarations=org.Members.Keys.Select(id=>FleetbogenPress.Declared(w,org.Id,id)).ToArray();
                Assert.DoesNotContain(null,declarations);
                Assert.Contains(declarations,d=>d!.Advertising);
                Assert.Contains(declarations,d=>!d!.Advertising);
                Assert.Contains(declarations,d=>d!.SharedHall);
                Assert.Contains(declarations,d=>!d!.SharedHall);
                Assert.Contains(declarations,d=>d!.TicketAppeal);
                Assert.Contains(declarations,d=>!d!.TicketAppeal);
                Assert.Empty(sim.EditorialStatements(org.Id));
            }
            else
            {
                var opinions=sim.EditorialStatements(org.Id);
                Assert.Equal(4,opinions.Count);
                Assert.True(opinions.Select(o=>o.Voice).Distinct().Count()>1);
                Assert.All(org.Members.Keys,id=>Assert.Null(FleetbogenPress.Declared(w,org.Id,id)));
            }
        }
        var first=pilots[0];
        first.Members.Remove(first.Members.Keys.First());
        Assert.Throws<InvalidDataException>(()=>EditorialRegister.VerifyOpening(w,CircuitRegister.For(pack.Circuit)));
    }

    [Fact]
    public void Editorial_sources_reject_corrupt_or_unattributed_claims_and_missing_opinions()
    {
        var original=Source("rhine");
        foreach(var edit in new Action<JsonObject>[]
        {
            j=>j["history"]![1]!["checked"]="2020-07-14",
            j=>j["history"]![0]!["published"]="2026-07-12",
            j=>j["history"]![1]!["scope"]="current_members",
            j=>j["history"]![0]!["confidence"]="guessed",
            j=>j["history"]![0]!["url"]="file:///reference",
            j=>j["history"]![0]!["en"]="",
            j=>j["history"]![0]!["outlet"]="FC St. Pauli",
            j=>j["fictional"]![0]!["print"]![0]!.AsObject().Remove("sharedHall"),
            j=>j["fictional"]![0]!["print"]![0]!["citizenship"]="de",
            j=>j["fictional"]![0]!["print"]![0]!["Advertising"]=true,
            j=>j["fictional"]![0]!["city"]=Guid.Empty,
            j=>j["fictional"]![1]!["slot"]=227,
            j=>j["languages"]!.AsArray().Add("de")
        })
        {
            var doc=JsonNode.Parse(original)!.AsObject();
            edit(doc);
            Assert.Throws<InvalidDataException>(()=>EditorialRegister.Parse(Encoding.UTF8.GetBytes(doc.ToJsonString())));
        }
    }
}
