using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,Fixture Match,OrganizationId Group) HomeDesk(string? song=null)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var f=sim.UpcomingMatchdays(owner).First();
        sim.AdvanceTo(f.Date.AddDays(-5));
        sim.RecruitMember(owner,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")));
        sim.ConfirmMatchdayPlan(owner,f.Id,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,f.Id,ChoreographyCatalog.CardStripes);
        if(song!=null) sim.PrepareChant(owner,f.Id,song,song==ChantCatalog.TwoEndsEcho);
        sim.BeginPersonalCareer(Mikhail);
        sim.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket);
        return (world,sim,f,owner);
    }

    [Theory]
    [InlineData(ChantCatalog.NorthBankPulse)]
    [InlineData(ChantCatalog.TwoEndsEcho)]
    [InlineData(null)]
    public void Recorded_voices_belong_only_to_the_played_fixture(string? motif)
    {
        var (world,sim,game,owner)=HomeDesk(motif);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_SONG_OUT") is {Length:>0} folder)
        {
            var slot=Path.Combine(folder,(motif ?? "quiet")+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(slot));
            new JsonCampaignStore().Save(world,slot,compress:false);
        }
        sim.AdvanceTo(game.Date);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(restored);
            var next=play.UpcomingMatchdays(owner).First();
            Assert.NotEqual(game.Id,next.Id);
            var songs=play.ChantsOf(owner);
            Assert.DoesNotContain(songs,p=>p.FixtureId==next.Id);
            if(motif==null) Assert.Empty(songs);
            else
            {
                var recorded=Assert.Single(songs);
                Assert.Equal(game.Id,recorded.FixtureId);
                Assert.Equal(motif,recorded.MotifId);
                Assert.NotEmpty(recorded.Outcome!.Voices);
                Assert.True(recorded.Outcome.CrowdIntensity>0);
            }
        });
    }

    private static HomeStock Section(CampaignSimulator sim,Fixture game,HomeSection section,OrganizationId? owner=null)=>
        sim.HomePlaces(game.Id,owner)!.Inventory.Single(i=>i.Section==section);

    [Theory]
    [InlineData(HomeSection.Public,false)]
    [InlineData(HomeSection.Gallery,false)]
    [InlineData(HomeSection.Level,false)]
    [InlineData(HomeSection.Level,true)]
    public void Home_exchange_private_place_reduces_the_crew_but_preserves_one_paid_entry(HomeSection seat,bool release)
    {
        var (w,sim,f,g)=HomeDesk();
        if(seat==HomeSection.Gallery && Environment.GetEnvironmentVariable("TERRACE_QA_END_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"paid.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        var original=sim.ProjectedMatchdayMembers(g,f.Id);
        Assert.Contains(Mikhail,original);
        var money=w.Transactions.ToArray();
        var offer=Section(sim,f,seat).Option!;
        Assert.Null(sim.HomePlaces(f.Id,g));
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeHome(offer with {Number=2}));
        var held=sim.ExchangeHome(offer);
        Assert.DoesNotContain(Mikhail,sim.ProjectedMatchdayMembers(g,f.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeHome(offer));
        if(release)
        {
            var back=Section(sim,f,seat).Option!;
            Assert.True(back.Return);
            sim.ExchangeHome(back);
            Assert.Equal(original,sim.ProjectedMatchdayMembers(g,f.Id));
            Assert.Throws<InvalidOperationException>(()=>sim.ExchangeHome(back));
        }
        var next=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(next);
        play.SetPersonalMode(false);
        var platform=Section(play,f,HomeSection.Level,g);
        bool free=release || seat!=HomeSection.Level;
        Assert.Equal(free,platform.Option!=null);
        Assert.Null(Section(play,f,HomeSection.Gallery,g).Option);
        if(free) play.ExchangeHome(platform.Option!);
        Assert.Equal(money,next.Transactions);
        play.SetPersonalMode(true);
        var after=CoastsLoad(next);
        var live=CampaignSimulator.ForLivePilot(after);
        live.AdvanceTo(f.Date.AddDays(2));
        var stamped=Assert.Single(after.PassportStamps,s=>s.FixtureId==f.Id && s.CharacterId==Mikhail);
        Assert.Equal(!release,stamped.PersonalTripId.HasValue);
        Assert.Equal(release ? original.Count : original.Count-1,live.MatchdayPlanFor(g,f.Id)!.Outcome!.Attendance);
        Assert.Equal(1,Section(live,f,HomeSection.Level).Scanned);
        var print=live.FrameDisplay(f.Id,PressLens.Panorama);
        Assert.Equal(seat==HomeSection.Gallery,print!=null);
        if(print!=null)
        {
            var hours=live.PersonalFreeHours(after.CurrentDate);
            live.DevelopDisplay(print);
            Assert.Equal(hours-1,live.PersonalFreeHours(after.CurrentDate));
            Assert.Throws<InvalidOperationException>(()=>live.DevelopDisplay(print));
            var later=CoastsLoad(after);
            CampaignSimulator.ForLivePilot(later).AdvanceTo(f.Date.AddYears(5));
            Assert.Equal(print,Assert.Single(CoastsLoad(later).Career!.Press!.Film!));
        }
        var end=CoastsLoad(after);
        Assert.Equal(release ? held with {Released=held.Filed} : held,end.Career!.Trips[0].Place);
    }

    [Fact]
    public void Home_exchange_expired_offer_and_absence_cannot_produce_a_photograph()
    {
        var (w,sim,f,g)=HomeDesk();
        var old=Section(sim,f,HomeSection.Gallery).Option!;
        sim.AdvanceTo(f.Date.AddDays(-1));
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeHome(old));
        sim.ExchangeHome(Section(sim,f,HomeSection.Gallery).Option!);
        w.Career!.Health=1;
        sim.AdvanceTo(f.Date);
        Assert.Null(sim.FrameDisplay(f.Id,PressLens.Detail));
        Assert.False(sim.HomePlaces(f.Id)!.Used);
        Assert.Equal(0,Section(sim,f,HomeSection.Gallery).Scanned);
        Assert.Null(Section(sim,f,HomeSection.Gallery).Option);
        Assert.DoesNotContain(CoastsLoad(w).PassportStamps,s=>s.CharacterId==Mikhail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Home_exchange_can_be_reassigned_after_refund_or_a_pledge(bool vote)
    {
        (WorldState,CampaignSimulator,Fixture,OrganizationId) BeforeNotice()
        {
            var (world,engine,game)=ReportStart(true);
            return (world,CampaignSimulator.ForLivePilot(world),game,world.SelectedOrganizationId!.Value);
        }
        var (w,sim,f,g)=vote ? PaidPledge() : BeforeNotice();
        sim.ExchangeHome(Section(sim,f,HomeSection.Level).Option!);
        if(vote) sim.ReplyToBoycott(sim.PreviewBoycottReply(f.Id)!,false);
        else
        {
            sim.SetPersonalMode(false);
            sim.FollowClubTransition(g);
            sim.SetPersonalMode(true);
            Assert.True(w.RequiresIdentification(f,Mikhail));
            sim.ReturnPersonalTicket(f.Id,sim.PreviewTicketReturn(f.Id)!);
        }
        Assert.False(sim.HomePlaces(f.Id)!.Active);
        sim.SetPersonalMode(false);
        sim.ExchangeHome(Section(sim,f,HomeSection.Level,g).Option!);
        var next=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(next);
        play.AdvanceTo(f.Date);
        var end=CoastsLoad(next);
        Assert.DoesNotContain(end.PassportStamps,s=>s.CharacterId==Mikhail);
        Assert.Equal(1,Section(play,f,HomeSection.Level,g).Issued);
    }

    [Fact]
    public void Home_exchange_rejects_replaced_section_private_receipt_and_phantom_return()
    {
        var (w,sim,f,g)=HomeDesk();
        sim.ExchangeHome(Section(sim,f,HomeSection.Level).Option!);
        sim.ExchangeHome(Section(sim,f,HomeSection.Level).Option!);
        sim.SetPersonalMode(false);
        sim.ExchangeHome(Section(sim,f,HomeSection.Level,g).Option!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Stub(JsonNode j)=>j["PersonalCareer"]!["Trips"]![0]!["Place"]!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(t=>t!["Type"]!.GetValue<string>()==SectionSwap.Taken)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=159,
                j=>Stub(j)["Section"]=1,
                j=>Stub(j)["Venue"]!["Value"]=GroundTransfer.Wharf.Id.Value,
                j=>Stub(j)["Number"]=0,
                j=>Stub(j)["Released"]=null,
                j=>Note(j)["RestrictedTo"]=null,
                j=>Note(j)["RelatedEntityIds"]![2]=Guid.Empty,
                j=>{var a=j["History"]!.AsArray();var row=Note(j);a.Remove(row);a.Add(row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(160,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
