using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(1001,true,false)]
    [InlineData(1002,true,false)]
    [InlineData(1001,false,false)]
    [InlineData(1002,false,false)]
    [InlineData(1002,true,true)]
    public void Derby_publication_uses_attendance_and_keeps_unpublished_captions_private(int slot,bool reserve,bool leave)
    {
        var w=TwoLanguageTable(slot);
        var sim=CampaignSimulator.ForLivePilot(w);
        var g=EditorialRegister.Group(slot);
        var own=w.Organizations[g];
        var day=w.CurrentDate;
        var offer=sim.InterviewOffer(OralEdition.DerbyCaptions)!;
        Assert.NotNull(offer);
        var before=w.PersonalBalance(w.Career!.CharacterId);
        var page=sim.RecordInterview(offer);
        Assert.Equal(before-offer.Work.Cost-6m,w.PersonalBalance(page.Editor));
        Assert.Equal(own.Cash,w.Organizations[g].Cash);
        Assert.Null(page.DerbyReport(w));
        var match=OralLeaf.NextDerby(w,g,day)!;
        Assert.Equal(match.Id,page.Derby);
        var home=match.HomeClubId==own.ClubId;
        Assert.True(home || match.AwayClubId==own.ClubId);
        Assert.Null(sim.InterviewOffer(OralEdition.DerbyCaptions));
        sim.SetPersonalMode(false);
        var ordinary=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,day.AddDays(5));
        Assert.Equal(0,ordinary.StoriesFromInterviews);
        sim.AdvanceTo(match.Date.AddDays(-3));
        if(reserve) sim.ConfirmMatchdayPlan(g,match.Id,home ? MatchdayPlanCatalog.HomeBanner : LeagueCalendar.LocalBus);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(match.Date.AddDays(-1));
        Assert.Null(page.DerbyReport(w));
        // A controlled one-person absence before the guest list is finalised.
        if(leave) w.Organizations[g].Members[page.Partner!.Value]=MembershipStatus.InactiveMember;
        if(Environment.GetEnvironmentVariable("TERRACE_QA_DERBY_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,leave ? "one.json" : $"derby-{slot}-{reserve}.json");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        int Trust(CharacterId id)=>w.Relationships.Single(e=>e.From==id && e.To==page.Editor).Trust;
        var second=page.Partner!.Value;
        var start=(Trust(page.Host),Trust(second));
        sim.AdvanceTo(match.Date);
        var proof=page.DerbyReport(w)!;
        Assert.NotNull(proof);
        Console.WriteLine($"CAPTIONS {slot} {match.Date} home={home} reserved={reserve} signed={proof.Signed.Count} trust={start} => {(Trust(page.Host),Trust(second))}");
        Assert.Equal(leave ? 1 : reserve ? 2 : 0,proof.Signed.Count);
        if(leave) Assert.Equal(page.Host,Assert.Single(proof.Signed));
        Assert.Equal(start.Item1+(reserve ? 2 : 0),Trust(page.Host));
        Assert.Equal(start.Item2+(reserve && !leave ? 2 : 0),Trust(second));
        Assert.Equal(proof.Receipt.Id,Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence).Id);
        Assert.Empty(proof.Receipt.RestrictedTo!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(141,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=139);
            Reject(j=>j["PersonalCareer"]!["OralHistory"]![0]!["Derby"]=null);
            Reject(j=>j["PersonalCareer"]!["OralHistory"]![0]!["Derby"]!["Value"]=w.Fixtures.First(f=>f.Id!=match.Id).Id.Value);
            Reject(j=>j["History"]!.AsArray().Single(e=>e!["Type"]!.GetValue<string>()==OralLeaf.UseEvidence)!["Description"]="Changed");
        });
        sim.SetPersonalMode(true);
        sim.AdvanceTo(day.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(page,Assert.Single(w.Career!.OralHistory!));
        Assert.Equal(proof.Receipt.Id,page.DerbyReport(w)!.Receipt.Id);
        Assert.Equal(proof.Signed,page.DerbyReport(w)!.Signed);
        Assert.Single(w.History,h=>h.Type==OralLeaf.UseEvidence);
    }
}
