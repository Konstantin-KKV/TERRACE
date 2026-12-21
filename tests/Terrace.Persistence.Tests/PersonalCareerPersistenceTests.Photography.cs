using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,Fixture Home) PhotographStart(bool independent=false)
    {
        var (world,sim,home)=ReportStart(!independent);
        var group=world.SelectedOrganizationId!.Value;
        sim.SetPersonalMode(false);
        if (independent) sim.ConfirmMatchdayPlan(group,home.Id,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(group,home.Id,ChoreographyCatalog.CardStripes);
        sim.SetPersonalMode(true);
        Assert.Null(sim.FrameDisplay(home.Id,PressLens.Detail));
        sim.AdvanceTo(home.Date);
        return (world,sim,home);
    }

    [Theory]
    [InlineData(PressLens.Panorama,true,true)]
    [InlineData(PressLens.Detail,true,false)]
    [InlineData(PressLens.Detail,false,true)]
    public void Photograph_selects_the_evidence_visible_to_an_actual_artist(PressLens lens,bool publish,bool question)
    {
        var (world,sim,game)=PhotographStart();
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var savings=world.Transactions.ToArray();
        var photo=sim.FrameDisplay(game.Id,lens)!;
        Assert.NotNull(photo);
        Assert.Null(world.Career!.Press);
        Assert.Equal(2,photo.Print.Moment.Participants);
        Assert.Equal(4,photo.Print.Moment.Needed);
        var shot=sim.DevelopDisplay(photo);
        Assert.Contains(sim.PrivateCollection(), e => e.Kind == CollectionType.Photograph && e.Serial == shot.Id.Value && e.Game == shot.Fixture);
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(photo));
        Assert.Null(sim.FrameDisplay(game.Id,PressLens.Detail));
        Assert.Equal(savings,world.Transactions);
        var filmOnly=CivicSave(world);
        Assert.Empty(filmOnly.Career!.Press!.Reports);
        Assert.Equal(shot,Assert.Single(filmOnly.Career.Press.Film!));
        Assert.Empty(PublicIndex(filmOnly).Accounts.Where(a=>a.Key.Kind!=AccountKind.Club));
        Assert.Empty(sim.SignedReports());
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An uneven pattern.");
        var issue=sim.PublishDispatch(game.Id);
        Assert.Throws<InvalidOperationException>(()=>sim.ShareDispatch(game.Id,shot.Result));
        sim.ShareDispatch(game.Id,publish ? shot.Id : null);
        sim.AdvanceTo(game.Date.AddDays(1));
        var after=CivicSave(world);
        var report=Assert.Single(after.Career!.Press!.Reports);
        Assert.Equal(issue.Published,report.Published);
        Assert.Equal(shot,Assert.Single(after.Career.Press.Film!));
        Assert.Equal(publish ? shot.Print : null,report.Post!.Photo);
        var reply=report.Post.Reply!;
        Assert.NotNull(reply);
        Assert.Equal(question,reply.Question!=null);
        if (question) Assert.Equal(WitnessFocus.Pattern,reply.Question!.Focus);
        var index=PublicIndex(after);
        foreach (var account in index.Accounts)
        {
            var item=Assert.Single(index.Read(account.Key,0));
            Assert.Equal(publish && account.Key.Kind is AccountKind.Author or AccountKind.Newspaper,item.Photo!=null);
        }
        Assert.Equal(shot.Print.Moment,new OfficialPressFile(after).Find(shot.Print.Moment.Source));
        Assert.Equal(7m,Assert.Single(after.Transactions,t=>t.Category=="Personal: Match report").Amount);
    }

    [Fact]
    public void Photograph_nonmember_can_keep_a_private_album_under_the_original_byline()
    {
        var (world,sim,game)=PhotographStart(true);
        var first=sim.FrameDisplay(game.Id,PressLens.Panorama)!;
        Assert.Equal(Nikita,first.Owner);
        Assert.DoesNotContain(first.Owner,Assert.Single(world.Choreographies).Outcome!.OrganizerParticipants);
        sim.SetSignature("Rails",true);
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(first));
        var active=sim.FrameDisplay(game.Id,PressLens.Detail)!;
        sim.AdvanceTo(game.Date.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(active));
        var image=sim.DevelopDisplay(sim.FrameDisplay(game.Id,PressLens.Detail)!);
        sim.SetSignature("Back row",true);
        sim.AdvanceTo(world.CurrentDate.AddYears(1));
        var copy=CivicSave(world);
        Assert.Equal("Rails",image.Print.Byline);
        Assert.Equal(image,Assert.Single(copy.Career!.Press!.Film!));
        Assert.Equal("Back row",copy.Career.CurrentName!.Nickname);
        Assert.Empty(copy.Career.Press.Reports);
        Assert.Empty(copy.History.Single(e=>e.Id==image.Id).RestrictedTo!);
        Assert.Empty(PublicIndex(copy).Accounts.Where(a=>a.Key.Kind!=AccountKind.Club));
    }

    [Fact]
    public void Photograph_rejects_an_unreported_scene_a_late_contact_and_a_private_performance()
    {
        var (plain,reporter,fixture)=ReportStart(true);
        reporter.AdvanceTo(fixture.Date);
        Assert.Null(reporter.FrameDisplay(fixture.Id,PressLens.Detail));
        var (world,sim,home)=PhotographStart();
        var original=sim.FrameDisplay(home.Id,PressLens.Detail)!;
        var i=world.History.FindIndex(e=>e.Id==original.Print.Moment.Source);
        var record=world.History[i];
        world.History[i]=record with {RestrictedTo=[]};
        Assert.Null(sim.FrameDisplay(home.Id,PressLens.Detail));
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(original));
        world.History[i]=record;
        Assert.Null(sim.FrameDisplay(home.Id,(PressLens)99));
        sim.AdvanceTo(home.Date.AddDays(2));
        Assert.Null(sim.FrameDisplay(home.Id,PressLens.Detail));
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(original));
        Assert.Null(plain.Career!.Press);
    }

    [Fact]
    public void Photograph_rejects_forged_and_unsupported_credits_after_posting()
    {
        var (world,sim,home)=PhotographStart();
        var shot=sim.DevelopDisplay(sim.FrameDisplay(home.Id,PressLens.Detail)!);
        sim.DraftDispatch(home.Id,PressDesk.InTheEnd,"In the home end.");
        sim.PublishDispatch(home.Id);
        sim.ShareDispatch(home.Id,shot.Id);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Owner","Moment","Author","Receipt","Unshare","Film","Lens","Public","Day","Ground","Count"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(110,j["FormatVersion"]!.GetValue<int>());
                var book=j["PersonalCareer"]!["Press"]!;
                var film=book["Film"]![0]!;
                var frame=film["Print"]!;
                var post=book["Reports"]![0]!["Post"]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=109;break;
                    case "Owner":film["Owner"]!["Value"]=Nikita.Value;break;
                    case "Moment":frame["Moment"]!["Source"]!["Value"]=shot.Result.Value;break;
                    case "Author":frame["Byline"]="Another author";break;
                    case "Receipt":film["Stamp"]!["Value"]=shot.Result.Value;break;
                    case "Unshare":post["Photo"]=null;break;
                    case "Film":book["Film"]=null;break;
                    case "Lens":frame["Lens"]=999;break;
                    case "Public":post["Photo"]!["Moment"]!["Participants"]=4;break;
                    case "Day":film["Developed"]=world.CurrentDate.AddDays(1).ToString("yyyy-MM-dd");break;
                    case "Ground":frame["Ground"]="Elsewhere";break;
                    default:frame["Moment"]!["Participants"]=1;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void Photograph_follows_the_performed_layer_revision_even_after_the_client_changes_colours()
    {
        var (world,sim,terms)=JointCoverTests.FirstIssue(photograph:true);
        var original=Assert.Single(world.Career!.Press!.Film!).Print;
        var key=new AccountKey(AccountKind.Author,terms.Artist.Value);
        Assert.Equal(original,Assert.Single(PublicIndex(world).Read(key,0)).Photo);
        var design=Assert.Single(world.StandDesigns);
        var first=design.Latest;
        var changed=first.Layers.Select(l=>l with { Colour=l.Colour==DesignColour.Red ? DesignColour.White : DesignColour.Red }).ToArray();
        sim.SetPersonalMode(false);
        var revision=sim.SaveStandDesign(terms.Client,design.Id,design.Name,first.SectorId,changed);
        Assert.Equal(2,revision.Latest.Number);
        var loaded=CivicSave(world);
        var exposure=Assert.Single(PublicIndex(loaded).Read(key,0)).Photo!;
        Assert.Equal(original,exposure);
        var filed=loaded.Choreographies.Single(c=>c.Outcome?.HistoryId==exposure.Moment.Source);
        Assert.Equal(1,filed.Design!.Revision);
        Assert.Equal(StandDesignGeometry.Pattern(first.Rows,first.Columns,first.Layers),filed.Pattern);
        Assert.False(filed.Pattern.SequenceEqual(StandDesignGeometry.Pattern(first.Rows,first.Columns,changed)));
    }

    [Fact]
    public void Photograph_requires_a_spare_hour_and_cannot_retroactively_attach_to_an_existing_share()
    {
        var (world,sim,game)=PhotographStart();
        var offer=sim.FrameDisplay(game.Id,PressLens.Detail)!;
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An uneven pattern.");
        sim.PublishDispatch(game.Id);
        sim.ClarifyDispatch(game.Id,"From the far side of the goal.");
        Assert.Equal(0,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(offer));
        sim.AdvanceTo(game.Date.AddDays(1));
        var tomorrow=sim.FrameDisplay(game.Id,PressLens.Detail)!;
        Assert.NotNull(tomorrow);
        sim.ShareDispatch(game.Id);
        Assert.Throws<InvalidOperationException>(()=>sim.DevelopDisplay(tomorrow));
        Assert.Null(CivicSave(world).Career!.Press!.Film);
    }
}
