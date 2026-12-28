using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReadingRoomAnniversary(BranchAutonomy rule=BranchAutonomy.SelfGoverning)
    {
        var world=ReadingTable(2);
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.True(sim.FoundBranch(HarbourLease.Assembly,MillhavenLetter.Site,PrintResidency.Guest,rule));
        var group=world.RegionalBranches.Single(b=>b.SiteId==MillhavenLetter.Site).BranchOrganizationId;
        world.SelectOrganization(group);
        var anniversary=MillhavenArchive.Anniversary(world);
        sim.AdvanceTo(anniversary.AddDays(-1));
        Assert.False(sim.CanInviteReader(group));
        sim.AdvanceTo(anniversary);
        Console.WriteLine($"MILL_SCHOOL on={anniversary:yyyy-MM-dd} balance={world.Organizations[group].Cash} roster={world.Organizations[group].Members.Count} leader={world.Organizations[group].LeaderId} active={world.Organizations[group].Members[PrintResidency.Guest]}");
        Assert.True(sim.CanInviteReader(group));
        Assert.DoesNotContain(sim.InternationalExchangePartners(group),partner=>partner.Id==HarbourLease.Assembly);
        return CoastsLoad(world);
    }

    [Fact]
    public void MillhavenArchive_before_the_anniversary_or_after_five_years_there_is_no_offer()
    {
        var world=ReadingRoomAnniversary();
        var sim=CampaignSimulator.ForLivePilot(world);
        if (Environment.GetEnvironmentVariable("TERRACE_QA_MILLHAVEN_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"reading-room.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:true);
        }
        var anniversary=world.CurrentDate;
        sim.AdvanceTo(anniversary.AddYears(5));
        Assert.False(sim.CanInviteReader(world.SelectedOrganizationId!.Value));
        Assert.False(CoastsLoad(world).Characters.ContainsKey(MillhavenArchive.Applicant));
    }

    [Fact]
    public void MillhavenArchive_requires_the_loaned_first_programme_a_private_request_and_the_named_learner()
    {
        var world=ReadingRoomAnniversary();
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var loan=sim.InviteMillhavenReader(group);
        var liv=MillhavenArchive.Applicant;
        sim.WaiveAdmissionRule(group,liv);
        sim.AdmitCandidate(group,liv);
        var day=sim.MillhavenLesson(group)!.Date;
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.AdvanceTo(day);
        world=CoastsLoad(world);
        var offer=world.TriggeredEvents.Single(e=>e.OrganizationId==group && e.DefinitionId==ArchiveCustody.Key);
        var other=world.Collectibles.Single(c=>c.SourceEventId==world.MillhavenLetters[1].Evening);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path,out var times);
            InvitationSaveChecks.Verify(world,restored,times.FormatVersion,118,path,store);
            Assert.Equal(loan,restored.ArchiveRequest);
            Assert.Equal(offer.TriggeringHistoryId,restored.TriggeredEvents.Single(e=>e.Id==offer.Id).TriggeringHistoryId);
            var contents=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Lost","WrongGroup","Early","Late","Nominee","Public","Notice","Second","Reader"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(times.FormatVersion,j["FormatVersion"]!.GetValue<int>());
                var item=j["ArchiveRequest"]!;
                var request=j["History"]!.AsArray().Single(t=>t!["Id"]!.GetValue<string>()==loan.Record.Value.ToString())!;
                var lesson=j["History"]!.AsArray().Single(t=>t!["Id"]!.GetValue<string>()==offer.TriggeringHistoryId.Value.ToString())!;
                switch (field)
                {
                    case "Format": j["FormatVersion"]=117; break;
                    case "Lost": j["ArchiveRequest"]=null; break;
                    case "WrongGroup": item["Branch"]!["Value"]=HarbourLease.Assembly.Value; break;
                    case "Early": item["Filed"]="2026-07-01"; break;
                    case "Late": item["Filed"]="2099-07-01"; break;
                    case "Nominee": item["Nomination"]!["Value"]=loan.Record.Value; break;
                    case "Public": request["RestrictedTo"]=null; break;
                    case "Notice": request["RelatedEntityIds"]![5]=Guid.Empty; break;
                    case "Second": lesson["RelatedEntityIds"]![1]=other.Id.Value; break;
                    case "Reader": lesson["RelatedEntityIds"]![4]=MillhavenLetter.Singer.Value; break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(ArchiveCustody.Copy,CharacterSkill.CulturalWork)]
    [InlineData(ArchiveCustody.Oral,CharacterSkill.Mentorship)]
    [InlineData(ArchiveCustody.Leave,null)]
    public void MillhavenArchive_learning_uses_the_moved_witness_and_a_real_parent_programme(string route,CharacterSkill? skill)
    {
        var world=ReadingRoomAnniversary();
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var erik=PrintResidency.Guest;
        var liv=MillhavenArchive.Applicant;
        var request=sim.InviteMillhavenReader(group);
        Assert.Throws<InvalidOperationException>(()=>sim.InviteMillhavenReader(group));
        Assert.Null(sim.MillhavenLesson(group));
        world=CoastsLoad(world);
        Assert.Equal(request,world.ArchiveRequest);
        sim=CampaignSimulator.ForLivePilot(world);
        var old=world.Organizations[group].LeadershipConfidence;
        Assert.NotNull(sim.AdmissionUnavailableReason(group,liv));
        sim.WaiveAdmissionRule(group,liv);
        sim.AdmitCandidate(group,liv);
        Assert.Equal(Math.Max(0,old-GovernancePolicy.WaiverConfidenceCost),world.Organizations[group].LeadershipConfidence);
        var day=sim.MillhavenLesson(group)!.Date;
        var money=world.Organizations[group].Cash;
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.AdvanceTo(day);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var offer=world.TriggeredEvents.Single(e=>e.OrganizationId==group && e.DefinitionId==ArchiveCustody.Key);
        Assert.Equal(new[]{erik,liv},offer.EligibleCharacters);
        var found=world.History.Single(h=>h.Id==offer.TriggeringHistoryId);
        var issue=world.Collectibles.Single(c=>c.Id.Value==found.RelatedEntityIds.ElementAt(1));
        Assert.Equal(HarbourLease.Assembly,issue.OwnerId);
        Assert.Equal(world.MillhavenLetters[0].Evening,issue.SourceEventId);
        sim.ResolveEvent(offer.Id,route);
        Assert.Equal(money-35m-(route==ArchiveCustody.Copy?35m:0m),world.Organizations[group].Cash);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(day.AddDays(20));
        Assert.DoesNotContain(world.Characters[liv].Skills,s=>s is CharacterSkill.CulturalWork or CharacterSkill.Mentorship);
        sim.AdvanceTo(day.AddDays(21));
        world=CoastsLoad(world);
        if (skill.HasValue) Assert.Contains(skill.Value,world.Characters[liv].Skills);
        else Assert.DoesNotContain(world.Characters[liv].Skills,s=>s is CharacterSkill.CulturalWork or CharacterSkill.Mentorship);
        Assert.Equal(skill.HasValue,world.History.Any(h=>h.Type==ArchiveCustody.Taught && h.RelatedEntityIds.Contains(liv.Value)));
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(world.Interruption!.On.AddYears(50));
        world=CoastsLoad(world);
        Assert.Contains(issue,world.Collectibles);
        Assert.Contains(world.History,h=>h.Id==request.Record);
        if (skill.HasValue) Assert.Contains(skill.Value,world.Characters[liv].Skills);
        Console.WriteLine($"MILL_MEMORY 2076 method={route} age={world.Characters[liv].Age(world.CurrentDate)} skills={string.Join(",",world.Characters[liv].Skills)}");
    }
}
