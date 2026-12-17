using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly OrganizationId KemerTable = EditorialRegister.Group(1101);
    private static CharacterId AtKemer(WorldState w,int slot) =>
        w.Organizations[KemerTable].Members.Keys.OrderBy(id=>id.Value).ElementAt(slot);

    private static CommunityEvent Evening(WorldState w, int days=3)
    {
        var sim=CampaignSimulator.ForLivePilot(w);
        var date=w.CurrentDate.AddDays(days);
        var quote=sim.PreviewCommunityEvent(KemerTable,CommunityEventKind.Culture,CommunityEventScale.Local,date);
        var game=sim.ScheduleCommunityEvent(KemerTable,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
        sim.AdvanceTo(date);
        var done=w.CommunityEvents.Single(e=>e.Id==game.Id);
        Assert.Equal(quote.Lineage,done.Outcome!.Lineage);
        Assert.Equal(quote.EstimatedImpact,done.Outcome.Impact);
        return done;
    }

    private static WorldState OldProgramme()
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,99,KemerTable);
        var sim=CampaignSimulator.ForLivePilot(w);
        foreach(var i in new[]{2,3}) sim.ChangeMembershipStatus(KemerTable,AtKemer(w,i),MembershipStatus.InactiveMember);
        Assert.Null(Evening(w).Outcome!.TraditionHistoryId);
        Assert.NotNull(Evening(w).Outcome!.TraditionHistoryId);
        return CoastsLoad(w);
    }

    [Fact]
    public void Story_links_count_calendar_years_and_require_real_witnesses()
    {
        var w=OldProgramme();
        var last=w.CommunityEvents.Last(e=>e.OrganizationId==KemerTable);
        var all=Enumerable.Range(0,4).Select(i=>AtKemer(w,i)).ToArray();
        StoryLineage At(int years,int days,params int[] people) => StoryLineage.From(w,last,
            last.EventDate.AddYears(years).AddDays(days),people.Select(i=>all[i]).ToArray());
        Assert.Equal(StoryStage.Kept,At(2,0,0,1).Stage);
        Assert.Equal(StoryStage.Fading,At(2,1,1,0).Stage);
        Assert.Equal(1,At(4,0,0,1).Stories);
        Assert.Equal(StoryStage.Dormant,At(4,1,0,1).Stage);
        Assert.Equal(0,At(4,1,2,3).Stories);
        Assert.Equal(StoryStage.NewAudience,At(1,0,2,3).Stage);
        Assert.Equal(StoryStage.Dormant,At(5,0,1,2).Stage);
        Assert.Equal(At(5,0,2,0,3),At(5,0,3,2,0));
        Assert.Equal(all[3],At(5,0,2,0,3).Successor);
        Assert.Equal(all[0],At(5,0,2,0,3).Witness);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Story_links_can_be_rebuilt_after_five_years_and_keep_the_original_programme(bool invite)
    {
        var w=OldProgramme();
        var previous=w.CommunityEvents.Last(e=>e.OrganizationId==KemerTable).Outcome!.CollectibleId!.Value;
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2031,7,10));
        w=CoastsLoad(w);
        if(invite) CampaignSimulator.ForLivePilot(w).ChangeMembershipStatus(KemerTable,AtKemer(w,2),MembershipStatus.RegularMember);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_STORY_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,invite?"handoff.json":"lapse.json");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        var actual=Evening(w);
        var receipt=actual.Outcome!.Lineage!;
        Assert.Equal(previous,receipt.Previous);
        Assert.Equal(invite ? StoryStage.HandedOn : StoryStage.Dormant,receipt.Stage);
        Assert.Equal(invite ? 3 : 0,receipt.Stories);
        Assert.Equal(invite ? AtKemer(w,2) : (CharacterId?)null,receipt.Successor);
        w=CoastsLoad(w);
        Assert.Equal(receipt,w.CommunityEvents.Single(c=>c.Id==actual.Id).Outcome!.Lineage);
        Assert.Equal(invite ? StoryStage.Kept : StoryStage.Rebuilding,Evening(w).Outcome!.Lineage!.Stage);
        Assert.Equal(3,Evening(w).Outcome!.Lineage!.Stories);
        var loaded=CoastsLoad(w);
        Assert.Single(loaded.CommunityEvents,e=>e.OrganizationId==KemerTable && e.Outcome?.TraditionHistoryId!=null);
        Assert.Single(loaded.Collectibles,c=>c.Id==previous);
        Console.WriteLine($"STORY {receipt.Stage} stories={receipt.Stories} total={actual.Outcome!.Impact} cash={loaded.Organizations[KemerTable].Cash}");
    }

    [Fact]
    public void Story_links_follow_attendance_and_reject_detached_or_falsified_copies()
    {
        var w=OldProgramme();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.ChangeMembershipStatus(KemerTable,AtKemer(w,2),MembershipStatus.ActiveMember);
        var day=w.CurrentDate.AddDays(4);
        var quote=sim.PreviewCommunityEvent(KemerTable,CommunityEventKind.Culture,CommunityEventScale.Local,day);
        Assert.Equal(StoryStage.HandedOn,quote.Lineage!.Stage);
        var e=sim.ScheduleCommunityEvent(KemerTable,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.ChangeMembershipStatus(KemerTable,AtKemer(w,2),MembershipStatus.InactiveMember);
        sim.AdvanceTo(day);
        Assert.Equal(StoryStage.Kept,w.CommunityEvents.Single(item=>item.Id==e.Id).Outcome!.Lineage!.Stage);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                var outcome=j["CommunityEvents"]!.AsArray().Single(n=>n!["Id"]!.GetValue<Guid>()==e.Id.Value)!["Outcome"]!;
                edit(outcome);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(o=>o["Lineage"]=null);
            Reject(o=>o["Lineage"]!["Stage"]=(int)StoryStage.HandedOn);
            Reject(o=>o["Lineage"]!["Previous"]!["Value"]=Guid.Empty);
            Reject(o=>o["Lineage"]!["Witness"]!["Value"]=AtKemer(w,2).Value);
        });
    }
}
