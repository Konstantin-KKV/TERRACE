using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(HomeSection.Public,false,false)]
    [InlineData(HomeSection.Gallery,false,false)]
    [InlineData(HomeSection.Gallery,false,true)]
    [InlineData(HomeSection.Level,false,false)]
    [InlineData(HomeSection.Level,true,false)]
    [InlineData(HomeSection.Level,true,true)]
    public void Stand_gate_counts_people_once_and_recalls_only_active_sector_swaps(
        HomeSection seat,bool releaseTicketPlace,bool releaseGroupPlace)
    {
        var (world,sim,game,owner)=HomeDesk();
        sim.ExchangeHome(Section(sim,game,seat).Option!);
        if(releaseTicketPlace) sim.ExchangeHome(Section(sim,game,seat).Option!);
        sim.SetPersonalMode(false);
        bool platform=seat!=HomeSection.Level || releaseTicketPlace;
        if(platform)
        {
            sim.ExchangeHome(Section(sim,game,HomeSection.Level,owner).Option!);
            if(releaseGroupPlace) sim.ExchangeHome(Section(sim,game,HomeSection.Level,owner).Option!);
        }
        bool groupPlace=platform && !releaseGroupPlace;
        sim.SetPersonalMode(true);
        var loaded=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(loaded);
        Assert.Null(play.StandSequence(owner,game.Id).Gate);
        play.AdvanceTo(game.Date);
        var gate=play.StandSequence(owner,game.Id).Gate!.Value;
        var plan=play.MatchdayPlanFor(owner,game.Id)!;
        var trip=loaded.Career!.Trips.Single(t=>t.FixtureId==game.Id);
        var entries=loaded.PassportStamps.Where(s=>s.FixtureId==game.Id &&
            (s.PlanId==plan.Id || s.PersonalTripId==trip.Id)).ToArray();
        Assert.Equal(releaseTicketPlace ? PersonalTripResult.AttendedWithGroup : PersonalTripResult.Attended,trip.Result);
        Assert.Equal(releaseTicketPlace ? (HomeSection?)null : seat,gate.IndividualSection);
        Assert.Equal(groupPlace ? HomeSection.Level : (HomeSection?)null,gate.GroupSection);
        Assert.Equal(plan.Outcome!.Attendance,gate.Group);
        Assert.Equal(entries.Count(s=>s.PlanId==plan.Id),gate.Group);
        Assert.Equal(releaseTicketPlace ? 0 : 1,gate.Independent);
        Assert.Equal(entries.Length,gate.KnownEntries);
        foreach (var section in Enum.GetValues<HomeSection>())
            Assert.Equal((!releaseTicketPlace && seat==section ? 1 : 0) +
                (groupPlace && section==HomeSection.Level ? 1 : 0),gate.InSection(section));
        Assert.Equal(gate.Group!.Value-(groupPlace ? 1 : 0),gate.Unallocated);
        Assert.Equal(entries.Select(s=>s.CharacterId).Distinct().Count(),gate.KnownEntries);
        var holder=Assert.Single(entries,s=>s.CharacterId==Mikhail);
        Assert.Equal(releaseTicketPlace,holder.PlanId==plan.Id);
        if(groupPlace)
        {
            // A single group allocation can admit several people.
            Assert.Equal(1,Section(play,game,HomeSection.Level).Scanned);
            Assert.True(gate.Group>1);
        }
        var neighbour=loaded.Organizations.Values.First(o=>o.ClubId==game.HomeClubId && o.Id!=owner);
        Assert.Null(play.StandSequence(neighbour.Id,game.Id).Gate!.Value.GroupSection);
        play.SetPersonalMode(false);
        play.AdvanceTo(game.Date.AddDays(28));
        var replay=CampaignSimulator.ForLivePilot(CoastsLoad(loaded));
        Assert.Equal(gate,replay.StandSequence(owner,game.Id).Gate!.Value);
    }

    [Fact]
    public void Stand_gate_remembers_a_held_gallery_place_without_inventing_an_entry()
    {
        var (world,sim,game,owner)=HomeDesk();
        sim.AdvanceTo(game.Date.AddDays(-1));
        sim.ExchangeHome(Section(sim,game,HomeSection.Gallery).Option!);
        world.Career!.Health=1;
        sim.AdvanceTo(game.Date);
        var saved=CoastsLoad(world);
        var replay=CampaignSimulator.ForLivePilot(saved);
        var gate=replay.StandSequence(owner,game.Id).Gate!.Value;
        Assert.Equal(HomeSection.Gallery,gate.IndividualSection);
        Assert.Null(gate.GroupSection);
        Assert.Equal(1,gate.Unused);
        Assert.Equal(0,gate.Independent);
        Assert.Equal(0,Section(replay,game,HomeSection.Gallery).Scanned);
        Assert.DoesNotContain(saved.PassportStamps,s=>s.FixtureId==game.Id && s.CharacterId==Mikhail);
        Assert.Equal(saved.PassportStamps.Count(s=>s.FixtureId==game.Id && s.OrganizationId==owner),gate.KnownEntries);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stand_gate_records_the_reallocated_platform_after_pledge_or_refund(bool pledge)
    {
        (WorldState,CampaignSimulator,Fixture,OrganizationId) BeforeNotice()
        {
            var (w,_,f)=ReportStart(true);
            return (w,CampaignSimulator.ForLivePilot(w),f,w.SelectedOrganizationId!.Value);
        }
        var (world,sim,game,owner)=pledge ? PaidPledge() : BeforeNotice();
        sim.ExchangeHome(Section(sim,game,HomeSection.Level).Option!);
        if(pledge) sim.ReplyToBoycott(sim.PreviewBoycottReply(game.Id)!,false);
        else
        {
            sim.SetPersonalMode(false);
            sim.FollowClubTransition(owner);
            sim.SetPersonalMode(true);
            sim.ReturnPersonalTicket(game.Id,sim.PreviewTicketReturn(game.Id)!);
        }
        sim.SetPersonalMode(false);
        sim.ExchangeHome(Section(sim,game,HomeSection.Level,owner).Option!);
        sim.AdvanceTo(game.Date);
        var saved=CoastsLoad(world);
        var replay=CampaignSimulator.ForLivePilot(saved);
        var gate=replay.StandSequence(owner,game.Id).Gate!.Value;
        Assert.Null(gate.IndividualSection);
        Assert.Equal(HomeSection.Level,gate.GroupSection);
        Assert.Equal(pledge ? 0 : 1,gate.Returned);
        Assert.Equal(pledge ? 1 : 0,gate.Unused);
        Assert.Equal(0,gate.Independent);
        Assert.Equal(replay.MatchdayPlanFor(owner,game.Id)!.Outcome!.Attendance,gate.KnownEntries);
    }

    [Fact]
    public void Stand_gate_counts_a_lone_ticket_without_creating_a_group_reservation()
    {
        var (world,sim,game)=ReportStart(false);
        var owner=world.SelectedOrganizationId!.Value;
        sim.ExchangeHome(Section(sim,game,HomeSection.Public).Option!);
        sim.AdvanceTo(game.Date);
        var gate=CampaignSimulator.ForLivePilot(CoastsLoad(world)).StandSequence(owner,game.Id).Gate!.Value;
        Assert.Null(gate.Group);
        Assert.Null(gate.GroupSection);
        Assert.Equal(HomeSection.Public,gate.IndividualSection);
        Assert.Equal(1,gate.Independent);
        Assert.Equal(1,gate.KnownEntries);
    }
}
