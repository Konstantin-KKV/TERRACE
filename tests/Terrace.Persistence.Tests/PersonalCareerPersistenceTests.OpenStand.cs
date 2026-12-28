using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId North, OrganizationId Railway, OrganizationId Branch) OpenStandStart(int seed)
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
        return (world, north, railway, branch);
    }

    [Fact]
    public void OpenStand_a_returning_host_gets_the_floor_after_three_shared_years_without_a_new_guest()
    {
        var (world,north,railway,_) = OpenStandStart(99);
        var before = new DateOnly(2054,8,7);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(before.AddDays(-1));
        var copy = ReopenMotion(world);
        static NpcIntroductionMeeting[] Starts(WorldState w, OrganizationId org) => w.History
            .Select(h=>CampaignSimulator.TryReadNpcIntroduction(h,out var m) ? m : null)
            .OfType<NpcIntroductionMeeting>().Where(m=>m.OrganizationId==org)
            .OrderBy(m=>m.On).DistinctBy(m=>m.GuestId).ToArray();
        var occasions=Starts(copy,north).Where(m=>m.On.Year>=2051).ToArray();
        Assert.Equal(new[]{2051,2052,2053},occasions.Select(m=>m.On.Year));
        Assert.DoesNotContain(Starts(copy,railway),m=>m.On.Year>=2051);
        var host=copy.Organizations[railway].LeaderId!.Value;
        foreach (var date in occasions)
        {
            var paid = Assert.Single(copy.MatchdayPlans,p=>p.OrganizationId==railway && p.FixtureId==date.FixtureId);
            Assert.True(paid.Cost>0);
            Assert.Contains(host,paid.Outcome!.Attendees);
        }

        foreach (var run in new[]{world,copy})
        {
            CampaignSimulator.ForLivePilot(run).AdvanceTo(before);
            var guest=Assert.Single(Starts(run,railway),m=>m.On==before);
            Assert.Equal(host,guest.HostId);
            Assert.DoesNotContain(run.MembershipCandidacies,b=>b.CharacterId==guest.GuestId);
            Assert.DoesNotContain(guest.HistoryId, CampaignSimulator.ForLivePilot(run).VisibleHistory(north).Select(h=>h.Id));
        }
        Assert.Equal(Starts(world,railway),Starts(ReopenMotion(copy),railway));
    }

    [Fact]
    public void OpenStand_two_shared_home_dates_link_a_paused_series_but_never_replace_the_later_trip()
    {
        var (world,north,railway,_) = OpenStandStart(73);
        var day = new DateOnly(2035,9,18);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(day.AddDays(-1));
        Assert.DoesNotContain(world.History,CommunityHosting.WithHomeVisit);
        var resumed=ReopenMotion(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(day);
        var filed=ReopenMotion(resumed);
        var booking=Assert.Single(filed.History,CommunityHosting.WithHomeVisit);
        var ids=booking.RelatedEntityIds.ToArray();
        var item=Assert.Single(filed.CommunityEvents,e=>e.SchedulingHistoryId==booking.Id);
        Assert.Equal(CommunityEventKind.Charity,item.Kind);
        Assert.Equal(60m,item.Cost);
        Assert.Null(item.Outcome);
        Assert.True(CommunityHosting.TryPair(booking,out var learner,out var teacher));
        Assert.NotEqual(filed.Organizations[north].LeaderId,teacher);
        Assert.DoesNotContain(booking.Id,CampaignSimulator.ForLivePilot(filed).VisibleHistory(railway).Select(h=>h.Id));
        for (int i=0;i<2;i++)
        {
            var stand=Assert.Single(filed.MatchdayPlans,p=>p.Outcome?.HistoryId.Value==ids[10+i]);
            Assert.Equal(new DateOnly(2033,7+i,i==0?24:21),stand.Outcome!.ResolvedOn);
            Assert.Contains(learner,stand.Outcome.Attendees);
            Assert.Contains(teacher,stand.Outcome.Attendees);
        }

        System.Text.Json.Nodes.JsonNode Links(System.Text.Json.Nodes.JsonNode j) =>
            j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==booking.Id.Value)!["RelatedEntityIds"]!;
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(filed,j=>j["FormatVersion"]=302,303));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(filed,j=>Links(j)[10]=ids[11],303));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(filed,j=>{Links(j)[10]=ids[11];Links(j)[11]=ids[10];},303));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(filed,j=>{Links(j)[10]=ids[6];Links(j)[6]=ids[10];},303));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(filed,j=>Links(j)[11]=Guid.Empty,303));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(filed,j=>Links(j).AsArray().RemoveAt(11),303));
        CampaignSimulator.ForLivePilot(filed).AdvanceTo(item.EventDate);
        var after=ReopenMotion(filed);
        Assert.Equal(CommunityEventResult.Completed,after.CommunityEvents.Single(e=>e.Id==item.Id).Outcome!.Result);
        Assert.Single(after.History,h=>h.Type==CommunityHosting.Learned && h.RelatedEntityIds.Contains(booking.Id.Value));
        Assert.Contains(CharacterSkill.CommunityWork,after.Characters[learner].Skills);
        after.SelectOrganization(north);
        MotionSlot(after,"shared-shift");
    }

    [Fact]
    public void OpenStand_a_direct_return_beats_general_attendance_without_revealing_the_other_host()
    {
        var (world, north, railway, branch) = OpenStandStart(99);
        var eve = new DateOnly(2037, 7, 9);
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(eve.AddDays(-1));
        var copy = ReopenMotion(world);
        var resumed = CampaignSimulator.ForLivePilot(copy);
        game.AdvanceTo(eve);
        resumed.AdvanceTo(eve);
        Assert.Equal(world.History.Select(h => h.Id), copy.History.Select(h => h.Id));
        var letter = Assert.Single(copy.History, h => h.Date == eve && ClubInvitations.IsAnswer(h.Type));
        var answer = ClubInvitations.Read(letter);
        Assert.Equal(ClubInvitations.FollowUp, answer.Answer);
        Assert.Equal(railway, answer.Preferred);
        Assert.DoesNotContain(branch, answer.Groups);
        var applicant = answer.Applicant;
        var visits = copy.History.Where(h => h.Type == ClubInvitations.Meeting &&
            h.RelatedEntityIds.ElementAt(2) == applicant.Value).ToList();
        Assert.Equal(4, visits.Count);
        var recent = Assert.Single(visits, h => h.Id == answer.Welcome);
        Assert.Equal(new DateOnly(2036,7,10),recent.Date);
        Assert.Contains(recent.Id, resumed.VisibleHistory(railway).Select(h => h.Id));
        Assert.DoesNotContain(recent.Id, resumed.VisibleHistory(north).Select(h => h.Id));
        Assert.DoesNotContain(letter.Id, resumed.VisibleHistory(branch).Select(h => h.Id));
        Assert.True(Assert.Single(copy.MembershipCandidacies, b => b.CharacterId == applicant).IsOpen);

        var earlier = visits.Last(h => h.RestrictedTo!.Contains(north));
        var draw = visits.Select(h => h == earlier ? h with { Date = recent.Date } : h).ToList();
        Assert.Null(ClubInvitations.LatestReturn(draw,applicant,answer.Groups,eve));
        Assert.Null(ClubInvitations.LatestReturn(visits,applicant,answer.Groups,recent.Date.AddDays(366)));
        Assert.Null(ClubInvitations.LatestReturn(visits.Where(h => h.Id != earlier.Id),applicant,answer.Groups,eve));
        Assert.Equal(recent.Id, ClubInvitations.LatestReturn(visits.AsEnumerable().Reverse(), applicant,
            answer.Groups.Reverse().ToArray(), recent.Date.AddDays(365))!.Id);

        var end = ReopenMotion(copy);
        CampaignSimulator.ForLivePilot(end).AdvanceTo(eve.AddDays(1));
        var accepted = ReopenMotion(end);
        var admission = Assert.Single(accepted.MembershipCandidacies, b => b.CharacterId == applicant);
        Assert.Equal(AdmissionRoute.Recommendation, admission.AdmittedBy);
        Assert.Equal(railway, admission.OrganizationId);
        Assert.Equal(eve.AddDays(1), admission.ResolvedOn);
        Assert.DoesNotContain(applicant, accepted.Organizations[north].Members.Keys);
        Assert.Single(accepted.History, h => h.Id == letter.Id);
        System.Text.Json.Nodes.JsonNode Receipt(System.Text.Json.Nodes.JsonNode j) =>
            j["History"]!.AsArray().Single(h => h!["Id"]!.GetValue<Guid>() == recent.Id.Value)!;
        Assert.Throws<InvalidDataException>(() => ReopenMotion(accepted,j => j["FormatVersion"]=252,253));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(accepted,j => Receipt(j)["Date"]="2036-07-11",253));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(accepted,j =>
            Receipt(j)["RelatedEntityIds"]![1]=applicant.Value,253));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(accepted,j =>
            Receipt(j)["RestrictedTo"]![0]=north.Value,253));
        accepted.SelectOrganization(railway);
        MotionSlot(accepted,"latest-rail");
        accepted.SelectOrganization(north);
        MotionSlot(accepted,"latest-north");
    }

    [Theory]
    [InlineData(99)]
    [InlineData(17)]
    [InlineData(2026)]
    [InlineData(43)]
    [InlineData(73)]
    [InlineData(137)]
    [InlineData(313)]
    [InlineData(509)]
    [InlineData(827)]
    [InlineData(1403)]
    public void OpenStand_a_new_arrival_can_meet_two_groups_without_an_edited_relationship(int seed)
    {
        var (world, north, railway, branch) = OpenStandStart(seed);
        var game = CampaignSimulator.ForLivePilot(world);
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
