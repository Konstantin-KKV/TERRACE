using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class ServicePracticeTests
{
    private static WorldState Example()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world,recurringPilotSeasons:true,boundRecurringAgenda:true);
        var club = world.Organizations[owner].ClubId;
        foreach (var year in new[]{2026,2027})
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            foreach (var match in sim.UpcomingMatchdays(owner).Take(year == 2026 ? 2 : 1))
            {
                sim.ConfirmMatchdayPlan(owner,match.Id,match.HomeClubId == club
                    ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
                sim.PrepareChant(owner,match.Id,ChantCatalog.NorthBankPulse);
                sim.AdvanceTo(match.Date);
            }
        }
        var actor = world.Organizations[owner].LeaderId!.Value;
        var partner = world.Organizations[owner].Members.Keys.Single(id => id != actor);
        sim.BeginPersonalCareer(actor);
        Assert.Empty(sim.ServicePractices());
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,owner,partner);
        Assert.Empty(sim.ServicePractices());
        sim.AdvanceTo(world.CurrentDate.AddDays(ServiceRecord.Gap));
        return world;
    }

    private static WorldState Reload(WorldState world,Action<JsonObject>? edit = null)
    {
        var dir = Directory.CreateTempSubdirectory("terrace-practice-");
        try
        {
            var file = Path.Combine(dir.FullName,"test.json");
            var store = new JsonCampaignStore();
            store.Save(world,file);
            if (edit != null)
            {
                var data = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
                edit(data);
                File.WriteAllText(file,data.ToJsonString());
            }
            return store.Load(file);
        }
        finally { dir.Delete(recursive:true); }
    }

    [Fact]
    public void Three_public_performances_and_an_existing_tie_open_one_private_session()
    {
        var world = Reload(Example());
        var sim = CampaignSimulator.ForLivePilot(world);
        var actor = world.Career!.CharacterId;
        var before = (world.IdentifierSequence,world.History.Count);
        var choice = Assert.Single(sim.ServicePractices());
        Assert.Equal(3,choice.Days);
        Assert.Equal(CharacterSkill.CulturalWork,choice.Skill);
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count));
        Assert.DoesNotContain(choice.Skill,world.Characters[actor].Skills);
        var free = sim.PersonalFreeHours(world.CurrentDate);
        var prior = world.Relationships.Single(t => t.From == choice.Teacher && t.To == actor);
        sim.AttendServicePractice(choice);
        Assert.Equal(free-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.True(world.Relationships.Single(t => t.From == choice.Teacher && t.To == actor).Trust > prior.Trust);
        Assert.Throws<InvalidOperationException>(() => sim.AttendServicePractice(choice));
        var loaded = Reload(world);
        Assert.Contains(choice.Skill,loaded.Characters[actor].Skills);
        var receipt = Assert.Single(loaded.History,h => h.Type == ServiceRecord.Lesson);
        Assert.Empty(receipt.RestrictedTo!);
        Assert.Equal(2,loaded.Memories.Count(m => m.HistoricalEventId == receipt.Id));
        Assert.Empty(CampaignSimulator.ForLivePilot(loaded).ServicePractices());
        Assert.Throws<InvalidDataException>(() => Reload(world,data => data["History"]!.AsArray()
            .Single(h => h!["Type"]!.ToString() == ServiceRecord.Lesson)!["RelatedEntityIds"]![4] = Guid.NewGuid()));
    }

    [Fact]
    public void Hidden_work_does_not_count_and_a_stale_offer_cannot_teach()
    {
        var world = Example();
        var sim = CampaignSimulator.ForLivePilot(world);
        var choice = Assert.Single(sim.ServicePractices());
        var row = world.History.FindIndex(h => h.Id == choice.Source);
        world.History[row] = world.History[row] with { RestrictedTo = [choice.Group] };
        Assert.Empty(sim.ServicePractices());
        var before = (world.IdentifierSequence,world.History.Count);
        Assert.Throws<InvalidOperationException>(() => sim.AttendServicePractice(choice));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count));
    }

    [Fact]
    public void Earlier_editions_exclude_later_credits_and_retirement_ends_teaching_without_undoing_the_work()
    {
        var world = Example();
        var sim = CampaignSimulator.ForLivePilot(world);
        var offer = Assert.Single(sim.ServicePractices());
        Assert.Empty(ServiceRecord.ForTeam(world,offer.Group,offer.Latest.AddDays(-1)));
        var teacher = world.Characters[offer.Teacher];
        world.Characters[teacher.Id] = teacher with { SteppedBackOn = world.CurrentDate };
        Assert.Empty(sim.ServicePractices());
        Assert.Throws<InvalidOperationException>(() => sim.AttendServicePractice(offer));
        var track = ServiceRecord.ForTeam(world,offer.Group,world.CurrentDate).Single(t => t.Member == teacher.Id);
        Assert.Equal(offer.Opening,track.Days[0].Source);
        Assert.Equal(offer.Source,track.Days[^1].Source);
    }

    [Fact]
    public void Public_credits_cannot_overrule_withdrawn_trust_or_a_busy_calendar()
    {
        var world = Example();
        var sim = CampaignSimulator.ForLivePilot(world);
        var offer = Assert.Single(sim.ServicePractices());
        var i = world.Relationships.FindIndex(r => r.From == offer.Teacher && r.To == world.Career!.CharacterId);
        var tie = world.Relationships[i];
        world.Relationships[i] = tie with { Trust = -1 };
        Assert.Empty(sim.ServicePractices());
        Assert.Throws<InvalidOperationException>(() => sim.AttendServicePractice(offer));
        world.Relationships[i] = tie;
        foreach (var kind in new[]{PersonalActionKind.Family,PersonalActionKind.Study,PersonalActionKind.Volunteer})
            sim.DoPersonalActivity(kind);
        Assert.Equal(1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.False(Assert.Single(sim.ServicePractices()).HasTime);
        Assert.Throws<InvalidOperationException>(() => sim.AttendServicePractice(offer));
        Assert.DoesNotContain(world.History,h => h.Type == ServiceRecord.Lesson);
    }
}
