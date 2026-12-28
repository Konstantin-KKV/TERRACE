using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReadingAlumna(string route=ArchiveCustody.Oral)
    {
        var world=ReadingRoomAnniversary();
        var group=world.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(world);
        game.InviteMillhavenReader(group);
        var liv=MillhavenArchive.Applicant;
        game.WaiveAdmissionRule(group,liv);
        game.AdmitCandidate(group,liv);
        var day=game.MillhavenLesson(group)!.Date;
        game.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        game.AdvanceTo(day);
        game.ResolveEvent(world.TriggeredEvents.Single(e=>e.OrganizationId==group && e.DefinitionId==ArchiveCustody.Key).Id,route);
        game.AdvanceTo(day.AddDays(ArchiveCustody.Delay));
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(FamilyRoots.Both,true)]
    [InlineData(FamilyRoots.Both,false)]
    [InlineData(FamilyRoots.Millhaven,true)]
    [InlineData(FamilyRoots.Northport,false)]
    public void FamilyReading_links_an_adult_readers_own_choices_to_real_earlier_issues(FamilyRoots roots,bool local)
    {
        var world=ReadingAlumna();
        var who=MillhavenArchive.Applicant;
        var group=world.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(world);
        var team=local ? InterruptedSeason.TownClub.Id : HarbourLease.Northport;
        Assert.Null(game.FamilyEdition(roots,team));
        if (roots==FamilyRoots.Both && local) SavePriorities(world,"alumna");
        game.BeginPersonalCareer(who);
        var career=world.Career!;
        if (roots==FamilyRoots.Both && local) SavePriorities(world,"liv");
        var hours=game.PersonalFreeHours(world.CurrentDate);
        var money=world.PersonalBalance(who);
        var party=world.Organizations[group].Cash;
        var home=career.FamilySupport;
        var old=world.History.ToArray();
        var people=world.CharacterBeliefs.ToArray();
        var offer=Assert.IsType<FamilyReading>(game.FamilyEdition(roots,team));
        Assert.Throws<InvalidOperationException>(()=>game.ReadWithFamily(offer with {Article=default}));
        var filed=game.ReadWithFamily(offer);
        Assert.Throws<InvalidOperationException>(()=>game.ReadWithFamily(offer));
        Assert.Equal(money-PersonalCareer.VisitCost,world.PersonalBalance(who));
        Assert.Equal(hours-PersonalCareer.VisitHours,game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(home+PersonalCareer.VisitSupport,career.FamilySupport);
        Assert.Equal(party,world.Organizations[group].Cash);
        Assert.Equal(people,world.CharacterBeliefs);
        Assert.True(old.SequenceEqual(world.History.Take(old.Length)));
        Assert.Equal(HarbourLease.Northport,world.Characters[who].ClubAffinity);
        Assert.Equal(team.Value,world.History.Single(e=>e.Id==filed.Article).RelatedEntityIds.ElementAt(1));
        Assert.Equal(roots==FamilyRoots.Both?2:1,career.CurrentDescription.Cultures.Length);
        Assert.False(career.CurrentDescription.ShareCultures);
        Assert.Null(career.Identity);
        var proof=career.Descriptions!.Single(d=>d.Family!=null);
        Assert.Null(game.PublishedNewsItem(group,proof.Entry(career).Id));
        Assert.Empty(world.History.Single(h=>h.Id==proof.Entry(career).Id).RestrictedTo!);
        game.DescribeSelf(SelfDescription.Blank with {Cultures=["Reading room"],Belonging=LocalIdentity.City});
        var restored=CoastsLoad(world).Career!;
        Assert.Equal(filed,restored.Descriptions!.Single(d=>d.Family!=null).Family);
        Assert.Equal(new[]{"Reading room"},restored.CurrentDescription.Cultures);
        Assert.Equal("",restored.CurrentDescription.Ethnicity);
    }

    [Fact]
    public void FamilyReading_requires_actual_teaching_and_keeps_existing_private_choices()
    {
        var world=ReadingAlumna(ArchiveCustody.Leave);
        var sim=CampaignSimulator.ForLivePilot(world);
        var who=MillhavenArchive.Applicant;
        sim.BeginPersonalCareer(who);
        Assert.Null(sim.FamilyEdition(FamilyRoots.Both,HarbourLease.Northport));
        world=ReadingAlumna(ArchiveCustody.Copy);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(who);
        Assert.NotNull(sim.FamilyEdition(FamilyRoots.Both,HarbourLease.Northport));
        sim.DescribeSelf(SelfDescription.Blank with {Cultures=["Own account"]});
        Assert.Null(sim.FamilyEdition(FamilyRoots.Both,HarbourLease.Northport));
        Assert.Equal("Own account",CoastsLoad(world).Career!.CurrentDescription.Cultures.Single());
    }
    [Fact]
    public void FamilyReading_is_optional_private_and_never_licenses_a_change_to_civic_views()
    {
        var world=ReadingAlumna();
        var sim=CampaignSimulator.ForLivePilot(world);
        var who=MillhavenArchive.Applicant;
        sim.BeginPersonalCareer(who);
        var career=world.Career!;
        sim.SetSupporterIdentity(new(["A","B"],["Elder"],["English"],"Scarf"));
        sim.DescribeSelf(SelfDescription.Blank with {Ethnicity="Own words",Tradition="Reading",
            Politics=PoliticalLife.Independent,Practice="Meetings"});
        var opinion=new Conviction(CivicTopic.Equality,1,Importance.Medium,Importance.High,Disclosure.Private);
        sim.ReflectOn(opinion);
        var file=sim.FamilyEdition(FamilyRoots.Both,HarbourLease.Northport)!;
        sim.ReadWithFamily(file);
        var note=career.Descriptions!.Single(e=>e.Family!=null);
        var proof=world.History.Single(e=>e.Id==note.Entry(career).Id);
        Assert.All(world.Organizations.Keys,owner=>Assert.False(sim.IsHistoryVisibleTo(proof,owner)));
        Assert.Equal(opinion,career.PersonalView(opinion.Topic));
        var previous=career.CurrentDescription;
        Assert.Equal("Own words",previous.Ethnicity);
        Assert.Equal(PoliticalLife.Independent,previous.Politics);
        Assert.Equal("Reading",previous.Tradition);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            Assert.Equal(new[]{"A","B"},restored.Career!.Identity!.Citizenships);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            JsonNode Family(JsonNode x)=>x["PersonalCareer"]!["Descriptions"]!.AsArray().Single(e=>e!["Family"]!=null)!["Family"]!;
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=233,
                x=>Family(x)["Roots"]=76,
                x=>Family(x)["Visit"]!["Value"]=file.Lesson.Value,
                x=>Family(x)["Lesson"]!["Value"]=file.Article.Value,
                x=>Family(x)["Article"]!["Value"]=file.Lesson.Value,
                x=>Family(x)["Follow"]!["Value"]=Guid.NewGuid(),
                x=>x["History"]!.AsArray().Single(h=>(string?)h!["Id"]==proof.Id.Value.ToString())!["RestrictedTo"]=null
            })
            {
                var copy=json.DeepClone();
                corrupt(copy);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
