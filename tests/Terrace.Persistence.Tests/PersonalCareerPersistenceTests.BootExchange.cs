using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void Boot_exchange_needs_both_sorters_a_following_cup_and_real_debutants(bool collect,bool priorCup)
    {
        var g=EditorialRegister.Group(1219);
        var w=TwoLanguageTable(1219);
        var day=w.CurrentDate;
        var sim=CampaignSimulator.ForLivePilot(w);
        var editor=w.Career!.CharacterId;
        var cash=w.PersonalBalance(editor);
        var treasury=w.Organizations[g].Cash;
        var offer=sim.InterviewOffer(OralEdition.BootSizes)!;
        Assert.NotNull(offer);
        var page=sim.RecordInterview(offer);
        Assert.Equal(cash-3m-offer.Work.Cost,w.PersonalBalance(editor));
        Assert.Equal(treasury,w.Organizations[g].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(offer));
        Assert.Null(page.BootCollection(w));
        var all=w.Organizations[g].Members.Keys.ToArray();
        Assert.True(page.CanSort(w,g,day.AddDays(14),all));
        Assert.False(page.CanSort(w,g,day.AddDays(15),all));
        Assert.False(page.CanSort(w,g,day.AddDays(5),all.Where(id=>id!=page.Host).ToArray()));
        Assert.False(page.CanSort(w,g,day.AddDays(5),all.Where(id=>id!=page.Partner).ToArray()));
        sim.SetPersonalMode(false);
        void Play(CommunityEventKind kind,int n)
        {
            sim.ScheduleCommunityEvent(g,kind,CommunityEventScale.Local,day.AddDays(n),null);
            sim.AdvanceTo(day.AddDays(n));
            w=CoastsLoad(w);
            sim=CampaignSimulator.ForLivePilot(w);
        }
        if(priorCup) Play(CommunityEventKind.Tournament,4);
        var drive=sim.PreviewCommunityEvent(g,CommunityEventKind.Charity,CommunityEventScale.Local,day.AddDays(8));
        Assert.True(drive.SortingBoots);
        Assert.Equal(0,drive.ParcelsFromList);
        Assert.Equal(0,sim.PreviewCommunityEvent(g,CommunityEventKind.Tournament,CommunityEventScale.Local,day.AddDays(13)).PairsLent);
        if(collect)
        {
            Play(CommunityEventKind.Charity,8);
            Assert.Equal(18,page.BootCollection(w)!.Outcome!.Impact);
            Assert.False(page.CanSort(w,g,day.AddDays(12),all));
        }
        var preview=sim.PreviewCommunityEvent(g,CommunityEventKind.Tournament,CommunityEventScale.Local,day.AddDays(13));
        bool active=collect && !priorCup;
        Assert.Equal(active?2:0,preview.PairsLent);
        Assert.Equal(0,preview.RotationBonus);
        Assert.Equal(active?6:4,preview.EstimatedImpact);
        Assert.Equal(active?3:4,preview.ExpectedPlace);
        Assert.Equal(0,page.Contribution(w,CommunityEventKind.Tournament,day.AddDays(43),g,all));
        Assert.Equal(0,page.Contribution(w,CommunityEventKind.Culture,day.AddDays(13),g,all));
        Assert.Equal(0,page.Contribution(w,CommunityEventKind.Tournament,day.AddDays(13),g,
            all.Where(id=>id!=page.Host && id!=page.Partner).ToArray()));
        Play(CommunityEventKind.Tournament,13);
        var game=sim.CommunityEventsOf(g).Single(e=>e.EventDate==day.AddDays(13));
        Assert.Equal(CommunityEventCatalog.SchoolCourt,preview.Venue);
        Assert.Equal(preview.Venue,game.Venue);
        Assert.Equal(preview.EstimatedImpact,game.Outcome!.Impact);
        Assert.Equal(preview.ExpectedPlace,game.Outcome.TournamentPlace);
        var loan=page.Loan(w);
        Assert.Equal(active,loan!=null);
        Assert.Equal((active?2:collect?1:0),w.History.Count(e=>e.Type==OralLeaf.UseEvidence));
        Assert.Equal(0,sim.PreviewCommunityEvent(g,CommunityEventKind.Tournament,CommunityEventScale.Local,day.AddDays(18)).PairsLent);
        Assert.Single(w.Transactions,t=>t.Id==page.Payment && t.Amount==-3m);
        Assert.All(sim.CommunityEventsOf(g),item=>Assert.Single(w.Transactions,t=>t.Id==item.TransactionId && t.Amount==-item.Cost));
        Console.WriteLine($"VATRA BOOTS collection={collect} priorCup={priorCup} pairs={preview.PairsLent} place={game.Outcome.TournamentPlace} impact={game.Outcome.Impact}");
        if(!active)return;
        Assert.Equal(game.Id,loan!.Cup.Id);
        Assert.Equal(2,loan.Debutants.Length);
        Assert.DoesNotContain(page.Host,loan.Debutants);
        Assert.DoesNotContain(page.Partner!.Value,loan.Debutants);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(144,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=143);
            Reject(j=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==OralLeaf.UseEvidence)!["Type"]="Other");
            Reject(j=>j["CommunityEvents"]!.AsArray().Single(e=>e!["Id"]!.GetValue<Guid>()==game.Id.Value)!["Outcome"]!["Impact"]=77);
            Reject(j=>j["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==page.Payment)!["Amount"]=-2);
        });
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(loan.Debutants,page.Loan(w)!.Debutants);
        Assert.Equal(2,w.History.Count(h=>h.Type==OralLeaf.UseEvidence));
        Assert.Single(w.Career!.OralHistory!);
    }

    [Fact]
    public void Boot_exchange_cannot_be_issued_at_an_unrelated_print_table()
    {
        var w=TwoLanguageTable(1201);
        Assert.Null(CampaignSimulator.ForLivePilot(w).InterviewOffer(OralEdition.BootSizes));
    }
}
