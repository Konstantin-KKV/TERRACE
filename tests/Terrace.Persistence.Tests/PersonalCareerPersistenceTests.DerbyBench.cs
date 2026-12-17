using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(1502,"meet")]
    [InlineData(1503,"meet")]
    [InlineData(1502,"withdraw")]
    [InlineData(1503,"absent")]
    [InlineData(1502,"skip")]
    public void Varzea_a_bench_needs_both_paid_admissions_and_keeps_each_interview_private(int slot,string option)
    {
        var g=EditorialRegister.Group(slot);
        var w=TwoLanguageTable(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        var open=w.CurrentDate;
        var offer=sim.InterviewOffer(OralEdition.BenchInvitation);
        Assert.NotNull(offer);
        var start=w.PersonalBalance(w.Career!.CharacterId);
        var cash=w.Organizations[g].Cash;
        var page=sim.RecordInterview(offer);
        Assert.Equal(cash,w.Organizations[g].Cash);
        Assert.Equal(start-offer.Work.Cost-4m,w.PersonalBalance(page.Editor));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordInterview(offer));
        Assert.Null(sim.InterviewOffer(OralEdition.Shared));
        var match=OralLeaf.NextDerby(w,g,open)!;
        Assert.Equal(new DateOnly(2026,9,20),match.Date);
        Assert.Equal(match.Id,page.Derby);
        Assert.Null(page.DerbyReport(w));
        Assert.Null(page.BenchReport(w));
        sim.SetPersonalMode(false);
        var normal=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,open.AddDays(4));
        Assert.Equal(0,normal.StoriesFromInterviews);
        sim.AdvanceTo(match.Date.AddDays(-4));
        if(option!="skip")
            sim.ConfirmMatchdayPlan(g,match.Id,slot==1502 ? LeagueCalendar.LocalBus : MatchdayPlanCatalog.HomeBanner);
        if(option=="withdraw") sim.CancelAwayTravel(g,match.Id);
        sim.AdvanceTo(match.Date.AddDays(-1));
        var other=EditorialRegister.Group(slot==1502 ? 1503 : 1502);
        Assert.Contains(w.MatchdayPlans,p=>p.OrganizationId==other && p.FixtureId==match.Id && p.Cancellation==null);
        CharacterId Volunteer(int number)=>w.Organizations[EditorialRegister.Group(number)].Members.Keys.OrderBy(id=>id.Value).First();
        var iara=Volunteer(1502);
        var gil=Volunteer(1503);
        if(option=="absent") w.Organizations[g].Members[gil]=MembershipStatus.InactiveMember;
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Null(page.BenchReport(w));
        Assert.Equal(0,sim.OutlookFor(g,match.Id)!.SharedBenches);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_BENCH_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,$"bench-{slot}-{option}.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        int Trust(CharacterId from,CharacterId to)=>w.Relationships.SingleOrDefault(r=>r.From==from && r.To==to)?.Trust ?? 0;
        var before=(Trust(iara,gil),Trust(gil,iara));
        sim.AdvanceTo(match.Date);
        var proof=page.BenchReport(w)!;
        Assert.NotNull(proof);
        var arrived=option=="meet";
        Assert.Equal((iara,gil,arrived),(proof.Iara,proof.Gil,proof.Met));
        var add=arrived ? 3 : 0;
        Assert.Equal((before.Item1+add,before.Item2+add),(Trust(iara,gil),Trust(gil,iara)));
        Assert.Null(page.DerbyReport(w));
        Assert.Null(page.FirstReading(w));
        Assert.Empty(proof.Receipt.RestrictedTo!);
        Assert.Equal(proof.Receipt.Id,Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence).Id);
        Console.WriteLine($"BENCH {slot} {option} met={proof.Met} {before} => {(Trust(iara,gil),Trust(gil,iara))}");
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(150,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=149);
            Reject(j=>j["PersonalCareer"]!["OralHistory"]![0]!["Derby"]=null);
            Reject(j=>j["PersonalCareer"]!["OralHistory"]![0]!["Edition"]=7);
            Reject(j=>j["History"]!.AsArray().Single(e=>e!["Type"]!.GetValue<string>()==OralLeaf.UseEvidence)!["Description"]="Changed");
        });
        sim.AdvanceTo(new DateOnly(2026,12,30));
        var next=OralLeaf.NextDerby(w,g,w.CurrentDate);
        Assert.NotNull(next);
        Assert.Equal(new DateOnly(2027,4,11),next.Date);
        var expected=sim.OutlookFor(g,next.Id)!;
        Assert.True(expected.SharedCity);
        Assert.Equal(1,expected.Meetings);
        Assert.Equal(arrived ? 1 : 0,expected.SharedBenches);
        Assert.Equal(arrived ? 1 : 0,sim.OutlookFor(other,next.Id)!.SharedBenches);
        Assert.Equal(0,sim.OutlookFor(g,match.Id)!.SharedBenches);
        Console.WriteLine($"BENCH NEXT {slot} {next.Date} count={expected.SharedBenches}");
        var look=w.Fixtures.First(f=>f.Date>w.CurrentDate && f.HomeClubId==w.Organizations[g].ClubId &&
            f.AwayClubId!=w.Organizations[other].ClubId);
        Assert.Equal(0,sim.OutlookFor(g,look.Id)!.SharedBenches);
        sim.AdvanceTo(open.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(page,Assert.Single(w.Career!.OralHistory!));
        Assert.Equal(proof.Receipt.Id,page.BenchReport(w)!.Receipt.Id);
        Assert.Equal(arrived,page.BenchReport(w)!.Met);
        var later=CampaignSimulator.ForLivePilot(w).OutlookFor(g,next.Id)!;
        Assert.Equal(expected.SharedBenches,later.SharedBenches);
        Assert.Equal(expected.Meetings,later.Meetings);
        Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence);
    }
}
