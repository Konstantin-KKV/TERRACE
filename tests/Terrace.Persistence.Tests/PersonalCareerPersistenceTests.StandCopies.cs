using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandCopy_is_a_deliberate_choice_exclusive_with_a_public_post_and_stall(bool restricted)
    {
        var (world,sim,game)=ReportStart(true);
        var owner=world.SelectedOrganizationId!.Value;
        var other=world.Organizations.Keys.First(id=>id!=owner);
        Assert.Null(sim.OfferCircle(game.Id));
        sim.AdvanceTo(game.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An eyewitness account.");
        Assert.Null(sim.OfferCircle(game.Id));
        var article=sim.PublishDispatch(game.Id);
        var offer=sim.OfferCircle(game.Id)!;
        Assert.Equal(owner,offer.Group);
        var before=world.Transactions.ToArray();
        if (!restricted)
        {
            sim.ShareDispatch(game.Id);
            Assert.Null(sim.OfferCircle(game.Id));
            Assert.Throws<InvalidOperationException>(()=>sim.CirculateToStand(offer));
            Assert.NotNull(Assert.Single(sim.SignedReports(true)).Post);
            sim.SetPersonalMode(false);
            Assert.Empty(sim.StandCopies(owner));
            return;
        }
        Assert.Throws<InvalidOperationException>(()=>sim.CirculateToStand(offer with {Group=other}));
        var copy=sim.CirculateToStand(offer);
        Assert.Equal(offer.Attendance,copy.Attendance);
        Assert.Empty(sim.SignedReports());
        Assert.Empty(sim.StandCopies(owner));
        Assert.Throws<InvalidOperationException>(()=>sim.FileStandCopy(owner,game.Id,true));
        Assert.Throws<InvalidOperationException>(()=>sim.ShareDispatch(game.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.FeatureColumn(copy.Id,true));
        Assert.Throws<InvalidOperationException>(()=>sim.CirculateToStand(offer));
        var revised=sim.ClarifyDispatch(game.Id,"Actually before the whistle.");
        Assert.Equal(before,world.Transactions);
        Assert.Equal(PrintBlock.Share,sim.QuotePublication(game.Id,8,3).Block);
        sim.AdvanceTo(game.Date.AddDays(1));
        Assert.Null(sim.ReaderChoices(game.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPublication(game.Id,8,3));
        Assert.Null(SupporterYearbook.ForCareer(world,Mikhail).Correspondence(game.Date.Year));
        Assert.Null(sim.PublishedNewsItem(owner,copy.Id));
        Assert.Null(sim.PublishedNewsItem(other,copy.Id));
        Assert.Empty(PublicIndex(world).Accounts.Where(a=>a.Key.Kind!=AccountKind.Club));
        sim.SetPersonalMode(false);
        var text=Assert.Single(sim.StandCopies(owner)).Article!;
        Assert.Equal((article.Byline,article.Copy,article.Result,revised.Correction!.Copy,copy.Attendance),
            (text.Byline,text.Copy,text.Result,text.Correction,text.Attendance));
        Assert.Empty(sim.StandCopies(other));
        sim.FileStandCopy(owner,game.Id,true);
        var saved=CivicSave(world);
        var loaded=new CampaignSimulator(saved);
        Assert.Null(Assert.Single(loaded.StandCopies(owner)).Article);
        saved.SelectOrganization(other);
        Assert.Empty(loaded.StandCopies(owner));
        Assert.Empty(loaded.StandCopies(other));
        Assert.Throws<InvalidOperationException>(()=>loaded.FileStandCopy(owner,game.Id,false));
        var second=CivicSave(saved);
        var live=new CampaignSimulator(second);
        Assert.Empty(live.StandCopies(owner));
        second.SelectOrganization(owner);
        live.FileStandCopy(owner,game.Id,false);
        Assert.Equal(text,Assert.Single(live.StandCopies(owner)).Article);
        Assert.Equal(revised,Assert.Single(second.Career!.Press!.Reports));
        Assert.Equal(world.Transactions,second.Transactions);
    }

    [Fact]
    public void StandCopy_a_solo_stamp_or_stale_editor_cannot_assign_a_group()
    {
        var (world,sim,game)=ReportStart(false);
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"A single ticket.");
        sim.PublishDispatch(game.Id);
        Assert.Null(sim.OfferCircle(game.Id));
        var (_,writer,match)=ReportStart(true);
        writer.AdvanceTo(match.Date);
        writer.DraftDispatch(match.Id,PressDesk.InTheEnd,"Our home game.");
        writer.PublishDispatch(match.Id);
        var stale=writer.OfferCircle(match.Id)!;
        writer.ClarifyDispatch(match.Id,"Our opening home game.");
        Assert.Throws<InvalidOperationException>(()=>writer.CirculateToStand(stale));
        var fresh=writer.OfferCircle(match.Id)!;
        writer.AdvanceTo(match.Date.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>writer.CirculateToStand(fresh));
        var copy=writer.CirculateToStand(writer.OfferCircle(match.Id)!);
        Assert.Equal(match.Date.AddDays(1),copy.Day);
    }

    [Fact]
    public void StandCopy_rejects_reassignment_lost_attendance_public_receipt_or_unauthorized_backdating()
    {
        var (world,sim,game)=ReportStart(true);
        sim.AdvanceTo(game.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"Home match.");
        sim.PublishDispatch(game.Id);
        var receipt=sim.CirculateToStand(sim.OfferCircle(game.Id)!);
        var other=world.Organizations.Keys.First(o=>o!=receipt.Group);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            string original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Owner","Attendance","Missing","Date","Visible","Key"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(108,j["FormatVersion"]!.GetValue<int>());
                var article=j["PersonalCareer"]!["Press"]!["Reports"]![0]!;
                var copy=article["Circle"]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=107;break;
                    case "Owner":copy["Group"]!["Value"]=other.Value;break;
                    case "Attendance":copy["Attendance"]=article["Result"]!.DeepClone();break;
                    case "Missing":article["Circle"]=null;break;
                    case "Date":copy["Day"]=game.Date.AddDays(-1).ToString("yyyy-MM-dd");break;
                    case "Visible":j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==receipt.Id.Value)!["RestrictedTo"]=null;break;
                    default:copy["Id"]!["Value"]=Guid.Empty;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
