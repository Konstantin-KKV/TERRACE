using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Division_filing_carries_both_ends_into_different_leagues_and_preserves_the_old_paper()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var id = world.Seasons.Single(s=>s.CompetitionId==PilotLeagueCalendar.CompetitionId).Id;
        var last = new DateOnly(2026,9,18);
        sim.AdvanceTo(last.AddDays(-1));
        Assert.Null(DivisionFiling.After(world,id));
        sim.AdvanceTo(last);
        var filed = DivisionFiling.After(world,id)!;
        Assert.Equal(last,filed.Filed);
        Assert.Null(DivisionFiling.After(world,filed.Next.Id));
        var down = Assert.Single(filed.Leaving);
        var up = Assert.Single(filed.Joining);
        var opener = filed.Opener(world,down)!;
        var old = world.Fixtures.First(f=>filed.From.FixtureIds.Contains(f.Id) && (f.HomeClubId==down || f.AwayClubId==down));
        var receipt = world.History.Single(e=>e.Type=="FixtureResult" && e.RelatedEntityIds.First()==old.Id.Value);
        Assert.Equal(filed.Other, filed.Destination(down));
        Assert.Equal(filed.Next, filed.Destination(up));
        Assert.Contains(opener.Id,filed.Other.FixtureIds);
        Assert.DoesNotContain(opener.Id,filed.Next.FixtureIds);
        var copy = CoastsLoad(world);
        var supported = copy.SelectedOrganizationId!.Value;
        foreach (var club in new[]{up,down})
        {
            var supporters = copy.Organizations.Values.Where(o=>o.ClubId==club).ToList();
            Assert.NotEmpty(supporters);
            var active = CampaignSimulator.ForLivePilot(copy);
            Assert.All(supporters,o=>Assert.Equal(filed.Opener(world,club)!.Id,active.UpcomingMatchdays(o.Id).First().Id));
            var owner = club==down ? supported : supporters.First().Id;
            copy.SelectOrganization(owner);
            Assert.Equal(club,copy.Organizations[owner].ClubId);
            MotionSlot(copy,club==up ? "rising" : "falling");
        }
        var original = copy.SelectedOrganizationId!.Value;
        var resumed = CampaignSimulator.ForLivePilot(copy);
        var news = resumed.PublishedNewsItem(original,receipt.Id);
        Assert.NotNull(news);
        Assert.Equal(id,resumed.PublishedScoreSeason(original,receipt.Id)!.Id);
        resumed.AdvanceTo(new DateOnly(2031,12,30));
        var archive = CoastsLoad(copy);
        var read = CampaignSimulator.ForLivePilot(archive);
        Assert.Equal(news,read.PublishedNewsItem(original,receipt.Id));
        Assert.Equal(old,archive.Fixtures.Single(f=>f.Id==old.Id));
        var first = DivisionFiling.After(archive,id)!;
        Assert.Equal(filed.Decision,first.Decision);
        Assert.Equal(filed.From.DisplayName,read.PublishedScoreSeason(original,receipt.Id)!.DisplayName);
        Assert.Equal(filed.Other.Id,first.Destination(down)!.Id);
        Assert.Equal(opener.Id,first.Opener(archive,down)!.Id);
        Assert.NotNull(first.Opener(archive,down)!.Result);
        MotionSlot(archive,"five");
        var index = archive.History.FindIndex(e=>e.Id==filed.Decision);
        var entry = archive.History[index];
        archive.History[index] = entry with { Date=last.AddDays(-1) };
        Assert.Null(DivisionFiling.After(archive,id));
        archive.History[index] = entry with { RelatedEntityIds=entry.RelatedEntityIds.Take(8).ToArray() };
        Assert.Null(DivisionFiling.After(archive,id));
        archive.History[index] = entry;
        archive.History.Add(entry);
        Assert.Null(DivisionFiling.After(archive,id));
    }

    [Theory]
    [InlineData("terrace-danube")]
    [InlineData("terrace-vatra")]
    [InlineData("terrace-turna")]
    [InlineData("terrace-varzea")]
    public void Division_filing_tracks_the_actual_return_leg_and_next_rosters(string key)
    {
        var world = CircuitStarts.CreateCountry(key,99,null);
        var reg = CircuitRegister.For(key);
        var league = reg.Schedule!;
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2029,7,1));
        var copy = CoastsLoad(world);
        var decisions = copy.History.Where(h=>h.Type==LeagueCalendar.MoveRecord).ToArray();
        Assert.True(decisions.Length>=2);
        foreach (var h in decisions)
        {
            var upper = DivisionFiling.After(copy,new(h.RelatedEntityIds.First()))!;
            var lower = DivisionFiling.After(copy,new(h.RelatedEntityIds.ElementAt(1)))!;
            Assert.Equal(league.Upper,upper.From.CompetitionId);
            Assert.Equal(league.Second,lower.From.CompetitionId);
            Assert.Equal(h.Date,upper.Filed);
            Assert.Equal(h.Id,lower.Decision);
            Assert.Equal(upper.Joining.OrderBy(c=>c.Value),lower.Leaving.OrderBy(c=>c.Value));
            Assert.Equal(upper.Leaving.OrderBy(c=>c.Value),lower.Joining.OrderBy(c=>c.Value));
            foreach (var club in upper.From.Participants.Concat(lower.From.Participants))
            {
                var opening = upper.Opener(copy,club)!;
                Assert.True(opening.Date>h.Date);
                Assert.Contains(opening.Id,lower.Destination(club)!.FixtureIds);
                Assert.Equal(reg.AssociationOn(club,h.Date),reg.AssociationOn(club,opening.Date));
                Assert.NotNull(reg.AssociationOn(club,h.Date));
            }
        }
        if (key=="terrace-danube") MotionSlot(copy,"regional");
    }
}
