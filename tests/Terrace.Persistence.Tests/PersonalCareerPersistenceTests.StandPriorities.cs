using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void CampaignPosition(WorldState world,CharacterId who,int value,bool declared=true)
    {
        world.CharacterBeliefs.RemoveAll(b=>b.CharacterId==who && b.Dimension==BeliefDimension.PoliticalActivism);
        world.CharacterBeliefs.Add(new(who,BeliefDimension.PoliticalActivism,value,declared));
    }

    private static (WorldState World, OrganizationId Group, CharacterId Deputy) NeutralStand()
    {
        var world=CampaignFactory.CreateNewCampaign(2026);
        var group=world.SelectedOrganizationId!.Value;
        var deputy=world.Organizations[group].Members.Keys.Single(k=>k!=Mikhail);
        CampaignPosition(world,Mikhail,-65);
        CampaignPosition(world,deputy,-60);
        var game=new CampaignSimulator(world);
        game.SetRelationship(new(deputy,Mikhail,64,10,true));
        game.RaisePolicyQuestion(group,TerraceMandate.Id);
        game.CallLeadershipReview(group);
        Assert.True(game.NegotiateLeadership(group,new(Mikhail,PolicyPosition.For,null)));
        Assert.Equal(StandPractice.Neutral,game.StandRecordOf(group).Practice);
        return (CivicSave(world),group,deputy);
    }

    private static void SavePriorities(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_PRIORITIES_OUT") is not {Length:>0} folder) return;
        var path=Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:false);
    }

    [Theory]
    [InlineData(60,true,43,false)]
    [InlineData(60,true,50,true)]
    [InlineData(49,true,43,true)]
    [InlineData(60,false,43,true)]
    public void Stand_priorities_keep_all_routes_open_and_change_only_close_recommendations(int view,bool open,int trust,bool first)
    {
        var (world,group,deputy)=NeutralStand();
        var other=world.Organizations.Keys.Single(id=>id!=group);
        var game=new CampaignSimulator(world,recurringPilotSeasons:true,autonomousRecruitment:true);
        var rival=world.Characters.Values.Single(c=>c.Name.StartsWith("Sofia ")).Id;
        CampaignPosition(world,Nikita,view,open);
        game.SetRelationship(new(deputy,Nikita,trust,10,true));
        game.SetRelationship(new(Mikhail,rival,40,10,true));
        Assert.Equal(open,game.PublicDifference(group,Nikita));
        Assert.Null(game.ViewCandidacy(group,Nikita).NominateUnavailableReason);
        if(trust==43 && view==60) SavePriorities(CivicSave(world),open?"spoken":"private");
        world.SelectOrganization(other);
        game.AdvanceTo(new DateOnly(2027,7,1));
        var season=world.Seasons.Single(item=>item.Id==PilotLeagueCalendar.SeasonIdFor(2027));
        var day=world.Fixtures.Where(f=>season.FixtureIds.Contains(f.Id)).Min(f=>f.Date);
        game.AdvanceTo(day.AddDays(-1));
        var bid=Assert.Single(world.MembershipCandidacies.Where(b=>b.OrganizationId==group));
        Assert.Equal(first ? Nikita : rival,bid.CharacterId);
        var restored=CivicSave(world);
        new CampaignSimulator(restored,recurringPilotSeasons:true,autonomousRecruitment:true).AdvanceTo(day);
        Assert.Equal(MembershipStatus.RegularMember,CivicSave(restored).Organizations[group].Members[bid.CharacterId]);
    }
    [Theory]
    [InlineData(60,true,2,true)]
    [InlineData(49,true,2,false)]
    [InlineData(60,true,9,false)]
    [InlineData(60,false,2,true)]
    public void Stand_priorities_tight_vote_uses_actual_concern_but_not_in_forecast_if_private(
        int view,bool open,int margin,bool switches)
    {
        var (world,group,deputy)=NeutralStand();
        var game=new CampaignSimulator(world);
        game.AdvanceTo(world.CurrentDate.AddDays(30));
        world.Organizations[group].Members[Nikita]=MembershipStatus.RegularMember;
        CampaignPosition(world,deputy,65);
        CampaignPosition(world,Nikita,view,open);
        game.CallLeadershipReview(group);
        game.SetRelationship(new(Nikita,Mikhail,0,0,true));
        game.SetRelationship(new(Nikita,deputy,0,0,true));
        var authority=game.AuthorityOf(group).ToDictionary(a=>a.CharacterId,a=>a.Total);
        int lead=authority[Mikhail]-authority[deputy]+(world.Organizations[group].LeadershipConfidence-50)/5;
        game.SetRelationship(new(Nikita,deputy,0,4*(lead-margin),true));
        var vote=CivicSave(world);
        var live=new CampaignSimulator(vote);
        CharacterId[] names=[Mikhail,deputy];
        var forecast=live.PreviewLeadershipVote(group,names);
        Assert.Null(forecast.UnavailableReason);
        var line=forecast.Lines.Single(s=>s.StartsWith(vote.Characters[Nikita].Name));
        Assert.Contains(vote.Characters[open && switches ? deputy : Mikhail].Name,line);
        if (!open) Assert.Contains("uncertain",line);
        var result=live.HoldLeadershipVote(group,names).Outcome!;
        Assert.Equal(switches ? deputy : Mikhail,result.Ballots.Single(b=>b.VoterId==Nikita).ChoiceId);
        Assert.Equal(result.LeaderId,CivicSave(vote).Organizations[group].LeaderId);
    }

    [Fact]
    public void Stand_priorities_retention_from_real_trip_records()
    {
        var (world,group,_)=NeutralStand();
        world.SelectOrganization(world.Organizations.Keys.Single(id=>id!=group));
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(world.Characters.Values.Single(c=>c.Name=="Elena Sokolova").Id);
        game.AdvanceTo(new DateOnly(2031,9,1));
        var season=world.Seasons.Single(item=>item.Id==PilotLeagueCalendar.SeasonIdFor(2031));
        var end=world.Fixtures.Where(f=>season.FixtureIds.Contains(f.Id)).Max(f=>f.Date);
        game.AdvanceTo(end.AddDays(-1));
        var vera=CampaignFactory.PilotVeraId;
        foreach (var (position,friend,expected) in new[]{(49,false,Nikita),(60,false,vera),(60,true,Nikita)})
        {
            var copy=CivicSave(world);
            var live=CampaignSimulator.ForLivePilot(copy);
            CampaignPosition(copy,vera,position);
            copy.Relationships.RemoveAll(r=>r.From==vera);
            live.SetRelationship(new(vera,Mikhail,friend ? 20 : 19,5,true));
            live.AdvanceTo(end);
            var saved=CivicSave(copy);
            var exit=Assert.Single(saved.History.Where(h=>h.Type=="NpcAwayMemberLeft" && h.Date==end &&
                h.RelatedEntityIds.First()==group.Value));
            Assert.Equal(expected.Value,exit.RelatedEntityIds.ElementAt(1));
            Assert.Equal(MembershipStatus.FormerMember,saved.Organizations[group].Members[expected]);
            foreach (var who in new[]{vera,Nikita})
            {
                var missed=saved.History.Where(h=>h.Type=="NpcAwaySeatShortage" && h.Date.Year>end.Year-5 &&
                    h.RelatedEntityIds.First()==group.Value && h.RelatedEntityIds.Skip(3).Contains(who.Value));
                Assert.Equal(3,missed.Select(h=>h.RelatedEntityIds.ElementAt(1)).Distinct().Count());
            }
        }
    }

    [Fact]
    public void Stand_priorities_cannot_purchase_success_or_change_unrelated_activity()
    {
        var (world,group,deputy)=NeutralStand();
        var trials=new List<(decimal cost,decimal cash,int confidence,int people,int authority)>();
        foreach(int position in new[]{-80,0,80})
        {
            var copy=CivicSave(world);
            CampaignPosition(copy,deputy,position);
            var live=CampaignSimulator.ForLivePilot(copy);
            var fixture=live.UpcomingMatchdays(group).First();
            live.ConfirmMatchdayPlan(group,fixture.Id,MatchdayPlanCatalog.HomeBanner);
            live.AdvanceTo(fixture.Date);
            var restored=CivicSave(copy);
            var plan=restored.MatchdayPlans.Single(p=>p.OrganizationId==group && p.FixtureId==fixture.Id);
            var club=restored.Organizations[group];
            Assert.True(plan.Cost>0 && plan.Outcome!.Attendance>0);
            trials.Add((plan.Cost,club.Cash,club.LeadershipConfidence,plan.Outcome!.Attendance,
                live.AuthorityOf(group).Single(a=>a.CharacterId==deputy).Total));
        }
        Assert.Single(trials.Distinct());
    }
}
