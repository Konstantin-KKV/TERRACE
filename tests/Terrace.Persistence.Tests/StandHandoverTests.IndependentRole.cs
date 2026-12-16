using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class StandHandoverTests
{
    private static (WorldState World, IndependentRole Interest) NewMember(bool gathering)
    {
        var world=Opening(gathering,live:true,at:2067);
        var sim=CampaignSimulator.ForLivePilot(world);
        var first=Lesson(world);
        var owner=first.OrganizationId;
        var student=first.EligibleCharacters[1];
        var mentor=first.EligibleCharacters[0];
        sim.ResolveEvent(first.Id,StandHandover.Teach);
        Work(world,sim,2068,gathering,gathering ? 3 : 7);
        var review=Assert.Single(sim.PendingPlayerEvents());
        sim.ResolveEvent(review.Id,StandHandover.Bid);
        Assert.True(sim.SeekRecommendation(owner,student,mentor));
        Assert.DoesNotContain(world.History,h=>IndependentRole.IsRecord(h.Type));
        sim.AdmitCandidate(owner,student);
        var role=IndependentRole.Find(world,owner,student)!;
        Assert.NotNull(role);
        Assert.Equal(gathering ? CharacterSkill.CulturalWork : CharacterSkill.Logistics,role.Interest);
        Assert.NotEqual(role.Lesson,role.Interest);
        Assert.DoesNotContain(role.Interest,world.Characters[student].Skills);
        Assert.Equal(mentor,role.Mentor);
        Assert.Single(world.History,h=>h.Type==IndependentRole.Chosen && h.RestrictedTo!.Single()==owner);
        return (Replay(world),role);
    }

    private static Fixture[] BookPractice(WorldState world,IndependentRole role)
    {
        var sim=CampaignSimulator.ForLivePilot(world);
        var home=world.Organizations[role.Group].ClubId;
        var games=sim.UpcomingMatchdays(role.Group).Where(f=>f.Kind==FootballFixtureKind.Club &&
            (f.HomeClubId==home)==(role.Venue==MatchdayVenue.Home)).Take(2).ToArray();
        Assert.Equal(2,games.Length);
        foreach (var f in games) sim.ConfirmMatchdayPlan(role.Group,f.Id,role.Venue==MatchdayVenue.Home
            ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayCharter);
        return games;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndependentRole_needs_the_young_members_own_two_paid_outcomes_and_keeps_the_older_skill(bool gathering)
    {
        var (world,role)=NewMember(gathering);
        var games=BookPractice(world,role);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(games[1].Date.AddDays(-7));
        Assert.Single(role.Practice(world));
        Assert.DoesNotContain(role.Interest,world.Characters[role.Learner].Skills);
        world=Replay(world,export:gathering ? "home-practice" : "away-practice");
        var bid=world.MembershipCandidacies.Single(c=>c.CharacterId==role.Learner);
        var prior=world.History.Count;
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(games[1].Date);
        Assert.Equal(2,role.Practice(world).Length);
        var learned=Assert.Single(world.History.Skip(prior),h=>h.Type==IndependentRole.Earned);
        Assert.Equal(role.Receipt(role.Practice(world)).Id,learned.Id);
        Assert.Equal(bid,world.MembershipCandidacies.Single(c=>c.Id==bid.Id));
        Assert.Contains(role.Lesson,world.Characters[role.Learner].Skills);
        Assert.Contains(role.Interest,world.Characters[role.Learner].Skills);
        Assert.Equal(games.Select(g=>g.Id),world.PassportStamps.Where(s=>s.CharacterId==role.Learner).Select(s=>s.FixtureId));
        world=Replay(world);
        var index=world.History.FindIndex(h=>h.Id==learned.Id);
        var saved=world.History[index];
        world.History[index]=saved with { RestrictedTo=null };
        Replay(world,broken:true);
        world.History[index]=saved with { RelatedEntityIds=saved.RelatedEntityIds.Take(6).ToArray() };
        Replay(world,broken:true);
        world.History[index]=saved;
        world.Characters[role.Learner].Skills.Remove(role.Interest);
        Replay(world,broken:true);
    }

    [Fact]
    public void IndependentRole_cancelled_and_late_coaches_do_not_supply_a_second_day()
    {
        var (world,role)=NewMember(false);
        var games=BookPractice(world,role);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.CancelAwayTravel(role.Group,games[0].Id);
        sim.AdvanceTo(games[1].Date);
        Assert.Single(role.Practice(world));
        sim.AdvanceTo(role.End);
        var last=sim.UpcomingMatchdays(role.Group).First(f=>f.AwayClubId==world.Organizations[role.Group].ClubId);
        sim.ConfirmMatchdayPlan(role.Group,last.Id,MatchdayPlanCatalog.AwayCharter);
        sim.AdvanceTo(last.Date);
        Assert.Contains(world.PassportStamps,s=>s.CharacterId==role.Learner && s.FixtureId==last.Id);
        var final=Replay(world);
        Assert.Single(role.Practice(final));
        Assert.DoesNotContain(role.Interest,final.Characters[role.Learner].Skills);
        Assert.DoesNotContain(final.History,h=>h.Type==IndependentRole.Earned);
    }
}
