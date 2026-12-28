using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Game,StandDesign Design,Fixture Next,HarbourCharter Offer)
        PortEvidence(bool appeal,int seed=99,bool tickets=false)
    {
        var (world,game,design,next)=Hearing(seed);
        var home=world.Fixtures.Single(f=>f.HomeClubId==next.HomeClubId && f.Kind==FootballFixtureKind.Club &&
            f.Date==new DateOnly(2026,7,10));
        ResolveMandate(world,game,!appeal);
        game.SetPersonalMode(true);
        game.SetSupporterIdentity(new(["A","B"],["West","East"],["English","Русский"],"Red coat"));
        game.DescribeSelf(SelfDescription.Blank with {Ethnicity="Quay family", Cultures=["Quays","Valley"],
            Politics=PoliticalLife.Undecided, SharePolitics=false});
        game.SetPersonalMode(false);
        var art=design.Latest.HistoryId;
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,MotifMotion.Submit)!);
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,appeal ? MotifMotion.Civic : MotifMotion.Programme)!);
        if (tickets) game.ConfirmMatchdayPlan(PrintGroup,home.Id,MatchdayPlanCatalog.HomeBanner);
        game.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        Assert.Null(game.PortApplication(PrintGroup,art));
        game.AdvanceTo(home.Date);
        var offer=game.PortApplication(PrintGroup,art);
        Assert.NotNull(offer);
        Assert.Equal(appeal,offer.SupporterSeat);
        Assert.Equal(HarbourCharter.Port,offer.City);
        Assert.Equal(world.GroundIdOf(home),offer.Ground);
        return (world,game,design,next,offer);
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void PortCharter_separates_municipal_registration_from_football_clearance_and_reviews_actual_use(bool seat,bool file)
    {
        var (world,game,design,next,offer)=PortEvidence(seat);
        var first=world.Choreographies.Single(c=>c.OrganizationId==PrintGroup);
        var mandate=world.Decision(PrintGroup)!;
        var views=world.CharacterBeliefs.ToArray();
        var days=game.EstimateStandDesign(design.Id,1).PreparationDays;
        var paid=world.Organizations[PrintGroup].Cash;
        var original=world.RegisterFor(offer.Club)!.AssociationOn(offer.Club,world.CurrentDate)!;
        Assert.Equal(original.Id,offer.Union);
        Assert.Equal(days+1,first.Design!.PreparationDays);
        Assert.Throws<InvalidOperationException>(()=>game.FilePortApplication(offer with {Union=Guid.NewGuid()}));
        if (file)
        {
            game.FilePortApplication(offer);
            Assert.Throws<InvalidOperationException>(()=>game.FilePortApplication(offer));
            Assert.Equal(HarbourStage.Filed,world.Harbour!.On(world,offer.Filed));
            Assert.Null(offer.On(world,offer.FootballDay()));
        }
        Assert.Equal(paid,world.Organizations[PrintGroup].Cash);
        game.HoldMotifVote(game.ProposeMotif(design.Id,1,next.Id,MotifMotion.Submit)!);
        var cultural=game.ProposeMotif(design.Id,1,next.Id,MotifMotion.Programme)!;
        game.HoldMotifVote(cultural);
        Assert.Equal(1,world.ProgrammeDays(cultural,world.CurrentDate));
        game.AdvanceTo(offer.MunicipalDay());
        if (file) Assert.Equal(HarbourStage.Delegated,offer.On(world,world.CurrentDate));
        Assert.Equal(1,world.ProgrammeDays(cultural,world.CurrentDate));
        game.AdvanceTo(offer.FootballDay());
        Assert.Equal(file?0:1,world.ProgrammeDays(cultural,world.CurrentDate));
        Assert.Equal(1,world.ProgrammeDays(cultural with {Motion=MotifMotion.Civic},world.CurrentDate));
        Assert.Equal(1,world.ProgrammeDays(cultural with {Artwork=EventId.New()},world.CurrentDate));
        game.AdvanceTo(next.Date.AddDays(-days));
        string layout=StandDesignCatalog.LayoutIdFor(design.Id,1);
        if (file)
        {
            Assert.Null(game.ChoreographyUnavailableReason(PrintGroup,next.Id,layout));
            game.ConfirmChoreography(PrintGroup,next.Id,layout);
            var repeat=world.Choreographies.Single(c=>c.FixtureId==next.Id && c.OrganizationId==PrintGroup);
            Assert.Equal(days,repeat.Design!.PreparationDays);
            Assert.Equal(first.Cost,repeat.Cost);
        }
        else
        {
            Assert.Equal(CampaignSimulator.LocalDeadline,game.ChoreographyUnavailableReason(PrintGroup,next.Id,layout));
            Assert.Throws<InvalidOperationException>(()=>game.ConfirmChoreography(PrintGroup,next.Id,layout));
        }
        game.AdvanceTo(offer.ReviewDay());
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            Assert.Equal(file?99:98,(int)JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!);
            Assert.Equal(file?4:0,restored.History.Count(e=>e.Type==HarbourCharter.Evidence));
            Assert.Equal(new[]{"A","B"},restored.Career!.Identity!.Citizenships);
            Assert.Equal(new[]{"West","East"},restored.Career.Identity.Ancestries);
            Assert.Equal("Quay family",restored.Career.CurrentDescription!.Ethnicity);
            Assert.Equal(new[]{"Quays","Valley"},restored.Career.CurrentDescription.Cultures);
            Assert.Equal(PoliticalLife.Undecided,restored.Career.CurrentDescription.Politics);
            Assert.False(restored.Career.CurrentDescription.SharePolitics);
            Assert.DoesNotContain(restored.History.Where(h=>h.Type==HarbourCharter.Evidence),
                h=>h.Description.Contains("Quay family"));
            Assert.Equal(views,restored.CharacterBeliefs.Where(b=>views.Any(v=>v.CharacterId==b.CharacterId)));
            Assert.Equal(original,restored.RegisterFor(offer.Club)!.AssociationOn(offer.Club,restored.CurrentDate));
            Assert.Equal(mandate.Id,restored.Decision(PrintGroup)!.Id);
            Assert.Equal(first.Design,restored.Choreographies.Single(c=>c.Id==first.Id).Design);
            if (!file) { Assert.Null(restored.Harbour); return; }
            Assert.Equal(offer,restored.Harbour);
            Assert.Null(offer.On(restored,offer.Filed.AddDays(-1)));
            Assert.Equal(HarbourStage.Delegated,offer.On(restored,offer.MunicipalDay()));
            Assert.Equal(HarbourStage.Recognized,offer.On(restored,offer.FootballDay()));
            Assert.Equal(HarbourStage.Retained,offer.On(restored,restored.CurrentDate));
        });
    }

    [Fact]
    public void PortCharter_rejects_stale_applications_and_forged_records_and_returns_unused_powers()
    {
        var (world,game,design,_,stale)=PortEvidence(true);
        game.AdvanceTo(stale.Filed.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>game.FilePortApplication(stale));
        game.SetPersonalMode(true);
        Assert.Null(game.PortApplication(PrintGroup,design.Latest.HistoryId));
        game.SetPersonalMode(false);
        var file=game.PortApplication(PrintGroup,design.Latest.HistoryId)!;
        game.FilePortApplication(file);
        game.AdvanceTo(file.ReviewDay());
        Assert.Equal(HarbourStage.Returned,file.On(world,world.CurrentDate));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(file,store.Load(path).Harbour);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=98,
                x=>x["Harbour"]=null,
                x=>x["Harbour"]!["Filed"]="2026-07-12",
                x=>x["Harbour"]!["Region"]=Guid.NewGuid(),
                x=>x["Harbour"]!["Union"]=Guid.NewGuid(),
                x=>x["Harbour"]!["SupporterSeat"]=false,
                x=>x["History"]!.AsArray().First(e=>(string?)e!["Type"]==HarbourCharter.Evidence)!["RestrictedTo"]=null,
                x=>x["History"]!.AsArray().Last(e=>(string?)e!["Type"]==HarbourCharter.Evidence)!["Description"]="Renewed"
            })
            {
                var copy=json.DeepClone();
                corrupt(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PortCharter_a_delegate_can_document_an_amended_edition_but_cannot_shorten_its_deadline(bool seat)
    {
        var (world,game,design,next,offer)=PortEvidence(seat);
        game.FilePortApplication(offer);
        game.AdvanceTo(offer.FootballDay());
        var layers=design.Latest.Layers;
        var edited=game.SaveStandDesign(PrintGroup,design.Id,design.Name,StandSurface.LowerId,
            [layers[0],layers[1] with {Row=1}]);
        game.HoldMotifVote(game.ProposeMotif(edited.Id,2,next.Id,MotifMotion.Submit)!);
        game.HoldMotifVote(game.ProposeMotif(edited.Id,2,next.Id,MotifMotion.Programme)!);
        game.ConfirmChoreography(PrintGroup,next.Id,StandDesignCatalog.LayoutIdFor(edited.Id,2));
        var order=world.Choreographies.Single(o=>o.FixtureId==next.Id && o.OrganizationId==PrintGroup);
        Assert.Equal(game.EstimateStandDesign(edited.Id,2).PreparationDays+1,order.Design!.PreparationDays);
        game.AdvanceTo(offer.ReviewDay().AddYears(4));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            Assert.Equal(seat ? HarbourStage.Retained : HarbourStage.Returned,offer.On(restored,restored.CurrentDate));
            var evidence=restored.History.Last(h=>h.Type==HarbourCharter.Evidence);
            Assert.Equal(seat,evidence.RelatedEntityIds.Contains(restored.Choreographies.Single(o=>o.Id==order.Id).Outcome!.HistoryId.Value));
            var country=restored.Cities[offer.City].CountryId;
            Assert.Equal("symbol/serrandia-01",SymbolRegistry.Official(country,offer.Filed)!.Id);
            Assert.Equal("symbol/serrandia-02",SymbolRegistry.Official(country,restored.CurrentDate)!.Id);
            Assert.Equal("symbol/union-ports-01",SymbolRegistry.Union(offer.Union,restored.CurrentDate)!.Id);
            Assert.Equal(offer.Ground,restored.GroundIdOf(restored.Fixtures.Single(f=>f.Id==next.Id)));
            Assert.Equal(new[]{"A","B"},restored.Career!.Identity!.Citizenships);
            Assert.Equal(4,restored.History.Count(e=>e.Type==HarbourCharter.Evidence));
        });
    }

    [Theory]
    [InlineData(7,true)]
    [InlineData(7,false)]
    [InlineData(23,true)]
    [InlineData(23,false)]
    [InlineData(99,true)]
    [InlineData(99,false)]
    public void PortCharter_reloads_distinct_histories_and_issuers_at_five_and_ten_years(int seed,bool use)
    {
        var (world,game,design,next,offer)=PortEvidence(true,seed);
        var original=world.Choreographies.Single(c=>c.OrganizationId==PrintGroup);
        var oldHistory=original.Outcome!.HistoryId;
        game.FilePortApplication(offer);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            void Resume()
            {
                store.Save(world,path);
                world=store.Load(path);
                game=CampaignSimulator.ForLivePilot(world);
                Assert.Equal(offer,world.Harbour);
                Assert.Equal(oldHistory,world.Choreographies.Single(c=>c.Id==original.Id).Outcome!.HistoryId);
                Assert.Equal(offer.Union,world.RegisterFor(offer.Club)!.AssociationOn(offer.Club,world.CurrentDate)!.Id);
                Assert.Equal(offer.City,world.Venues[offer.Ground].CityId);
            }
            game.AdvanceTo(offer.MunicipalDay());
            Resume();
            Assert.Equal(2,world.History.Count(h=>h.Type==HarbourCharter.Evidence));
            game.AdvanceTo(offer.FootballDay());
            Resume();
            var before=world.Organizations[PrintGroup].Cash;
            if (use)
            {
                game.HoldMotifVote(game.ProposeMotif(design.Id,1,next.Id,MotifMotion.Submit)!);
                game.HoldMotifVote(game.ProposeMotif(design.Id,1,next.Id,MotifMotion.Programme)!);
                game.ConfirmChoreography(PrintGroup,next.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
            }
            var cost=before-world.Organizations[PrintGroup].Cash;
            Assert.Equal(use?original.Cost:0,cost);
            Resume();
            foreach (int years in new[]{1,5,10})
            {
                game.AdvanceTo(offer.FootballDay().AddYears(years));
                Resume();
                var stage=offer.On(world,world.CurrentDate);
                Assert.Equal(use?HarbourStage.Retained:HarbourStage.Returned,stage);
                Assert.Equal(4,world.History.Count(h=>h.Type==HarbourCharter.Evidence));
                var country=world.Cities[offer.City].CountryId;
                Assert.Equal(years==1?"symbol/serrandia-01":"symbol/serrandia-02",SymbolRegistry.Official(country,world.CurrentDate)!.Id);
                Assert.Equal("symbol/serrandia-01",SymbolRegistry.Official(country,offer.Filed)!.Id);
                var owner=PrintGroup.Value.ToString();
                var ledger=world.Transactions.Where(t=>t.Date>offer.FootballDay() && (t.Source==owner || t.Destination==owner)).ToList();
                var dues=ledger.Where(t=>t.Category=="Membership dues" && t.Destination==owner).Sum(t=>t.Amount);
                var other=ledger.Where(t=>t.Category!="Membership dues").Sum(t=>t.Amount);
                Assert.Equal(before-cost+dues+other,world.Organizations[PrintGroup].Cash);
                if (years >= 5)
                {
                    Assert.Equal(956.80m,dues);
                    var stop=Assert.Single(world.History,h=>h.Type==AssociationMinute.DuesBreak && h.RelatedEntityIds.Contains(PrintGroup.Value));
                    Assert.Equal(new DateOnly(2028,10,1),stop.Date);
                    Assert.DoesNotContain(ledger,t=>t.Date>=stop.Date && t.Category=="Membership dues");
                }
                Console.WriteLine($"PORT_TRIAL seed={seed} y={years} result={stage} cost={cost} dues={dues} other={other} balance={world.Organizations[PrintGroup].Cash} records={world.History.Count} size={new FileInfo(path).Length} cumulative_ms={watch.ElapsedMilliseconds}");
            }
        });
    }
}
