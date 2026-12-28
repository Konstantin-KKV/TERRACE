using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState EditorsTable()
    {
        var world=ReadingAlumna();
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.MillhavenCopy(group,MillhavenColumn.Illustrations));
        var booking=Assert.IsType<CommunityEventPreview>(sim.EditorsNight(group));
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,booking.Date,null);
        Assert.Null(sim.EditorsNight(group));
        Assert.Null(sim.MillhavenCopy(group,MillhavenColumn.Illustrations));
        sim.AdvanceTo(booking.Date);
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(MillhavenColumn.Illustrations,true)]
    [InlineData(MillhavenColumn.Community,true)]
    [InlineData(MillhavenColumn.Illustrations,false)]
    public void MillhavenDesk_admission_and_real_skills_shape_the_next_event(MillhavenColumn column,bool admit)
    {
        var world=EditorsTable();
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var offer=Assert.IsType<MillhavenDesk>(sim.MillhavenCopy(owner,column));
        var cash=world.Organizations[owner].Cash;
        var before=world.CharacterBeliefs.ToArray();
        var population=ResidenceRegister.Read(world);
        var residents=population.Residents[InterruptedSeason.Town.Id];
        var applicant=MillhavenDesk.Correspondent(column);
        if (column==MillhavenColumn.Community) SavePriorities(world,"editors");
        Assert.Throws<InvalidOperationException>(()=>sim.PrintMillhaven(offer with { Report=default }));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        var desk=sim.PrintMillhaven(offer);
        Assert.Null(sim.MillhavenCopy(owner,MillhavenColumn.Community));
        Assert.Throws<InvalidOperationException>(()=>sim.PrintMillhaven(offer));
        Assert.Equal(cash-MillhavenDesk.Cost,world.Organizations[owner].Cash);
        var people=ResidenceRegister.Read(world);
        Assert.Equal(residents+1,people.Residents[InterruptedSeason.Town.Id]);
        Assert.Equal(population.Changes(InterruptedSeason.Town.Id),people.Changes(InterruptedSeason.Town.Id));
        Assert.True(before.SequenceEqual(world.CharacterBeliefs.Take(before.Length)));
        Assert.Contains(MillhavenDesk.Position(applicant.Id),world.CharacterBeliefs);
        Assert.Equal(MembershipStatus.Candidate,world.Organizations[owner].Members[applicant.Id]);
        Assert.Null(sim.PublishedNewsItem(owner,desk.Application().Id));
        Assert.False(sim.IsHistoryVisibleTo(desk.Application(),HarbourLease.Assembly));
        Assert.NotNull(sim.PublishedNewsItem(owner,world.History.Single(e=>e.Type==MillhavenDesk.Evidence).Id));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var date=world.CurrentDate.AddDays(10);
        var next=sim.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Open,date);
        if (admit)
        {
            if (sim.AdmissionUnavailableReason(owner,applicant.Id)!=null) sim.WaiveAdmissionRule(owner,applicant.Id);
            sim.AdmitCandidate(owner,applicant.Id);
        }
        var actual=sim.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Open,date);
        Assert.Equal(next.ExpectedParticipants+(admit?1:0),actual.ExpectedParticipants);
        Assert.Equal(next.EstimatedImpact+(admit ? column==MillhavenColumn.Illustrations?3:1 :0),actual.EstimatedImpact);
        var held=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Open,date,null);
        sim.AdvanceTo(date);
        world=CoastsLoad(world);
        var outcome=world.CommunityEvents.Single(e=>e.Id==held.Id).Outcome!;
        Assert.Equal(admit,outcome.Participants.Contains(applicant.Id));
        Assert.Equal(actual.EstimatedImpact,outcome.Impact);
        Assert.Equal(desk,world.ReadingDesk);
        Console.WriteLine($"MILL_DESK {column} admitted={admit} people={outcome.Participants.Count} stories={outcome.Impact} fee={held.Cost}");
    }
    [Fact]
    public void MillhavenDesk_real_participation_funds_and_21_day_window_are_required()
    {
        var world=EditorsTable();
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var offer=sim.MillhavenCopy(owner,MillhavenColumn.Illustrations)!;
        var prior=world.Organizations[owner];
        var night=world.CommunityEvents.Single(e=>e.Id==offer.Evening);
        var absent=night with {Outcome=night.Outcome! with {Participants=[PrintResidency.Guest,MillhavenLetter.Singer]}};
        Assert.Null(MillhavenDesk.From(world,owner,absent,offer.Column,world.CurrentDate));
        Assert.Null(MillhavenDesk.From(world,owner,night with {Cost=0},offer.Column,world.CurrentDate));
        var entries=world.Transactions.Count;
        world.Organizations[owner]=prior with {Cash=MillhavenDesk.Cost-1};
        Assert.Throws<InvalidOperationException>(()=>sim.PrintMillhaven(offer));
        Assert.Equal(entries,world.Transactions.Count);
        Assert.False(world.Characters.ContainsKey(MillhavenDesk.Artist));
        world.Organizations[owner]=prior;
        sim.AdvanceTo(offer.Filed.AddDays(21));
        Assert.NotNull(sim.MillhavenCopy(owner,offer.Column));
        Assert.Throws<InvalidOperationException>(()=>sim.PrintMillhaven(offer));
        sim.AdvanceTo(offer.Filed.AddDays(22));
        Assert.Null(sim.MillhavenCopy(owner,offer.Column));
        Assert.Null(CoastsLoad(world).ReadingDesk);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MillhavenDesk_private_background_does_not_select_an_editor_or_change_public_views(bool different)
    {
        var world=EditorsTable();
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(MillhavenArchive.Applicant);
        sim.DescribeSelf(SelfDescription.Blank with {Ethnicity=different?"X":"Y",Tradition=different?"Letters":"Talks",
            Cultures=different?["Millhaven"]:["Northport","Millhaven"],Politics=different?PoliticalLife.Neutral:PoliticalLife.Involved});
        sim.SetPersonalMode(false);
        var artist=sim.MillhavenCopy(owner,MillhavenColumn.Illustrations)!;
        var steward=sim.MillhavenCopy(owner,MillhavenColumn.Community)!;
        Assert.Equal(artist.Evening,steward.Evening);
        sim.PrintMillhaven(steward);
        var applicant=MillhavenDesk.Steward;
        if (sim.AdmissionUnavailableReason(owner,applicant)!=null) sim.WaiveAdmissionRule(owner,applicant);
        sim.AdmitCandidate(owner,applicant);
        world=CoastsLoad(world);
        Assert.Equal(-45,world.CharacterBeliefs.Single(b=>b.CharacterId==applicant).Value);
        Assert.Equal(65,MillhavenDesk.Position(MillhavenDesk.Artist).Value);
        Assert.Equal(5,CampaignSimulator.ForLivePilot(world).PreviewCommunityEvent(owner,CommunityEventKind.Charity,
            CommunityEventScale.Open,world.CurrentDate.AddDays(10)).ExpectedParticipants);
        Assert.DoesNotContain(world.History.Where(h=>h.Type is MillhavenDesk.Reply or MillhavenDesk.Evidence),
            h=>h.RelatedEntityIds.Contains(world.Career!.StartedId.Value));
    }

    [Fact]
    public void MillhavenDesk_cannot_replace_the_clipping_or_publish_the_application()
    {
        var world=EditorsTable();
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var desk=sim.PrintMillhaven(sim.MillhavenCopy(owner,MillhavenColumn.Community)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=234,
                x=>x["ReadingDesk"]=null,
                x=>x["ReadingDesk"]!["Filed"]="2051-08-15",
                x=>x["ReadingDesk"]!["Payment"]=Guid.NewGuid(),
                x=>x["ReadingDesk"]!["Report"]!["Value"]=desk.Lesson.Value,
                x=>x["ReadingDesk"]!["Nomination"]!["Value"]=desk.Report.Value,
                x=>x["ReadingDesk"]!["Column"]=0,
                x=>x["History"]!.AsArray().Single(e=>(string?)e!["Type"]==MillhavenDesk.Reply)!["RestrictedTo"]=null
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
