using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(301,IndexStyle.Country,IndexStyle.Artwork)]
    [InlineData(309,IndexStyle.Artwork,IndexStyle.Country)]
    [InlineData(301,IndexStyle.Country,IndexStyle.Type)]
    public void Imprint_editions_require_one_vote_and_a_single_publication_per_group_year(
        int slot,IndexStyle refused,IndexStyle printed)
    {
        var g=Charter(slot).Group;
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        Assert.Null(CampaignSimulator.ForLivePilot(w).YearbookProposal(g,printed));
        w=CompactVote(w,StandMotion.Archive);
        var position=w.Compact(g);
        var cash=w.Organizations[g].Cash;
        var sim=CampaignSimulator.ForLivePilot(w);
        var rejected=sim.YearbookProposal(g,refused)!;
        Assert.False(rejected.Accepted());
        Assert.Equal(2,rejected.Support);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideYearbook(rejected with {Support=4}));
        sim.DecideYearbook(rejected);
        Assert.Null(sim.YearbookProposal(g,refused));
        Assert.Equal(cash,w.Organizations[g].Cash);
        Assert.Empty(w.Transactions.Where(t=>t.Category==YearbookImprint.Account));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var proposal=sim.YearbookProposal(g,printed)!;
        Assert.Equal(4,proposal.Support);
        var result=sim.DecideYearbook(proposal);
        Assert.Equal(proposal.Invoice(result.Payment!.Value),Assert.Single(w.Transactions,t=>t.Category==YearbookImprint.Account));
        Assert.Equal(cash-12,w.Organizations[g].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideYearbook(proposal));
        Assert.Equal(position,w.Compact(g));
        Assert.Null(sim.HistoryTextFor(result.Entry().Id,Charter(302).Group));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(result,w.GroupEdition(g,2026));
        var editionTotals=SupporterYearbook.ForGroup(w,g).Review(2026);
        Assert.Equal(1,editionTotals.Publications);
        Assert.Equal(47m,editionTotals.Expenses);
        Assert.All(Enum.GetValues<IndexStyle>(),style=>Assert.Null(sim.YearbookProposal(g,style)));
        sim.BeginPersonalCareer(Charter(slot).Founder(1));
        Assert.Equal(0,SupporterYearbook.ForCareer(w,Charter(slot).Founder(1)).Review(2026).Publications);
        sim.SetPersonalMark(SymbolRegistry.StateFlag,SymbolContext.Yearbook,-2);
        Assert.Equal(result,CoastsLoad(w).GroupEdition(g,2026));
        Assert.Empty(w.MotifReviews);
    }

    [Fact]
    public void Imprint_hearing_cannot_spend_without_funds_or_project_last_year_into_the_next()
    {
        var g=Charter(309).Group;
        var w=CompactVote(CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g),StandMotion.Archive);
        var sim=CampaignSimulator.ForLivePilot(w);
        var proposal=sim.YearbookProposal(g,IndexStyle.Country)!;
        var before=w.Organizations[g];
        w.Organizations[g]=before with {Cash=11};
        Assert.Throws<InvalidOperationException>(()=>sim.DecideYearbook(proposal));
        Assert.Empty(w.Imprints);
        w.Organizations[g]=before;
        var bound=sim.DecideYearbook(proposal);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(bound,w.GroupEdition(g,2026));
        Assert.Null(w.GroupEdition(g,2027));
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Country));
        w=CompactVote(w,StandMotion.Archive);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.DecideYearbook(sim.YearbookProposal(g,IndexStyle.Type)!);
        w=CoastsLoad(w);
        Assert.Equal(2,w.Imprints.Count);
        var annual=SupporterYearbook.ForGroup(w,g);
        Assert.Equal(1,annual.Review(2026).Publications);
        Assert.Equal(1,annual.Review(2027).Publications);
    }

    [Fact]
    public void Imprint_rejects_reused_issues_exposed_votes_and_forged_charges()
    {
        var g=Charter(301).Group;
        var w=CompactVote(CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g),StandMotion.Archive);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.DecideYearbook(sim.YearbookProposal(g,IndexStyle.Artwork)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            foreach(var edit in new Action<JsonObject>[]
            {
                j=>j["FormatVersion"]=121,
                j=>j.Remove("Imprints"),
                j=>j["Imprints"]![0]!["Support"]=2,
                j=>j["Imprints"]![0]!["Style"]=0,
                j=>j["Imprints"]![0]!["Payment"]=null,
                j=>j["Imprints"]!.AsArray().Add(j["Imprints"]![0]!.DeepClone()),
                j=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==YearbookImprint.Evidence)!["RestrictedTo"]=null,
                j=>j["Transactions"]!.AsArray().First(h=>h!["Category"]!.GetValue<string>()==YearbookImprint.Account)!["Amount"]=-1
            })
            {
                var j=JsonNode.Parse(original)!.AsObject();
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
