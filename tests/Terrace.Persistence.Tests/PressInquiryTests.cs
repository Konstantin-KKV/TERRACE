using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PressInquiryTests
{
    private static WorldState Reload(WorldState world)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    private static WireIssue Paper(WorldState w,int issue, WireScope scope = WireScope.National) =>
        w.Wire!.Issues.Single(i => i.Scope == scope && i.Number == issue);

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(11, true, false)]
    [InlineData(29, false, false)]
    public void The_issue_cutoff_excludes_later_transfers_decisions_and_enforcement(int july, bool moved, bool ruled)
    {
        var w = CampaignFactory.CreateNewCampaign(15);
        var owner = w.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.StartWire();
        sim.AdvanceTo(new DateOnly(2026,7,july));
        var story = sim.FollowClubTransition(owner);
        sim.AdvanceTo(new DateOnly(2026,8,1));
        var paper = Paper(w,1);
        var old = Assert.IsType<PressInquiry>(sim.ReadPressInquiry(owner,paper));
        Assert.Equal(story.AnnouncementId,old.Announcement);
        Assert.Equal(story.TransferOn,old.Due);
        Assert.Equal(new DateOnly(2026,7,31),old.AsOf);
        Assert.Equal(moved,old.Transfer.HasValue);
        Assert.Equal(ruled,old.Ruling.HasValue);
        Assert.Null(old.Enacted);
        Assert.Null(old.Clearance);
        Assert.Equal(old,sim.ReadPressInquiry(owner,Paper(w,1,WireScope.Club)));
        Assert.Null(sim.ReadPressInquiry(owner,Paper(w,1,WireScope.City)));
        Assert.Null(sim.ReadPressInquiry(owner,paper with { Readers = paper.Readers+1 }));
        Assert.Null(sim.ReadPressInquiry(default,paper));
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var after = Reload(w);
        var resumed = CampaignSimulator.ForLivePilot(after);
        Assert.Equal(old,resumed.ReadPressInquiry(owner,Paper(after,1)));
        var fresh = Assert.IsType<PressInquiry>(resumed.ReadPressInquiry(owner,Paper(after,3)));
        var ruling = after.ClubTransitions.Single().AccessReviews!.First().Decision!;
        Assert.NotNull(fresh.Transfer);
        Assert.Equal(ruling.Implemented,fresh.Enacted);
        Assert.NotNull(fresh.Enacted);
        Assert.Equal(ruling.After,fresh.Terms);
        Assert.Equal(ruling.EffectiveOn,fresh.Effective);
        Assert.Equal(fresh.Enacted,fresh.Lead);
        Assert.Null(fresh.Clearance);
        var index = after.History.FindIndex(h=>h.Id == fresh.Enacted);
        var item = after.History[index];
        after.History[index] = item with { RestrictedTo = [owner] };
        Assert.Null(resumed.ReadPressInquiry(owner,Paper(after,3))!.Enacted);
        after.History[index] = item with { RelatedEntityIds = [story.Id.Value] };
        Assert.Null(resumed.ReadPressInquiry(owner,Paper(after,3))!.Enacted);
        after.History.Add(item);
        Assert.Null(resumed.ReadPressInquiry(owner,Paper(after,3))!.Enacted);
    }

    [Fact]
    public void International_licence_has_its_own_day_and_does_not_change_the_admission_order()
    {
        var world = CampaignFactory.CreateNewCampaign(15);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.StartWire();
        sim.FollowClubTransition(owner);
        sim.AdvanceTo(new DateOnly(2026,7,30));
        sim.RequestFederationReview(owner);
        sim.AdvanceTo(new DateOnly(2026,9,1));
        var after = Reload(world);
        var live = CampaignSimulator.ForLivePilot(after);
        var old = live.ReadPressInquiry(owner,Paper(after,1))!;
        var current = live.ReadPressInquiry(owner,Paper(after,2))!;
        Assert.Null(old.Clearance);
        Assert.Null(old.Cleared);
        Assert.Equal(old.Ruling,current.Ruling);
        Assert.NotNull(current.Clearance);
        Assert.Equal(after.ClubTransitions.Single().Federation!.ClearanceId,current.Clearance);
        Assert.Equal(new DateOnly(2026,8,1),current.Cleared);
        Assert.NotEqual(current.Enacted,current.Clearance);
    }

    [Fact]
    public void A_later_case_does_not_create_an_earlier_headline()
    {
        var w = CampaignFactory.CreateNewCampaign(15);
        var owner = w.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.StartWire();
        sim.AdvanceTo(new DateOnly(2026,8,1));
        sim.FollowClubTransition(owner);
        Assert.Null(sim.ReadPressInquiry(owner,Paper(w,1)));
    }
}
