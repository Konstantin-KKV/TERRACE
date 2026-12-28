using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState PortBooks(bool welcome,int seed=99,bool reverse=false)
    {
        var w=PortClosure(seed);
        var sponsor=w.NorthportLease!.Visitor;
        var sim=new CampaignSimulator(w);
        var a=sim.SponsorHarbour(sponsor,reverse ? HarbourBid.Printers : HarbourBid.Dockers);
        var b=sim.SponsorHarbour(sponsor,reverse ? HarbourBid.Dockers : HarbourBid.Printers);
        Assert.Null(sim.PortRenewal(sponsor));
        var host=sim.ArrangeInternationalProgram(sponsor,InternationalProgramKind.HostExchange,a.Group);
        if(welcome) sim.ConfirmMatchdayPlan(sponsor,host.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        Assert.Null(sim.PortRenewal(sponsor));
        var visit=sim.ArrangeInternationalProgram(sponsor,InternationalProgramKind.VisitAbroad,b.Group);
        sim.ConfirmMatchdayPlan(sponsor,visit.FixtureId,MatchdayPlanCatalog.InternationalRail);
        Assert.Null(sim.PortRenewal(sponsor));
        sim.AdvanceTo(w.Fixtures.Single(f=>f.Id==visit.FixtureId).Date);
        return CivicSave(w);
    }

    [Theory]
    [InlineData(true,false,false,99)]
    [InlineData(true,true,false,99)]
    [InlineData(false,false,false,99)]
    [InlineData(false,true,false,99)]
    [InlineData(true,false,true,2026)]
    [InlineData(true,true,true,18)]
    public void Port_review_preserves_two_histories_but_only_the_eligible_clubs_can_play(
        bool welcome,bool support,bool reverse,int seed)
    {
        var world=PortBooks(welcome,seed,reverse);
        var sponsor=world.NorthportLease!.Visitor;
        var play=new CampaignSimulator(world);
        var terms=play.PortRenewal(sponsor);
        Assert.NotNull(terms);
        Assert.Equal(welcome,terms.Shared);
        Assert.Equal(welcome?20:40,terms.Gap());
        Assert.Equal(reverse?HarbourBid.Printers.Club:HarbourBid.Dockers.Club,terms.Short.Club);
        Assert.Equal(2,terms.Host.Attended);
        Assert.Null(play.PortRenewal(terms.Host.End));
        var receipts=world.InternationalPrograms.Select(i=>i.Outcome!.HistoryId).ToArray();
        var original=world.PortRegistrations.ToArray();
        var cash=world.Organizations[sponsor].Cash;
        if(seed==99 && !support) MotionSlot(world,welcome?"joint":"arrears");
        Assert.Throws<InvalidOperationException>(()=>play.FilePortReview(terms with {Shared=!welcome}));
        var file=play.FilePortReview(terms);
        Assert.Throws<InvalidOperationException>(()=>play.FilePortReview(terms));
        Assert.Equal(CampaignSimulator.PortPaused,
            play.PreviewInternationalProgram(sponsor,InternationalProgramKind.HostExchange,terms.Short.End).UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInternationalProgram(sponsor,
            InternationalProgramKind.HostExchange,terms.Host.End));
        play.AdvanceTo(terms.Due().AddDays(-1));
        Assert.False(world.ClubDissolved(terms.Short.Club,world.CurrentDate));
        if(support)
        {
            play.SupportPort(file);
            Assert.Throws<InvalidOperationException>(()=>play.SupportPort(file));
        }
        world=CivicSave(world);
        play=new CampaignSimulator(world);
        play.AdvanceTo(terms.Due());
        world=CivicSave(world);
        play=new CampaignSimulator(world);
        var decision=world.NorthportLease!.Review!.Ruling!;
        var verdict=support ? PortVerdict.Independent : welcome ? PortVerdict.Combined : PortVerdict.Insolvent;
        Assert.Equal(verdict,decision.Decision);
        Assert.Equal(cash-(support ? terms.Gap() : 0),world.Organizations[sponsor].Cash);
        Assert.Equal(!support,world.ClubDissolved(terms.Short.Club,terms.Due()));
        Assert.False(world.ClubDissolved(terms.Short.Club,terms.Due().AddDays(-1)));
        Assert.False(world.ClubDissolved(terms.Host.Club,terms.Due()));
        Assert.False(world.IsDissolved(terms.Short.End));
        Assert.Equal(original,world.PortRegistrations);
        Assert.Throws<InvalidOperationException>(()=>play.SupportPort(file));
        Assert.Null(play.PortRenewal(sponsor));
        Assert.Single(world.History,e=>e.Id==decision.Id && e.Date==terms.Due());
        Assert.Equal(2,play.ArchiveLineage(sponsor,decision.Id).Count());
        var next=play.PreviewInternationalProgram(sponsor,InternationalProgramKind.HostExchange,terms.Short.End);
        if(support) Assert.Null(next.UnavailableReason);
        else
        {
            Assert.Equal(CampaignSimulator.PortEnded,next.UnavailableReason);
            Assert.Throws<InvalidOperationException>(()=>play.ArrangeInternationalProgram(sponsor,next.Kind,terms.Short.End));
        }
        var actual=support ? terms.Short : terms.Host;
        var series=play.ArrangeInternationalProgram(sponsor,InternationalProgramKind.HostExchange,actual.End);
        Assert.Equal(actual.Club,world.Fixtures.Single(f=>f.Id==series.FixtureId).AwayClubId);
        play.AdvanceTo(terms.Due().AddYears(5));
        world=CivicSave(world);
        Assert.Equal(receipts,world.InternationalPrograms.Take(receipts.Length).Select(p=>p.Outcome!.HistoryId));
        Assert.Equal(original,world.PortRegistrations);
        Assert.Equal(decision,world.NorthportLease!.Review!.Ruling);
        Assert.Single(world.History,e=>e.Id==decision.Id);
        Assert.True(world.ClubDissolved(HarbourLease.Northport,world.CurrentDate));
    }

    [Fact]
    public void Port_review_rejects_rewritten_accounts_verdict_grant_expiry_and_duplicate_sources()
    {
        var w=PortBooks(true);
        var sim=new CampaignSimulator(w);
        var owner=w.NorthportLease!.Visitor;
        var ask=sim.PortRenewal(owner)!;
        sim.AdvanceTo(ask.Filed.AddDays(28));
        var renewal=sim.PortRenewal(owner)!;
        var expired=CivicSave(w);
        var later=new CampaignSimulator(expired);
        later.AdvanceTo(ask.Filed.AddDays(29));
        Assert.Null(later.PortRenewal(owner));
        var opened=sim.FilePortReview(renewal);
        var cash=w.Organizations[owner];
        w.Organizations[owner]=cash with {Cash=renewal.Gap()-0.01m};
        Assert.False(sim.CanSupportPort(opened));
        Assert.Throws<InvalidOperationException>(()=>sim.SupportPort(opened));
        w.Organizations[owner]=cash;
        sim.SupportPort(opened);
        sim.AdvanceTo(renewal.Due());
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            foreach(var key in new[]{"receipts","decision","version","duplicate","fee","deadline","remove"})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(292,j["FormatVersion"]!.GetValue<int>());
                var file=j["NorthportLease"]!["Review"]!;
                var terms=file["Terms"]!;
                switch(key)
                {
                    case "version": j["FormatVersion"]=291;break;
                    case "receipts": terms["Short"]!["Attended"]=8;break;
                    case "decision": file["Ruling"]!["Decision"]=2;break;
                    case "duplicate": terms["Host"]=terms["Short"]!.DeepClone();break;
                    case "fee": j["Transactions"]!.AsArray().First(t=>t!["Category"]!.GetValue<string>()==PortTerms.Purpose)!["Amount"]=-1;break;
                    case "deadline": file["Aid"]!["PaidOn"]=renewal.Due().ToString("yyyy-MM-dd");break;
                    case "remove": j["NorthportLease"]!.AsObject().Remove("Review");break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
