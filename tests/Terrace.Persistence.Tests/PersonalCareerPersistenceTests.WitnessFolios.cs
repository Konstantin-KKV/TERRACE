using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Witness_folio_uses_one_meeting_and_gives_credit_to_the_editor(bool edit)
    {
        var (w,sim,q)=SecondWitnessPage(true);
        sim.FileWitnessPage(sim.WitnessInvitation()!,true);
        Assert.Null(sim.FolioOffer());
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        var offer=sim.FolioOffer()!;
        Assert.NotNull(offer);
        Assert.Equal(offer,CampaignSimulator.ForLivePilot(CoastsLoad(w)).FolioOffer());
        if(edit && Environment.GetEnvironmentVariable("TERRACE_QA_FOLIO_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,"folio.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        var c=w.Career!;
        Assert.Throws<InvalidOperationException>(()=>sim.BindWitnessFolio(offer with {Second=offer.First},edit));
        var prior=sim.ReadContactBook(Mikhail,q.Reader)!;
        var count=c.Commitments.Count;
        var ledger=w.Transactions.ToArray();
        var folio=sim.BindWitnessFolio(offer,edit);
        Assert.Equal(edit?Mikhail:q.Reader,folio.Editor);
        var receipt=folio.Entry(c);
        Assert.Equal(offer.Hours-(edit?3:2),sim.PersonalFreeHours(w.CurrentDate));
        Assert.Equal(count+1,c.Commitments.Count);
        Assert.Equal(receipt.Id,c.Commitments[^1].RecordId);
        Assert.Equal(ledger,w.Transactions);
        var book=sim.ReadContactBook(Mikhail,q.Reader)!;
        Assert.Equal(prior.Cooperation+1,book.Cooperation);
        Assert.Equal(prior.Familiarity+1,book.Familiarity);
        Assert.Equal(prior.RespectGiven+(edit?0:1),book.RespectGiven);
        Assert.Equal(prior.RespectReceived+(edit?1:0),book.RespectReceived);
        Assert.Equal(prior.Trust+(edit?10:13),book.Trust);
        Assert.Null(sim.FolioOffer());
        Assert.Throws<InvalidOperationException>(()=>sim.BindWitnessFolio(offer,!edit));
        Assert.Contains(sim.PersonalHistory(Mikhail),e=>e.Id==receipt.Id && e.RestrictedTo is {Count:0});
        Assert.Null(sim.PublishedNewsItem(offer.Circle,receipt.Id));
        Assert.DoesNotContain(w.History,h=>h.Description.Contains("Back again."));
        Assert.Empty(sim.PersonalHistory(q.Reader));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            Assert.Equal(203,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["Folios"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=202);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("Folios"));
            Reject((s,_)=>s["PersonalCareer"]!["Commitments"]!.AsArray().Last()!["Hours"]=edit?2:3);
            Reject((_,f)=>f["First"]!["Value"]=folio.Second.Value);
            Reject((_,f)=>f["Day"]="2026-08-09");
            Reject((_,f)=>f["Editor"]!["Value"]=(edit?q.Reader:Mikhail).Value);
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Id"]!.GetValue<Guid>()==receipt.Id.Value)!["RestrictedTo"]=null);
        });
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Null(sim.FolioOffer());
        var next=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(next.Id,PersonalTravel.AwayExpress);
        sim.AdvanceTo(next.Date.AddDays(1));
        Assert.Equal(receipt.Id,sim.AccountInvitation()?.Contact);
        sim.AdvanceTo(w.CurrentDate.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(folio,Assert.Single(w.Career!.Folios!));
        Assert.Contains(CampaignSimulator.ForLivePilot(w).ReadContactBook(Mikhail,q.Reader)!.Sources,
            s=>s.Source==receipt.Id && s.Worked);
    }

    [Theory]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Witness_folio_requires_two_signatures_and_a_mutually_free_day(bool first,bool last)
    {
        var (w,sim,q)=SecondWitnessPage(first);
        sim.FileWitnessPage(sim.WitnessInvitation()!,last);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        if(!first || !last) { Assert.Null(sim.FolioOffer()); return; }
        var offer=sim.FolioOffer()!;
        Assert.NotNull(offer);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,offer.Circle,q.Reader);
        Assert.Null(sim.FolioOffer());
        Assert.Throws<InvalidOperationException>(()=>sim.BindWitnessFolio(offer,true));
        sim.AdvanceTo(offer.Until.AddDays(1));
        Assert.Null(sim.FolioOffer());
        Assert.Null(w.Career!.Folios);
    }
}
