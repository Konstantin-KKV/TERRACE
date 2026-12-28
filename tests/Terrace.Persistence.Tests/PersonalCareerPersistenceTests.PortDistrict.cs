using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Game,StandDesign Design,HarbourCharter File)
        CarryPortEdition(bool revised, int seed=99)
    {
        var (world,game,design,next,file)=PortEvidence(true,seed);
        game.FilePortApplication(file);
        game.AdvanceTo(file.FootballDay());
        if (revised)
        {
            var layers=design.Latest.Layers;
            design=game.SaveStandDesign(PrintGroup,design.Id,design.Name,StandSurface.LowerId,
                [layers[0],layers[1] with {Row=1}]);
        }
        int cut=design.Latest.Number;
        game.HoldMotifVote(game.ProposeMotif(design.Id,cut,next.Id,MotifMotion.Submit)!);
        game.HoldMotifVote(game.ProposeMotif(design.Id,cut,next.Id,MotifMotion.Programme)!);
        game.ConfirmChoreography(PrintGroup,next.Id,StandDesignCatalog.LayoutIdFor(design.Id,cut));
        game.AdvanceTo(file.FootballDay().AddYears(5).AddDays(-1));
        Assert.Empty(world.PortDistricts);
        Assert.Equal(HarbourStage.Retained,file.On(world,world.CurrentDate));
        game.AdvanceTo(file.FootballDay().AddYears(5));
        return (world,game,design,file);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,false)]
    public void DistrictReview_separates_recognition_from_administration_and_checks_actual_renewal(bool changed,bool renew)
    {
        var (world,game,design,file)=CarryPortEdition(changed);
        var first=Assert.Single(world.PortDistricts);
        var old=world.History.ToArray();
        Assert.Equal(file.City.Value,first.Before);
        Assert.Equal(changed,first.Extended());
        Assert.Equal(first,world.DistrictOn(file.City,first.Effective));
        Assert.Null(world.DistrictOn(file.City,first.Effective.AddDays(-1)));
        Assert.Null(world.DistrictOn(file.City,first.Effective,true));
        var vote=world.MotifReviews.Last(m=>m.Artwork==design.Latest.HistoryId);
        Assert.Equal(changed?1:0,world.ProgrammeDays(vote,world.CurrentDate));
        if (changed && !renew) SavePriorities(world,"district");
        game.AdvanceTo(first.RecognitionDay().AddDays(-1));
        Assert.Equal(changed?1:0,world.ProgrammeDays(vote,world.CurrentDate));
        game.AdvanceTo(first.RecognitionDay());
        Assert.Equal(0,world.ProgrammeDays(vote,world.CurrentDate));
        Assert.Equal(1,world.ProgrammeDays(vote with {Motion=MotifMotion.Civic},world.CurrentDate));
        Assert.Equal(1,world.ProgrammeDays(vote with {Ground=new VenueId(Guid.NewGuid())},world.CurrentDate));
        Assert.Equal(1,world.ProgrammeDays(vote with {Artwork=new EventId(Guid.NewGuid())},world.CurrentDate));
        if (renew)
        {
            var match=world.Fixtures.Where(f=>f.HomeClubId==file.Club && f.Date>world.CurrentDate.AddDays(10) &&
                f.Kind==FootballFixtureKind.Club && world.GroundIdOf(f)==file.Ground).OrderBy(f=>f.Date).First();
            game.HoldMotifVote(game.ProposeMotif(design.Id,2,match.Id,MotifMotion.Submit)!);
            game.HoldMotifVote(game.ProposeMotif(design.Id,2,match.Id,MotifMotion.Programme)!);
            var layout=StandDesignCatalog.LayoutIdFor(design.Id,2);
            Assert.Null(game.ChoreographyUnavailableReason(PrintGroup,match.Id,layout));
            game.ConfirmChoreography(PrintGroup,match.Id,layout);
            Assert.Equal(game.EstimateStandDesign(design.Id,2).PreparationDays,
                world.Choreographies.Single(c=>c.FixtureId==match.Id && c.OrganizationId==PrintGroup).Design!.PreparationDays);
        }
        game.AdvanceTo(file.FootballDay().AddYears(10));
        var second=world.PortDistricts.Last();
        Assert.Equal(2,world.PortDistricts.Count);
        Assert.Equal(first.Paper(file).Id,second.Predecessor);
        Assert.Equal(first.After,second.Before);
        Assert.Equal(renew,second.Extended());
        if (renew) Assert.Equal(first.After,second.After);
        Assert.Equal(first,world.DistrictOn(file.City,world.CurrentDate,true));
        game.AdvanceTo(second.RecognitionDay());
        Assert.Equal(changed && !renew?1:0,world.ProgrammeDays(vote,world.CurrentDate));
        Assert.Equal(0,world.ProgrammeDays(vote,first.RecognitionDay()));
        Assert.True(old.SequenceEqual(world.History.Take(old.Length)));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            Assert.Equal(world.PortDistricts,restored.PortDistricts);
            Assert.Equal(file.City,restored.Venues[file.Ground].CityId);
            Assert.Equal(file.Union,restored.RegisterFor(file.Club)!.AssociationOn(file.Club,restored.CurrentDate)!.Id);
            Assert.Equal(new[]{"A","B"},restored.Career!.Identity!.Citizenships);
            Assert.Equal(world.Fixtures.Select(f=>(f.Id,f.HomeClubId,f.AwayClubId,f.Date)),
                restored.Fixtures.Select(f=>(f.Id,f.HomeClubId,f.AwayClubId,f.Date)));
            if (changed && !renew) SavePriorities(restored,"district-return");
            if (renew) SavePriorities(restored,"district-renew");
        });
    }

    [Fact]
    public void DistrictReview_rejects_broken_links_and_old_careers_join_prospectively()
    {
        var (world,game,design,file)=CarryPortEdition(true);
        var first=world.PortDistricts.Single();
        game.AdvanceTo(first.RecognitionDay());
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(232,(int)json["FormatVersion"]!);
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=231,
                x=>x["PortDistricts"]=null,
                x=>x["PortDistricts"]![0]!["Effective"]="2031-07-25",
                x=>x["PortDistricts"]![0]!["After"]=file.City.Value,
                x=>x["PortDistricts"]![0]!["Region"]=Guid.NewGuid(),
                x=>x["PortDistricts"]![0]!["Predecessor"]!["Value"]=file.Show.Value,
                x=>x["PortDistricts"]![0]!["Display"]=null,
                x=>x["PortDistricts"]![0]!["Union"]=Guid.NewGuid(),
                x=>x["History"]!.AsArray().Single(h=>(string?)h!["Type"]==PortDistrict.Evidence)!["RestrictedTo"]=null
            })
            {
                var copy=json.DeepClone();
                corrupt(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            json["PortDistricts"]![0]!["Predecessor"]=null;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<System.Text.Json.JsonException>(()=>store.Load(path));

            // Recreate a pre-district campaign already past year five.
            world.PortDistricts.Clear();
            world.History.RemoveAll(h=>h.Type==PortDistrict.Evidence);
            store.Save(world,path);
            var old=store.Load(path);
            Assert.Empty(old.PortDistricts);
            var prior=old.MotifReviews.Last(m=>m.Artwork==design.Latest.HistoryId);
            Assert.Equal(1,old.ProgrammeDays(prior,first.RecognitionDay()));
            CampaignSimulator.ForLivePilot(old).AdvanceTo(file.FootballDay().AddYears(10));
            Assert.False(Assert.Single(old.PortDistricts).Extended());
            store.Save(old,path);
            Assert.Equal(old.PortDistricts,store.Load(path).PortDistricts);
        });
    }
}
