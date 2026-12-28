using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(99)]
    [InlineData(17)]
    [InlineData(2026)]
    public void OpenStand_a_new_arrival_can_meet_two_groups_without_an_edited_relationship(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var north = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Keys.Single(id => id!=north);
        var aida = world.Organizations[north].Members.Keys.Single(k=>k!=Mikhail);
        var game = CampaignSimulator.ForLivePilot(world);
        var vera = CampaignFactory.PilotVeraId;
        game.NominateCandidate(north,vera);
        Assert.True(game.SeekRecommendation(north,vera,aida));
        game.AdmitCandidate(north,vera);
        game.Execute(new FoundBranchCommand(north, BranchPolicy.Kalinovka, vera, BranchAutonomy.SelfGoverning));
        var branch = world.RegionalBranches.Single().BranchOrganizationId;
        world.SelectOrganization(branch);
        var start=world.CurrentDate;
        foreach(var years in new[] {1,5,10,25,50})
        {
            game.AdvanceTo(start.AddYears(years));
            var loaded=ReopenMotion(world);
            var meetings=loaded.History.Select(h=>CampaignSimulator.TryReadNpcIntroduction(h,out var m) ? m : null)
                .OfType<NpcIntroductionMeeting>().ToArray();
            var common=meetings.GroupBy(m=>m.GuestId).Count(g=>g.Select(m=>m.OrganizationId).Distinct().Count()>1);
            var letters=loaded.History.Where(h=>ClubInvitations.IsAnswer(h.Type)).Select(ClubInvitations.Read).ToArray();
            var both=letters.Count(l=>l.Preferred!=null);
            int Hosts(OrganizationId id)=>meetings.Count(m=>m.OrganizationId==id);
            int Homes(OrganizationId id)=>loaded.MatchdayPlans.Count(p=>p.OrganizationId==id &&
                p.Venue==MatchdayVenue.Home && p.Outcome is {Attendance:>0});
            int Intake(OrganizationId id)=>loaded.MembershipCandidacies.Count(b=>b.OrganizationId==id &&
                b.NominatedByNpc && b.AdmittedBy!=null);
            Console.WriteLine($"OPEN {seed} Y{years} homes={Homes(north)}/{Homes(railway)} meetings={Hosts(north)}/{Hosts(railway)} " +
                $"admissions={Intake(north)}/{Intake(railway)} shared={common} answers={letters.Length} picks={both}");
            Assert.All(letters,l=>Assert.DoesNotContain(branch,l.Groups));
            if(years==50)
            {
                Assert.True(common>0 && both>0);
                Assert.All(letters.Where(l=>l.Preferred!=null),l=>
                {
                    var bid=Assert.Single(loaded.MembershipCandidacies,b=>b.NominationHistoryId==l.Nomination);
                    Assert.Equal(l.Applicant,bid.CharacterId);
                    Assert.Equal(l.Preferred,bid.OrganizationId);
                });
                Assert.All(letters.Where(l=>l.Preferred==null).GroupBy(l=>l.Applicant),g=>Assert.Single(g));
                var receipts=loaded.MatchdayPlans.Where(p=>p.Outcome!=null && p.Cancellation==null && p.Cost>0 &&
                    p.Venue==MatchdayVenue.Home).ToLookup(p=>(p.OrganizationId,p.FixtureId));
                foreach(var meeting in meetings)
                {
                    var trip=Assert.Single(receipts[(meeting.OrganizationId,meeting.FixtureId)]).Outcome!;
                    Assert.Contains(meeting.HostId,trip.Attendees);
                    Assert.DoesNotContain(meeting.GuestId,trip.Attendees);
                }
                var answer=letters.Last();
                foreach(var org in answer.Groups)
                {
                    var records=meetings.Where(m=>m.OrganizationId==org && m.GuestId==answer.Applicant && m.On<answer.On).ToList();
                    Assert.Equal(2,records.Count);
                    Assert.Equal(records[0].HostId,records[1].HostId);
                    Assert.NotEqual(records[0].FixtureId,records[1].FixtureId);
                }
                if(Environment.GetEnvironmentVariable("TERRACE_QA_VOICE_OUT")!=null)
                {
                    var review=ReopenMotion(loaded);
                    review.SelectOrganization(north);
                    MotionSlot(review,$"council-{seed}");
                    review.SelectOrganization(railway);
                    MotionSlot(review,$"terrace-{seed}");
                }
            }
            if(years==50 || seed==99 && years is 5 or 25) MotionSlot(loaded,$"open-{seed}-{years}");
            game=CampaignSimulator.ForLivePilot(loaded);
            world=loaded;
        }
    }
}
