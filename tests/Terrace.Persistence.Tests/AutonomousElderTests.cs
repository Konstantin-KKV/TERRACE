using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class AutonomousElderTests
{
    private static readonly CharacterId Senior = new(Guid.Parse("ee720002-0000-0000-0000-000000000001"));

    private static (WorldState World, OrganizationId Group) Start(bool regional, bool autonomous = true)
    {
        var world = regional ? RegionalCircuitCampaign.Create(2026,true) : CampaignFactory.CreateNewCampaign(99);
        var group = world.Organizations[regional ? RegionalCircuitCampaign.CustomsHouseStand : world.SelectedOrganizationId!.Value];
        if (!regional && autonomous) world.SelectOrganization(world.Organizations.Keys.Single(i => i != group.Id));
        void Add(CharacterId id, string name, int born)
        {
            world.Characters.Add(id, new Character(id,name,new DateOnly(born,1,1),group.ClubId)
                { Provenance = DataProvenance.Fictional, Locality = world.Clubs[group.ClubId].City });
            group.Members.Add(id, MembershipStatus.RegularMember);
        }
        Add(Senior,"Senior helper",1950);
        Add(new CharacterId(Guid.Parse("ee720002-0000-0000-0000-000000000002")),"Relief helper",2001);
        return (world,group.Id);
    }

    private static WorldState Reload(WorldState world)
    {
        string path = Path.Join(Path.GetTempPath(), $"terrace-elder-{Guid.NewGuid():N}.json");
        var store = new JsonCampaignStore();
        try { store.Save(world,path); return store.Load(path); }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Paid_work_precedes_two_distinct_handover_seasons_and_preserves_a_retired_member(bool regional)
    {
        var (world,id) = Start(regional);
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2027,1,1));
        Assert.Null(world.Characters[Senior].SteppedBackOn);
        var through = new DateOnly(2031,1,1);
        var split = Reload(world);
        CampaignSimulator.ForLivePilot(split).AdvanceTo(through);
        game.AdvanceTo(through);
        var after = Reload(world);
        Assert.Equal(split.History.Select(h=>h.Id),after.History.Select(h=>h.Id));
        var notes = after.History.Where(h => h.Type is SeasonOffice.Veteran or SeasonOffice.Retired
            && h.RelatedEntityIds.ElementAt(1) == Senior.Value).ToList();
        Assert.Equal(new[]{SeasonOffice.Veteran,SeasonOffice.Retired},notes.Select(h=>h.Type));
        Assert.True(notes[0].Date < notes[1].Date);
        Assert.Equal(notes[0].Date,after.Characters[Senior].SteppedBackOn);
        Assert.Equal(MembershipStatus.InactiveMember,after.Organizations[id].Members[Senior]);
        Assert.True(WorldState.IsCurrentMember(after.Organizations[id].Members[Senior]));
        foreach (var note in notes)
        {
            var season = after.Seasons.Single(s=>s.Id.Value == note.RelatedEntityIds.ElementAt(2));
            Assert.True(season.IsComplete);
            Assert.Contains(after.Organizations[id].ClubId,season.Participants);
            Assert.Equal(season.CompletedOn,note.Date);
            var paid = after.MatchdayPlans.Where(p => p.OrganizationId == id && season.FixtureIds.Contains(p.FixtureId)
                && p.Outcome != null && p.Outcome.Attendees.Contains(Senior) && p.Cancellation == null && p.Cost > 0).ToArray();
            Assert.Contains(paid,p=>p.Outcome!.HistoryId.Value == note.RelatedEntityIds.Last());
            if (note.Type == SeasonOffice.Veteran) Assert.True(paid.Length >= 2);
            else Assert.Contains(paid,p=>p.Venue == MatchdayVenue.Home);
        }
        Assert.DoesNotContain(after.MatchdayPlans,p=>p.OrganizationId == id && p.Outcome is { } o
            && o.ResolvedOn > notes[1].Date && o.Attendees.Contains(Senior));
        Assert.DoesNotContain(after.MatchdayPlans,p=>p.OrganizationId == id && p.Venue == MatchdayVenue.Away
            && p.Outcome is { } o && o.ResolvedOn > notes[0].Date && o.Attendees.Contains(Senior));
        var last = notes[^1];
        after.History[after.History.IndexOf(last)] = last with
            { RelatedEntityIds = [..last.RelatedEntityIds.Take(3),notes[0].RelatedEntityIds.Last()] };
        Assert.Throws<InvalidDataException>(()=>Reload(after));
    }

    [Fact]
    public void A_three_member_group_keeps_its_home_mentor_and_can_still_take_paid_trips()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var id = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[id];
        var member = group.Members.Keys.Single(m=>m != group.LeaderId);
        world.Characters[member] = world.Characters[member] with { BirthDate = new DateOnly(1950,1,1) };
        world.SelectOrganization(world.Organizations.Keys.Single(i=>i != id));
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2029,1,1));
        var after = Reload(world);
        var senior = after.Characters[member];
        Assert.NotNull(senior.SteppedBackOn);
        var away = after.MatchdayPlans.First(p=>p.OrganizationId == id && p.Venue == MatchdayVenue.Away
            && p.Cost > 0 && p.Outcome is { Attendance: >0 } o && o.ResolvedOn > senior.SteppedBackOn);
        Assert.True(away.Outcome!.EligibleRoster < 4);
        Assert.DoesNotContain(member,away.Outcome.Attendees);
        Assert.Contains(after.MatchdayPlans,p=>p.OrganizationId == id && p.Venue == MatchdayVenue.Home
            && p.Outcome is { } o && o.ResolvedOn > senior.SteppedBackOn && o.Attendees.Contains(member));
    }

    [Fact]
    public void An_indexed_advance_observes_new_minutes_and_matches_the_small_calendar_after_reload()
    {
        var (reference, owner) = Start(regional: false);
        var (large, _) = Start(regional: false);
        // Keep all dates and identities under review identical. Only the second world crosses
        // the advance-index threshold. These future matches consume no campaign IDs.
        var fixture = large.Fixtures.First();
        for (int day = 0; day < 384; ++day)
            large.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse($"ee720099-0000-0000-0000-{day:D12}")),
                fixture.HomeClubId, fixture.AwayClubId, new DateOnly(2110, 1, 1).AddDays(day)));
        var end = new DateOnly(2031, 1, 1);
        CampaignSimulator.ForLivePilot(reference).AdvanceTo(end);
        var indexed = CampaignSimulator.ForLivePilot(large);
        indexed.AdvanceTo(end);
        var after = Reload(large);
        var game = CampaignSimulator.ForLivePilot(after);
        var minutes = after.History.Where(h => SeasonOffice.IsReview(h.Type)
            && h.RelatedEntityIds.ElementAt(1) == Senior.Value).ToList();
        Assert.Equal(new[]{SeasonOffice.Veteran, SeasonOffice.Retired}, minutes.Select(h => h.Type));
        Assert.Equal(minutes[^1].Id, game.LatestService(owner, Senior)!.Id);
        Assert.Null(game.LatestService(after.SelectedOrganizationId!.Value, Senior));
        Assert.Equal(reference.IdentifierSequence, after.IdentifierSequence);
        Assert.Equal(reference.Transactions, after.Transactions);
        Assert.Equal(reference.History.Select(h => (h.Id,h.Date,h.Description)),
            after.History.Select(h => (h.Id,h.Date,h.Description)));
        Assert.DoesNotContain(after.MatchdayPlans, p => p.OrganizationId == owner && p.Venue == MatchdayVenue.Away
            && p.Outcome is { } o && o.ResolvedOn > minutes[0].Date && o.Attendees.Contains(Senior));
        var last = minutes[^1];
        after.History[after.History.IndexOf(last)] = last with { RelatedEntityIds = [owner.Value] };
        Assert.Throws<InvalidDataException>(() => Reload(after));
    }

    [Fact]
    public void Merely_aging_never_retires_an_unbooked_player_supporter()
    {
        var (world,id) = Start(regional:false,autonomous:false);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2030,1,1));
        var after = Reload(world);
        Assert.Null(after.Characters[Senior].SteppedBackOn);
        Assert.Equal(MembershipStatus.RegularMember,after.Organizations[id].Members[Senior]);
        Assert.DoesNotContain(after.History,n=>SeasonOffice.IsReview(n.Type) && n.RelatedEntityIds.Contains(Senior.Value));
    }
}
