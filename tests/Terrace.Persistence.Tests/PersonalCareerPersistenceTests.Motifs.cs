using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly OrganizationId PrintGroup=RegionalCircuitCampaign.CustomsHouseStand;
    private static (WorldState World,CampaignSimulator Sim,StandDesign Design,Fixture Home) Hearing(int seed=99)
    {
        var world=CircuitStarts.Create(seed,false,PrintGroup);
        var sim=CampaignSimulator.ForLivePilot(world);
        var home=world.Fixtures.Where(f=>f.HomeClubId==world.Organizations[PrintGroup].ClubId &&
            f.Date>world.CurrentDate.AddDays(10) && f.Kind==FootballFixtureKind.Club).OrderBy(f=>f.Date).First();
        var drawing=sim.SaveStandDesign(PrintGroup,null,"The landing",StandSurface.LowerId,
            [SymbolRegistry.Resolve("symbol/quay-01")!.Layer(Guid.NewGuid()),
             SymbolRegistry.Resolve("symbol/ledger-01")!.Layer(Guid.NewGuid()) with {Column=6}]);
        return (world,sim,drawing,home);
    }

    [Fact]
    public void Local_motif_consent_is_bound_to_actual_revision_date_and_ground()
    {
        var (world,sim,design,home)=Hearing();
        var layout=StandDesignCatalog.LayoutIdFor(design.Id,1);
        var cash=world.Organizations[PrintGroup].Cash;
        MotifReview Propose(MotifMotion motion)=>sim.ProposeMotif(design.Id,1,home.Id,motion)!;
        Assert.Null(Propose(MotifMotion.Charter));
        Assert.Equal(CampaignSimulator.LocalReview,sim.ChoreographyUnavailableReason(PrintGroup,home.Id,layout));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmChoreography(PrintGroup,home.Id,layout));
        var submit=Propose(MotifMotion.Submit);
        sim.HoldMotifVote(submit);
        Assert.Throws<InvalidOperationException>(()=>sim.HoldMotifVote(submit));
        var motion=Propose(MotifMotion.AsDrawn);
        Assert.Equal(MotifVerdict.Amend,motion.Verdict);
        Assert.Equal(2,motion.Support);
        Assert.Equal(3,motion.Required);
        Assert.Throws<InvalidOperationException>(()=>sim.HoldMotifVote(motion with {Required=1}));
        sim.HoldMotifVote(motion);
        Assert.Null(Propose(MotifMotion.AsDrawn));
        sim.HoldMotifVote(Propose(MotifMotion.Charter));
        Assert.True(world.RequiresProgramme(PrintGroup));
        Assert.Null(sim.ChoreographyUnavailableReason(PrintGroup,home.Id,layout));
        Assert.Equal(cash,world.Organizations[PrintGroup].Cash);
        var another=world.Fixtures.First(f=>f.HomeClubId==home.HomeClubId && f.Kind==FootballFixtureKind.Club &&
            f.Id!=home.Id && f.Date>home.Date);
        Assert.Equal(CampaignSimulator.LocalReview,sim.ChoreographyUnavailableReason(PrintGroup,another.Id,layout));
        sim.HoldMotifVote(sim.ProposeMotif(design.Id,1,another.Id,MotifMotion.Submit)!);
        Assert.Null(sim.ProposeMotif(design.Id,1,another.Id,MotifMotion.AsDrawn));
        var layers=design.Latest.Layers;
        var edited=sim.SaveStandDesign(PrintGroup,design.Id,design.Name,StandSurface.LowerId,
            [layers[0],layers[1] with {Row=1}]);
        Assert.Equal(CampaignSimulator.LocalReview,sim.ChoreographyUnavailableReason(PrintGroup,home.Id,
            StandDesignCatalog.LayoutIdFor(edited.Id,2)));
        sim.ConfirmChoreography(PrintGroup,home.Id,layout);
        Assert.True(cash>world.Organizations[PrintGroup].Cash);
        Assert.Equal(sim.EstimateStandDesign(design.Id,1).PreparationDays+1,world.Choreographies.Single().Design!.PreparationDays);
        Assert.Single(world.History,h=>h.Type==MotifReview.Issued);
        var extra=new SectorAssignment(design.Id,2,StandSurface.CentreId,0,0,0,1);
        Assert.Equal(SectorLimit.Motif,sim.QuoteSecondSector(PrintGroup,home.Id,extra).Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderSecondSector(PrintGroup,home.Id,sim.QuoteSecondSector(PrintGroup,home.Id,extra)));
        sim.AdvanceTo(home.Date);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(78,(int)json["FormatVersion"]!);
            var read=store.Load(path);
            Assert.True(read.RequiresProgramme(PrintGroup));
            Assert.Equal(1,Assert.Single(read.Choreographies).Design!.Revision);
            Assert.Equal(world.MotifReviews.Select(r=>r.Entry().Id),read.MotifReviews.Select(r=>r.Entry().Id));
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=77,
                x=>x["History"]!.AsArray().Single(h=>(string?)h!["Type"]==MotifReview.Issued)!["RelatedEntityIds"]![3]=Guid.Empty,
                x=>x["History"]!.AsArray().Single(h=>(string?)h!["Type"]==MotifReview.Issued)!["RestrictedTo"]=null,
                x=>x["MotifReviews"]![1]!["Required"]=2,
                x=>x["MotifReviews"]![1]!["Voices"]![1]!["Weight"]=2,
                x=>x["MotifReviews"]![2]!["Previous"]=null,
                x=>x["MotifReviews"]![2]!["Revision"]=2,
                x=>x["MotifReviews"]!.AsArray().RemoveAt(2)})
            {
                var copy=json.DeepClone();
                corrupt(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void Local_motif_cannot_use_an_unrelated_venue_or_a_late_programme_and_covered_marks_do_not_vote()
    {
        var (world,sim,design,home)=Hearing();
        var marks=MotifReview.Visible(design.Latest);
        Assert.False(MotifReview.Host(world,PrintGroup,home with {Kind=FootballFixtureKind.InternationalClubFriendly},marks));
        Assert.False(MotifReview.Host(world,PrintGroup,home with {VenueId=world.Venues.Keys.First(v=>v!=world.GroundIdOf(home))},marks));
        var layers=design.Latest.Layers;
        Assert.False(MotifReview.NeedsVote(MotifReview.Visible(design.Latest with {Layers=[layers[0],layers[1] with {Column=0}]})));
        Assert.False(MotifReview.NeedsVote(MotifReview.Visible(design.Latest with {Layers=[layers[0],layers[1] with {Hidden=true}]})));
        sim.HoldMotifVote(sim.ProposeMotif(design.Id,1,home.Id,MotifMotion.Submit)!);
        var old=sim.ProposeMotif(design.Id,1,home.Id,MotifMotion.Programme)!;
        sim.AdvanceTo(home.Date.AddDays(-sim.EstimateStandDesign(design.Id,1).PreparationDays));
        Assert.Throws<InvalidOperationException>(()=>sim.HoldMotifVote(old));
        sim.HoldMotifVote(sim.ProposeMotif(design.Id,1,home.Id,MotifMotion.Programme)!);
        Assert.False(world.RequiresProgramme(PrintGroup));
        Assert.Equal(CampaignSimulator.LocalDeadline,sim.ChoreographyUnavailableReason(PrintGroup,home.Id,
            StandDesignCatalog.LayoutIdFor(design.Id,1)));
        Assert.Empty(world.Choreographies);
    }

    [Fact]
    public void Local_motif_club_endorsement_can_be_refused_and_the_unsigned_revision_booked_instead()
    {
        var (world,sim,design,home)=Hearing();
        var members=world.Organizations[PrintGroup].Members.Keys.ToArray();
        // One public objection to speaking for the club. The treasurer independently objects.
        foreach (var member in members.Where(id=>world.Characters[id].Skills.Contains(CharacterSkill.Strategy)))
            world.CharacterBeliefs.Add(new(member,BeliefDimension.SupporterIndependence,80,true));
        var art=design.Latest.Layers[0];
        var stamp=SymbolRegistry.Resolve("symbol/arches-01")!.Layer(Guid.NewGuid()) with {Column=6};
        sim.SaveStandDesign(PrintGroup,design.Id,design.Name,StandSurface.LowerId,[art,stamp]);
        sim.HoldMotifVote(sim.ProposeMotif(design.Id,2,home.Id,MotifMotion.Submit)!);
        var vote=sim.ProposeMotif(design.Id,2,home.Id,MotifMotion.Programme)!;
        Assert.Equal(MotifVerdict.Rejected,vote.Verdict);
        sim.HoldMotifVote(vote);
        Assert.Equal(CampaignSimulator.LocalRefusal,sim.ChoreographyUnavailableReason(PrintGroup,home.Id,
            StandDesignCatalog.LayoutIdFor(design.Id,2)));
        Assert.Null(sim.ProposeMotif(design.Id,2,home.Id,MotifMotion.Charter));
        Assert.Empty(world.Choreographies);
        sim.SaveStandDesign(PrintGroup,design.Id,design.Name,StandSurface.LowerId,[art]);
        sim.ConfirmChoreography(PrintGroup,home.Id,StandDesignCatalog.LayoutIdFor(design.Id,3));
        Assert.Equal(3,Assert.Single(world.Choreographies).Design!.Revision);
        Assert.DoesNotContain(world.History,e=>e.Type==MotifReview.Issued);
    }
}
