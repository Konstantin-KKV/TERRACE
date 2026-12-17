using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState BerlinCopies()
    {
        var g=ArchiveLetter.Home.Group;
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        for(int i=0;i<2;i++)
        {
            var sim=CampaignSimulator.ForLivePilot(w);
            Assert.Null(sim.NextArchiveLetter(g));
            Assert.NotNull(sim.FoundingUnavailableReason(g,ArchiveLetter.Site,ArchiveLetter.Curator,BranchAutonomy.Supervised));
            var slot=sim.NextStandEvening(g)!;
            if(i==1) Assert.True(slot.Date.DayNumber-w.ArchiveLetters[0].On.DayNumber>=7);
            var night=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,slot.Date,null);
            Assert.Null(sim.NextArchiveLetter(g));
            sim.AdvanceTo(night.EventDate.AddDays(14));
            var offer=sim.NextArchiveLetter(g)!;
            Assert.NotNull(offer);
            Assert.Equal(night.Id,offer.Source);
            var position=w.Compact(g);
            var cash=w.Organizations[g].Cash;
            var proof=sim.PostArchiveLetter(g,offer);
            Assert.Throws<InvalidOperationException>(()=>sim.PostArchiveLetter(g,offer));
            Assert.Equal(position,w.Compact(g));
            Assert.Equal(cash,w.Organizations[g].Cash);
            Assert.Null(sim.HistoryTextFor(proof.Id,Charter(302).Group));
            sim.ReviewStand(g,StandMotion.Archive);
            w=CoastsLoad(w);
            Assert.Equal(i+1,w.ArchiveLetters.Count);
            Assert.Equal(i*3,w.Relationships.Single(t=>t.From==ArchiveLetter.Curator && t.To==ArchiveLetter.Editor).Trust);
        }
        return w;
    }

    [Theory]
    [InlineData(BranchAutonomy.Supervised)]
    [InlineData(BranchAutonomy.SelfGoverning)]
    public void Berlin_readers_elect_a_keeper_and_return_a_paid_programme_without_stadium_entry(BranchAutonomy autonomy)
    {
        var w=BerlinCopies();
        var sim=CampaignSimulator.ForLivePilot(w);
        var g=ArchiveLetter.Home.Group;
        Assert.NotNull(sim.FoundingUnavailableReason(g,ArchiveLetter.Site,ArchiveLetter.Printer,autonomy));
        Assert.True(sim.FoundBranch(g,ArchiveLetter.Site,ArchiveLetter.Curator,autonomy));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var link=w.OverseasRoom()!;
        Assert.Equal(autonomy,link.Autonomy);
        var id=link.BranchOrganizationId;
        Assert.Equal(3,w.Organizations[id].Members.Count);
        Assert.Equal(4,w.Organizations[g].Members.Count);
        Assert.Equal(ArchiveLetter.Curator,w.Organizations[id].LeaderId);
        Assert.True(w.CollectivePaused(id));
        Assert.False(w.TakesGroupPlace(id,ArchiveLetter.Reader));
        var cash=w.Organizations[g].Cash;
        sim.AllocateBranchBudget(g,id,35,null);
        Assert.Equal(cash-35,w.Organizations[g].Cash);
        w.SelectOrganization(id);
        var date=sim.NextRoomEvening(id)!.Date;
        var night=sim.ScheduleCommunityEvent(id,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
        Assert.Equal(0m,w.Organizations[id].Cash);
        sim.AdvanceTo(date.AddDays(1));
        var reply=sim.NextArchiveLetter(id)!;
        Assert.NotNull(reply);
        Assert.Equal(night.Id,reply.Source);
        var paper=sim.PostArchiveLetter(id,reply);
        w=CoastsLoad(w);
        Assert.Equal(3,w.ArchiveLetters.Count);
        Assert.Equal(6,w.Relationships.Single(t=>t.From==ArchiveLetter.Curator && t.To==ArchiveLetter.Editor).Trust);
        Assert.Equal(3,w.Collectibles.Count(c=>w.ArchiveLetters.Any(l=>l.Source==c.SourceEventId)));
        Assert.Single(w.Collectibles,c=>c.OwnerId==id && c.SourceEventId==night.Id);
        Assert.Equal(new[]{g,id},paper.RestrictedTo);
        Assert.DoesNotContain(w.PassportStamps,s=>w.Organizations[id].Members.ContainsKey(s.CharacterId));
        Assert.DoesNotContain(w.MatchdayPlans,p=>p.OrganizationId==id);
        Assert.Equal(StandPosition.Dormant,w.Compact(g)!.Result);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Null(sim.NextArchiveLetter(id));
        sim.AdvanceTo(new DateOnly(2028,1,1));
        Assert.Equal(3,CoastsLoad(w).ArchiveLetters.Count);
    }

    [Fact]
    public void Berlin_copy_needs_an_actual_evening_and_expires_before_a_late_answer()
    {
        var g=ArchiveLetter.Home.Group;
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var day=sim.NextStandEvening(g)!.Date;
        sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.AdvanceTo(day.AddDays(28));
        var old=sim.NextArchiveLetter(g)!;
        Assert.NotNull(old);
        sim.AdvanceTo(day.AddDays(29));
        Assert.Null(sim.NextArchiveLetter(g));
        Assert.Throws<InvalidOperationException>(()=>sim.PostArchiveLetter(g,old));
        Assert.Empty(CoastsLoad(w).ArchiveLetters);
    }

    [Fact]
    public void Berlin_archive_rejects_lost_duplicated_or_exposed_proofs()
    {
        var w=BerlinCopies();
        Assert.True(CampaignSimulator.ForLivePilot(w).FoundBranch(ArchiveLetter.Home.Group,ArchiveLetter.Site,
            ArchiveLetter.Curator,BranchAutonomy.Supervised));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            foreach(var edit in new Action<JsonObject>[]
            {
                j=>j["FormatVersion"]=120,
                j=>j.Remove("ArchiveLetters"),
                j=>j["ArchiveLetters"]![1]!["Source"]=j["ArchiveLetters"]![0]!["Source"]!.DeepClone(),
                j=>j["ArchiveLetters"]![1]!["Prior"]=null,
                j=>j["ArchiveLetters"]![0]!["On"]="2025-01-02",
                j=>j["ArchiveLetters"]![1]!["Edition"]=0,
                j=>j["ArchiveLetters"]!.AsArray().Add(j["ArchiveLetters"]![1]!.DeepClone()),
                j=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==ArchiveLetter.Evidence)!["RestrictedTo"]=null,
                j=>j["Characters"]!.AsArray().First(h=>h!["Name"]!.GetValue<string>()=="Nina Rudak")!["Locality"]="Novopolotsk",
                j=>j["RegionalBranches"]![0]!["SiteId"]="millhaven"
            })
            {
                var j=JsonNode.Parse(original)!.AsObject();
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
