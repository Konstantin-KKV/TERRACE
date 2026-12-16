using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void Portfolio_requires_a_sold_joint_edition_and_separate_permission(bool joint,bool cancel)
    {
        var (world,sim,job)=JointCoverTests.FirstIssue();
        var report=Assert.Single(world.Career!.Press!.Reports);
        var post=report.Post!.Id;
        var order=sim.OrderPublication(job.Fixture,8,3,joint:joint);
        Assert.Throws<InvalidOperationException>(()=>sim.ListCover(post,order.Id,true));
        if (cancel) sim.ManagePublication(PrintAction.Close);
        sim.AdvanceTo(order.Due!.Value);
        var sale=world.Career.Press.Publication!.Last();
        var key=new AccountKey(AccountKind.Portfolio,report.Reporter.Value);
        Assert.Empty(PublicIndex(world).Read(key,0));
        Assert.Throws<InvalidOperationException>(()=>sim.ListCover(post,order.Id,true));
        if (!joint || cancel)
        {
            Assert.Throws<InvalidOperationException>(()=>sim.ListCover(post,sale.Id,true));
            Assert.Null(CivicSave(world).Career!.Portfolio);
            return;
        }
        var state=(world.IdentifierSequence,world.History.Count,world.Transactions.Count,world.StandDesigns.Count);
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>sim.ListCover(post,sale.Id,true));
        sim.SetPersonalMode(true);
        sim.FeatureColumn(post,true);
        sim.ListCover(post,sale.Id,true);
        Assert.Throws<InvalidOperationException>(()=>sim.ListCover(post,sale.Id,true));
        Assert.Throws<InvalidOperationException>(()=>sim.ListCover(post,order.Id,false));
        var after=CivicSave(world);
        var index=PublicIndex(after);
        var picture=Assert.Single(index.Read(key,0));
        Assert.False(picture.Featured);
        Assert.Equal(report.Byline,picture.Cover!.Artist);
        Assert.Equal(job.Contributor,picture.Cover.Partner);
        Assert.Equal(job.Client,picture.Cover.Client);
        Assert.Equal(sale.Cover!.Performance,picture.Cover.Performance);
        Assert.Equal(sale.Cover.Design,picture.Cover.Design);
        var account=new AccountKey(AccountKind.Author,report.Reporter.Value);
        var column=Assert.Single(index.Read(account,0));
        Assert.True(column.Featured);
        Assert.Equal(picture.Cover,column.Cover);
        Assert.Null(Assert.Single(index.Read(new(AccountKind.Newspaper,Guid.Empty,report.Desk),0)).Cover);
        var loaded=CampaignSimulator.ForLivePilot(after);
        loaded.ListCover(post,sale.Id,false);
        Assert.Equal(state,(after.IdentifierSequence,after.History.Count,after.Transactions.Count,after.StandDesigns.Count));
        var restored=CivicSave(after);
        Assert.Empty(PublicIndex(restored).Read(key,0));
        var retained=Assert.Single(PublicIndex(restored).Read(account,0));
        Assert.True(retained.Featured);
        Assert.Null(retained.Cover);
        Assert.Equal(world.Transactions,restored.Transactions);
        Assert.Equal(world.Career.Press.Publication,restored.Career!.Press!.Publication);
    }

    [Fact]
    public void Portfolio_survives_later_revision_and_keeps_first_match_and_both_authors()
    {
        var (world,sim,terms)=JointCoverTests.FirstIssue();
        var order=sim.OrderPublication(terms.Fixture,8,3,joint:true);
        sim.AdvanceTo(order.Due!.Value);
        var book=world.Career!.Press!;
        var report=Assert.Single(book.Reports);
        sim.ListCover(report.Post!.Id,book.Publication!.Last().Id,true);
        var key=new AccountKey(AccountKind.Portfolio,terms.Artist.Value);
        var original=Assert.Single(PublicIndex(world).Read(key,0)).Cover!;
        var design=sim.GetStandDesign(original.Design);
        var first=design.Latest;
        sim.SetPersonalMode(false);
        var revision=first.Layers.Select(l=>l with { Colour=l.Colour==DesignColour.Red ? DesignColour.White : DesignColour.Red }).ToArray();
        var altered=sim.SaveStandDesign(terms.Client,design.Id,design.Name,first.SectorId,revision);
        Assert.Equal(2,altered.Latest.Number);
        var loaded=CivicSave(world);
        Assert.Equal(original,Assert.Single(PublicIndex(loaded).Read(key,0)).Cover);
        var show=loaded.Choreographies.Single(c=>c.Outcome?.HistoryId==original.Performance);
        Assert.Equal(1,show.Design!.Revision);
        Assert.Equal(StandDesignGeometry.Pattern(first.Rows,first.Columns,first.Layers),show.Pattern);
        Assert.NotEqual(StandDesignGeometry.Pattern(first.Rows,first.Columns,revision),show.Pattern);
        Assert.Equal(terms.Client,Assert.Single(loaded.StandDesigns).OwnerId);
    }

    [Fact]
    public void Portfolio_rejects_missing_duplicated_or_crossed_sale_and_changed_dates()
    {
        var (world,sim,terms)=JointCoverTests.FirstIssue();
        var order=sim.OrderPublication(terms.Fixture,8,3,joint:true);
        sim.AdvanceTo(order.Due!.Value);
        var book=world.Career!.Press!;
        sim.ListCover(book.Reports.Single().Post!.Id,book.Publication!.Last().Id,true);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            string original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Missing","Duplicate","Sale","Post","Early","Future"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(106,j["FormatVersion"]!.GetValue<int>());
                var fan=j["PersonalCareer"]!;
                var list=fan["Portfolio"]!.AsArray();
                var credit=list[0]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=105;break;
                    case "Missing":fan["Portfolio"]=null;break;
                    case "Duplicate":list.Add(credit.DeepClone());break;
                    case "Sale":credit["Sale"]!["Value"]=order.Id.Value;break;
                    case "Post":credit["Post"]!["Value"]=order.Cover!.Performance.Value;break;
                    case "Early":credit["Since"]=order.Day.ToString("yyyy-MM-dd");break;
                    default:credit["Since"]=world.CurrentDate.AddDays(1).ToString("yyyy-MM-dd");break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
