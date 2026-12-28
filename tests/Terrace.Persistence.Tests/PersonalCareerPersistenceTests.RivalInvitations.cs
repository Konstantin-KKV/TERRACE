using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(99, "north")]
    [InlineData(99, "rail")]
    [InlineData(99, "defer")]
    [InlineData(99, "attend")]
    [InlineData(99, "private")]
    [InlineData(17, "rail")]
    [InlineData(2026, "north")]
    public void RivalInvitations_an_applicant_chooses_one_real_sponsor_or_defers_both(int seed, string caseName)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var north = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Keys.Single(id => id!=north);
        var aida = world.Organizations[north].Members.Keys.Single(k=>k!=Mikhail);
        var pavel = world.Organizations[railway].LeaderId!.Value;
        var game = new CampaignSimulator(world,recurringPilotSeasons:true,autonomousRecruitment:true);
        var vera = CampaignFactory.PilotVeraId;
        game.NominateCandidate(north,vera);
        Assert.True(game.SeekRecommendation(north,vera,aida));
        game.AdmitCandidate(north,vera);
        game.Execute(new FoundBranchCommand(north, BranchPolicy.Kalinovka, vera, BranchAutonomy.SelfGoverning));
        var branch = world.RegionalBranches.Single().BranchOrganizationId;
        if (caseName=="attend")
        {
            var home = game.UpcomingMatchdays(north).First(f => f.HomeClubId==world.Organizations[north].ClubId);
            TrialBooking(world,game,north,home);
            Assert.Contains(aida,game.MatchdayPlanFor(north,home.Id)!.Outcome!.Attendees);
        }
        world.SelectOrganization(branch);
        game.AdvanceTo(new DateOnly(2027,7,1));
        var season=world.Seasons.Single(s=>s.Id==PilotLeagueCalendar.SeasonIdFor(2027));
        var start=world.Fixtures.Where(f=>season.FixtureIds.Contains(f.Id)).Min(f=>f.Date);
        game.AdvanceTo(start.AddDays(-2));
        // Two councils would each put the same name first. Vary only the
        // applicant's known contacts or the sponsor's earlier attendance.
        game.SetRelationship(new(aida,Nikita,66,8,true));
        game.SetRelationship(new(pavel,Nikita,66,8,true));
        game.SetRelationship(new(Nikita,aida,caseName=="north"?48:0,5,true));
        game.SetRelationship(new(Nikita,pavel,caseName is "rail" or "private"?62:0,5,caseName!="private"));
        if(seed==99 && caseName=="rail") MotionSlot(world,"eve");
        game.AdvanceTo(start.AddDays(-1));
        var saved=ReopenMotion(world);
        var note=Assert.Single(saved.History,h=>ClubInvitations.IsAnswer(h.Type));
        var answer=ClubInvitations.Read(note);
        Assert.DoesNotContain(branch,note.RestrictedTo!);
        Assert.Equal(Nikita,answer.Applicant);
        Assert.Equal(2,answer.Groups.Length);
        bool deferred=caseName is "defer" or "private";
        Assert.Equal(deferred?ClubInvitations.Wait:caseName=="attend"?ClubInvitations.Attendance:ClubInvitations.Contact,answer.Answer);
        var choice=caseName=="rail"?railway:north;
        if (deferred) Assert.Null(answer.Preferred);
        else
        {
            Assert.Equal(choice,answer.Preferred);
            var pending=Assert.Single(saved.MembershipCandidacies,b=>b.CharacterId==Nikita);
            Assert.True(pending.IsOpen && pending.NominatedByNpc);
            Assert.Equal(choice,pending.OrganizationId);
            Assert.Equal(choice==north?aida:pavel,pending.Recommendation!.RecommenderId);
        }

        game.AdvanceTo(start);
        var again = new CampaignSimulator(saved,recurringPilotSeasons:true,autonomousRecruitment:true);
        again.AdvanceTo(start);
        var done=ReopenMotion(saved);
        Assert.Equal(world.History.Select(h=>h.Id), done.History.Select(h=>h.Id));
        Assert.Single(done.History,h=>ClubInvitations.IsAnswer(h.Type));
        if(deferred)
        {
            Assert.DoesNotContain(done.MembershipCandidacies,b=>b.CharacterId==Nikita);
            Assert.DoesNotContain(done.Organizations.Values,g=>g.Members.ContainsKey(Nikita));
        }
        else
        {
            var accepted=Assert.Single(done.MembershipCandidacies,b=>b.CharacterId==Nikita);
            Assert.Equal(AdmissionRoute.Recommendation,accepted.AdmittedBy);
            Assert.Equal(MembershipStatus.RegularMember,Assert.Single(done.Organizations.Values,g=>g.Members.ContainsKey(Nikita)).Members[Nikita]);
            Assert.Equal(start,accepted.ResolvedOn);
        }
        if(seed!=99 || caseName=="private") return;
        done.SelectOrganization(choice);
        MotionSlot(done,caseName);
        if(caseName=="rail")
        {
            done.SelectOrganization(north);
            MotionSlot(done,"other");
        }
        JsonNode Letter(JsonNode j)=>j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==note.Id.Value)!;
        foreach (Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=251,
            j=>Letter(j)["RestrictedTo"]![0]=branch.Value,
            j=>Letter(j)["RelatedEntityIds"]![1]=branch.Value,
            j=>Letter(j)["Description"]="Changed"
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(done,edit,252));
    }
}
