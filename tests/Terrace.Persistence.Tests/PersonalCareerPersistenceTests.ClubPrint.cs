using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static StandDesign TwoCuts(CampaignSimulator sim,OrganizationId group,bool small)
    {
        var shape=new DesignElement(DesignElementKind.Cards,small?1:0,1,small?2:4,small?5:1,DesignColour.Red,DesignMaterial.Card)
        {
            LayerId=Guid.Parse(small?"08d98bee-0796-4448-9876-d89700537aa7":"08d98bee-0796-4448-9876-d89700537aa8"),
            SecondaryColour=DesignColour.White
        };
        var bar=new DesignElement(DesignElementKind.Cards,small?3:1,2,1,3,DesignColour.Red,DesignMaterial.Card)
        {
            LayerId=Guid.Parse(small?"08d98bee-0796-4448-9876-d89700537aa9":"08d98bee-0796-4448-9876-d89700537aaa"),
            SecondaryColour=DesignColour.White
        };
        return sim.SaveStandDesign(group,null,small?"Yard steps":"Bridge end",StandSurface.LowerId,[shape,bar],Mikhail);
    }

    [Fact]
    public void Club_print_needs_a_home_crowd_and_carries_separate_dyes_and_serials()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.Organizations[owner];
        var club=world.Clubs[group.ClubId];
        var plates=SymbolRegistry.Plates.ToArray();
        var union=plates.First(p=>p.Kind==SymbolKind.Association);
        var flag=Assert.IsType<SymbolRecord>(SymbolRegistry.Official(union.Country,world.CurrentDate));
        Assert.Equal(union,SymbolRegistry.Union(union.Subject,world.CurrentDate));
        var own=TwoCuts(sim,owner,true);
        var drawing=TwoCuts(sim,owner,false);
        const string title="Bridge Gate";
        var seal=sim.DecideMark(sim.ProposeMark(owner,own.Id,1,"Steps",DesignColour.White,DesignColour.Blue)!,true);
        Assert.True(seal.Accepted);
        GroupMark? Review(string name,DesignColour dye=DesignColour.Red)=>
            sim.ProposeMark(owner,drawing.Id,1,name,DesignColour.White,dye,true);
        Assert.Null(Review(title));
        var home=sim.UpcomingMatchdays(owner).First();
        sim.ConfirmMatchdayPlan(owner,home.Id,MatchdayPlanCatalog.HomeBanner);
        Assert.Null(Review(title));
        sim.AdvanceTo(home.Date);
        Assert.NotNull(world.ClubSource(owner,home.Date));
        Assert.Null(world.ClubSource(owner,home.Date.AddDays(365)));
        Assert.NotNull(world.ClubSource(owner,home.Date.AddDays(364)));
        Assert.Null(Review(club.Name));
        Assert.Null(Review("Steps"));
        Assert.Null(sim.ProposeMark(owner,own.Id,1,title,DesignColour.Red,DesignColour.White,true));
        Assert.False(world.SeparatePrint(owner,drawing.Id,own.Latest,"Recoloured",true));
        var proposal=Assert.IsType<GroupMark>(Review(title));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(proposal,false));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideMark(proposal with {ClubPrint=proposal.ClubPrint! with {Attendance=seal.Record}},true));
        MotionSlot(world,"press");
        var first=sim.DecideMark(proposal,true);
        Assert.True(first.Accepted);
        Assert.Equal(1,first.Version);
        Assert.Equal(club.Id,first.ClubPrint!.Club);
        Assert.Equal(home.Id,first.ClubPrint.Home);
        Assert.Null(first.Previous);
        Assert.Null(sim.ProposeMark(owner,drawing.Id,1,"Copy",DesignColour.White,DesignColour.Black));
        var proof=new GoodsProof(drawing.Id,1,GoodsKind.Scarf,false,first.Field,first.Ink,first.Name,Mikhail)
            {Imprint=first.Record};
        var stamp=sim.CommissionGoods(sim.QuoteGoods(owner,proof,3),true);
        var refusal=sim.DecideMark(Review("Pale",DesignColour.Orange)!,true);
        Assert.False(refusal.Accepted);
        Assert.Equal(first.Record,world.CurrentMark(owner,true)!.Record);
        var revised=sim.DecideMark(Review("Station yard",DesignColour.Black)!,true);
        Assert.True(revised.Accepted);
        Assert.Equal(2,revised.Version);
        Assert.Equal(refusal.Record,revised.Previous);
        Assert.Equal(seal.Record,world.CurrentMark(owner)!.Record);
        Assert.Equal(club,world.Clubs[club.Id]);
        sim.AdvanceTo(home.Date.AddDays(14));
        var loaded=ReopenMotion(world);
        Assert.Equal(revised.Record,loaded.CurrentMark(owner,true)!.Record);
        Assert.Equal(seal.Record,loaded.CurrentMark(owner)!.Record);
        var run=loaded.GoodsRuns.Single(r=>r.Id==stamp.Id);
        Assert.Equal(proof,run.Proof);
        Assert.Equal(plates,SymbolRegistry.Plates.ToArray());
        Assert.Equal(flag,SymbolRegistry.Official(union.Country,home.Date));
        Assert.Equal(union,SymbolRegistry.Union(union.Subject,home.Date));
        Assert.Equal(3,run.Lots.Sum(l=>l.Items.Count));
        Assert.Contains(first.Record.Value,loaded.History.Single(h=>h.Id==stamp.Receipt).RelatedEntityIds);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>j["FormatVersion"]=289,290));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>j["GroupMarks"]![1]!["ClubPrint"]=null,290));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>j["GroupMarks"]![1]!["ClubPrint"]!["Attendance"]!["Value"]=first.Record.Value,290));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>j["GoodsRuns"]![0]!["Proof"]!["Imprint"]!["Value"]=revised.Record.Value,290));
        sim.AdvanceTo(home.Date.AddYears(5));
        var later=ReopenMotion(world);
        Assert.Equal(first.Record,later.GoodsRuns.Single(r=>r.Id==stamp.Id).Proof.Imprint);
        Assert.Equal(revised.Record,later.CurrentMark(owner,true)!.Record);
        Assert.Equal(seal.Record,later.CurrentMark(owner)!.Record);
    }
}
