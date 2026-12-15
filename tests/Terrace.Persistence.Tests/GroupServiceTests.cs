using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class GroupServiceTests
{
    private static CampaignSimulator Sim(WorldState w) =>
        new(w,recurringPilotSeasons:true,boundRecurringAgenda:true,contextualEvents:true);

    private static WorldState Replay(WorldState world, Action<JsonObject>? change = null)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-group-service-");
        try
        {
            var path = Path.Combine(directory.FullName,"slot.json");
            var store = new JsonCampaignStore();
            store.Save(world,path);
            if (change != null)
            {
                var data = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(data);
                File.WriteAllText(path,data.ToJsonString());
            }
            return store.Load(path);
        }
        finally { directory.Delete(recursive:true); }
    }

    private static WorldState Printed()
    {
        var w = CampaignFactory.CreateNewCampaign(99);
        var group = w.Organizations[w.SelectedOrganizationId!.Value];
        var id = new CharacterId(w.NextDeterministicGuid());
        w.Characters.Add(id,new Character(id,"Paper runner",new DateOnly(2008,1,1),group.ClubId));
        group.Members[id] = MembershipStatus.RegularMember;
        var sim = Sim(w);
        for (int year=2026; year<=2035; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            Assert.DoesNotContain(w.TriggeredEvents,e => e.DefinitionId == GroupService.Key);
            sim.PublishFanzine(group.Id,"Summer " + year,"From the stand",20);
        }
        return w;
    }

    private static TriggeredEvent Offer(WorldState w) => Assert.Single(w.TriggeredEvents,e => e.DefinitionId == GroupService.Key);

    [Fact]
    public void Separate_years_with_attendance_count_even_after_a_gap_and_press_cannot_reopen_the_same_threshold()
    {
        var w = CampaignFactory.CreateNewCampaign(99);
        var group = w.Organizations[w.SelectedOrganizationId!.Value];
        var sim = Sim(w);
        for (int year=2026; year<=2036; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            if (year != 2027)
            {
                var match = sim.UpcomingMatchdays(group.Id).First(f => f.HomeClubId == group.ClubId);
                sim.ConfirmMatchdayPlan(group.Id,match.Id,MatchdayPlanCatalog.HomeBanner);
                sim.AdvanceTo(match.Date);
            }
            if (year < 2036) Assert.DoesNotContain(w.TriggeredEvents,e => e.DefinitionId == GroupService.Key);
            if (year >= 2027) sim.PublishFanzine(group.Id,"Summer " + year,"From the stand",20);
        }
        var offer = Offer(w);
        Assert.Equal((10,ServiceKind.Home,CharacterSkill.CulturalWork),GroupService.Describe(w,offer));
        var cash = w.Organizations[group.Id].Cash;
        sim.ResolveEvent(offer.Id,GroupService.Decline);
        Assert.Equal(cash,w.Organizations[group.Id].Cash);
        Assert.Equal(GroupService.Decline,Offer(Replay(w)).SelectedChoiceId);
    }

    [Fact]
    public void Printed_decade_branches_once_and_the_receipt_and_source_are_required()
    {
        var opening = Printed();
        var w = Replay(opening);
        var e = Offer(w);
        var group = w.Organizations[e.OrganizationId];
        Assert.Equal((10,ServiceKind.Press,CharacterSkill.CulturalWork),GroupService.Describe(w,e));
        var sim = Sim(w);
        w.Organizations[group.Id] = group with { Cash = GroupService.Cost-1 };
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,GroupService.Print));
        Assert.DoesNotContain(w.Transactions,t => t.Category == GroupService.Expense);
        w.Organizations[group.Id] = group with { LeadershipConfidence = 92 };
        sim.ResolveEvent(e.Id,GroupService.Print);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,GroupService.Teach));
        Assert.Equal(group.Cash-GroupService.Cost,Replay(w).Organizations[group.Id].Cash);
        Assert.Equal(97,w.Organizations[group.Id].LeadershipConfidence);
        Assert.Throws<InvalidDataException>(() => Replay(w,data => data["Transactions"]!.AsArray()
            .Single(t => t!["Category"]!.ToString() == GroupService.Expense)!["Amount"] = -1));
        Assert.Throws<InvalidDataException>(() => Replay(w,data => data["History"]!.AsArray()
            .Single(h => h!["Type"]!.ToString() == GroupService.Source)!["RelatedEntityIds"]![2] = Guid.NewGuid()));

        var junior = Assert.Single(e.EligibleCharacters);
        var other = Sim(opening);
        opening.Organizations[group.Id].Members[junior] = MembershipStatus.InactiveMember;
        Assert.Throws<InvalidOperationException>(() => other.ResolveEvent(e.Id,GroupService.Teach));
        opening.Organizations[group.Id].Members[junior] = MembershipStatus.RegularMember;
        other.ResolveEvent(e.Id,GroupService.Teach);
        Assert.Contains(CharacterSkill.CulturalWork,Replay(opening).Characters[junior].Skills);
        Assert.DoesNotContain(opening.Transactions,t => t.Category == GroupService.Expense);
        Assert.Equal(group.Cash,opening.Organizations[group.Id].Cash);
        Assert.Single(opening.History,h => h.Type == GroupService.Taught);
    }

    [Fact]
    public void Lost_authority_never_spends_on_behalf_of_the_player_and_a_lapsed_offer_cannot_be_reused()
    {
        var w = Printed();
        var sim = Sim(w);
        var e = Offer(w);
        w.SelectOrganization(w.Organizations.Keys.First(id => id != e.OrganizationId));
        Assert.Empty(sim.OfferedChoices(e.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,GroupService.Print));
        sim.AdvanceTo(e.TriggeredOn.AddDays(GroupService.Window));
        w.SelectOrganization(e.OrganizationId);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,GroupService.Teach));
        Assert.Equal(w.CurrentDate,Offer(Replay(w)).ResolvedOn);
        Assert.Null(Offer(w).SelectedChoiceId);
        Assert.DoesNotContain(w.History,h => h.Type is GroupService.Taught or GroupService.Paid);
    }

    [Fact]
    public void Fifty_years_of_real_trips_earn_four_invitations_and_duplicate_bookings_do_not_count_twice()
    {
        var w = CampaignFactory.CreateNewCampaign(99);
        var owner = w.SelectedOrganizationId!.Value;
        var sim = Sim(w);
        for (int year=2026; year<=2075; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            foreach (var match in sim.UpcomingMatchdays(owner).Where(f => f.AwayClubId == w.Organizations[owner].ClubId).Take(2))
            {
                sim.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.AwayRail);
                sim.AdvanceTo(match.Date);
                foreach (var e in sim.PendingPlayerEvents().Where(e => e.DefinitionId == GroupService.Key))
                    sim.ResolveEvent(e.Id,GroupService.Decline);
            }
            if (year == 2050)
            {
                w = Replay(w);
                sim = Sim(w);
            }
        }
        var final = Replay(w);
        var terms = final.TriggeredEvents.Where(e => e.DefinitionId == GroupService.Key)
            .Select(e => GroupService.Describe(final,e)).ToArray();
        Assert.Equal(new[]{10,25,40,50},terms.Select(t => t.Years));
        Assert.All(terms,t => Assert.Equal((ServiceKind.Away,CharacterSkill.Logistics),(t.Kind,t.Skill)));
        Assert.DoesNotContain(final.Transactions,t => t.Category == GroupService.Expense);
    }

    [Fact]
    public void Community_milestone_requires_a_completed_gathering_and_blocks_the_career_character()
    {
        var w = CampaignFactory.CreateNewCampaign(99);
        var group = w.Organizations[w.SelectedOrganizationId!.Value];
        var id = new CharacterId(w.NextDeterministicGuid());
        w.Characters.Add(id,new Character(id,"Host",new DateOnly(2008,1,1),group.ClubId));
        group.Members[id] = MembershipStatus.ActiveMember;
        var sim = Sim(w);
        for (int year=2026; year<=2035; year++)
        {
            sim.AdvanceTo(new DateOnly(year,10,1));
            var meeting = sim.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,
                w.CurrentDate.AddDays(2),null);
            Assert.DoesNotContain(w.TriggeredEvents,e => e.DefinitionId == GroupService.Key);
            sim.AdvanceTo(meeting.EventDate);
        }
        var e = Offer(w);
        Assert.Equal((10,ServiceKind.Community,CharacterSkill.CommunityWork),GroupService.Describe(Replay(w),e));
        Assert.Equal(id,Assert.Single(e.EligibleCharacters));
        sim.BeginPersonalCareer(id);
        Assert.Empty(sim.OfferedChoices(e.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,GroupService.Print));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(e.Id,GroupService.Teach));
        Assert.DoesNotContain(CharacterSkill.CommunityWork,w.Characters[id].Skills);
        sim.ResolveEvent(e.Id,GroupService.Decline);
    }

    [Fact]
    public void Cancelled_travel_and_an_understaffed_tenth_gathering_never_award_a_decade()
    {
        var w = CampaignFactory.CreateNewCampaign(99);
        var group = w.Organizations[w.SelectedOrganizationId!.Value];
        var sim = Sim(w);
        for (int year=2026; year<=2035; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            var away = sim.UpcomingMatchdays(group.Id).First(f => f.AwayClubId == group.ClubId);
            sim.ConfirmMatchdayPlan(group.Id,away.Id,MatchdayPlanCatalog.AwayRail);
            if (year == 2035) sim.CancelAwayTravel(group.Id,away.Id);
            sim.AdvanceTo(away.Date);
            sim.AdvanceTo(new DateOnly(year,10,1));
            sim.ScheduleCommunityEvent(group.Id,year == 2035 ? CommunityEventKind.Tournament : CommunityEventKind.Culture,
                year == 2035 ? CommunityEventScale.Open : CommunityEventScale.Local,w.CurrentDate.AddDays(6),null);
            sim.AdvanceTo(w.CurrentDate.AddDays(6));
        }
        Assert.Equal(9,w.CommunityEvents.Count(x => x.Outcome?.Result == CommunityEventResult.Completed));
        Assert.Equal(9,w.MatchdayPlans.Count(x => x.Outcome is {Attendance: > 0}));
        sim.AdvanceTo(new DateOnly(2040,7,1));
        Assert.DoesNotContain(Replay(w).TriggeredEvents,e => e.DefinitionId == GroupService.Key);
    }
}
