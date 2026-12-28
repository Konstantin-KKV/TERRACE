using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false,false)]
    [InlineData(false,false,false)]
    [InlineData(true,true,false)]
    [InlineData(false,false,true)]
    public void CoastReply_EditorsCanAnswerAnActualMissedVisitWithoutChangingAdmission(bool paid,bool cancel,bool decline)
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Application);
        var owner=world.SelectedOrganizationId!.Value;
        var stranger=world.Organizations.Keys.Single(k=>k!=owner);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,9,20));
        var intro=sim.EditionOffer(owner,NorthLetter)!;
        Assert.NotNull(intro);
        var old=sim.PublishTogether(intro,PressCredit.Separate);
        sim.AdvanceTo(new DateOnly(2026,9,25));
        var visit=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.VisitAbroad);
        var day=world.Fixtures.Single(p=>p.Id==visit.FixtureId).Date;
        if(paid) sim.ConfirmMatchdayPlan(owner,visit.FixtureId,MatchdayPlanCatalog.InternationalRail);
        sim.AdvanceTo(new DateOnly(2026,9,30));
        var prior=Assert.Single(world.TwinEditions);
        Assert.Equal(ReadingResult.Exchanged,prior.Result);
        var editors=new[]{old.Home.Editor,old.Guest.Editor};
        Relationship[] Both()=>world.Relationships.Where(r=>editors.Contains(r.From) && editors.Contains(r.To)).ToArray();
        var contacts=Both();
        Assert.Equal(2,contacts.Length);
        Assert.All(contacts,r=>Assert.Equal(4,r.Trust));
        var friendship=sim.OrganizationRelationshipBetween(owner,NorthLetter);
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var terms=world.CoastAgreements.Last();
        Assert.Equal(DiplomaticContact.Strained,terms.Contact);
        Assert.Equal(VisitorRule.Closed,terms.Entry);
        Assert.Null(sim.EditionOffer(owner,NorthLetter));
        if(cancel) sim.CancelAwayTravel(owner,visit.FixtureId);
        sim.AdvanceTo(terms.Effective);
        Assert.Equal(contacts,Both());
        Assert.Equal(friendship,sim.OrganizationRelationshipBetween(owner,NorthLetter));
        Assert.Null(sim.EditionOffer(owner,NorthLetter));
        sim.AdvanceTo(day.AddDays(1));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var outcome=world.InternationalPrograms.Single().Outcome!;
        var reply=sim.EditionOffer(owner,NorthLetter);
        if(paid && !cancel)
        {
            Assert.Equal(2,outcome.Participants.Count);
            Assert.Null(reply);
            SavePriorities(world,"reply-paid");
            return;
        }
        Assert.Empty(outcome.Participants);
        Assert.Equal(contacts,Both());
        Assert.NotNull(reply);
        Assert.Equal(new CoastReply(outcome.HistoryId,terms.Record),reply.Reply);
        Assert.True(reply.On<reply.Link.Reopen);
        Assert.Equal(old.Home.Editor,reply.Home.Editor);
        Assert.Equal(old.Guest.Editor,reply.Guest.Editor);
        var funds=world.Organizations[owner].Cash;
        var theirs=world.Organizations[NorthLetter].Cash;
        if(decline)
        {
            var n=world.Relationships.FindIndex(r=>r.From==old.Guest.Editor && r.To==old.Home.Editor);
            world.Relationships[n]=world.Relationships[n] with {Trust=0};
            Assert.Null(sim.EditionOffer(owner,NorthLetter));
            Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(reply,PressCredit.Separate));
            Assert.Equal(funds,world.Organizations[owner].Cash);
            Assert.Equal(theirs,world.Organizations[NorthLetter].Cash);
            sim.AdvanceTo(reply.Link.Reopen!.Value);
            Assert.Null(sim.EditionOffer(owner,NorthLetter)!.Reply);
            return;
        }
        SavePriorities(world,cancel?"reply-back":"reply-missed");
        var follow=sim.PublishTogether(reply,PressCredit.Separate);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(reply,PressCredit.Separate));
        Assert.Equal(funds-35,world.Organizations[owner].Cash);
        Assert.Equal(theirs-35,world.Organizations[NorthLetter].Cash);
        Assert.DoesNotContain(sim.VisibleHistory(stranger),r=>r.Id==follow.Agreement);
        Assert.Null(sim.PublishedNewsItem(owner,follow.Agreement));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var text=File.ReadAllText(path);
            foreach(var change in new[]{"FormatVersion","Missed","Terms","Reply"})
            {
                var doc=JsonNode.Parse(text)!;
                var entry=doc["TwinEditions"]![1]!;
                Assert.Equal(230,doc["FormatVersion"]!.GetValue<int>());
                if(change=="FormatVersion") doc[change]=229;
                else if(change=="Reply") entry[change]=null;
                else entry["Reply"]![change]!["Value"]=Guid.Empty.ToString();
                File.WriteAllText(path,doc.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(follow.On);
        var end=CoastsLoad(world);
        Assert.Equal(ReadingResult.Exchanged,end.TwinEditions.Last().Result);
        Assert.Equal(follow.Reply,end.TwinEditions.Last().Reply);
        Assert.True(PressLink.From(end.EditionsOf(owner,NorthLetter),end.CurrentDate).Friends);
        Assert.Equal(4,end.OrganizationRelationships.Single(t=>t.From==owner && t.To==NorthLetter).Trust);
        Assert.Equal(8,end.Relationships.Single(t=>t.From==old.Home.Editor && t.To==old.Guest.Editor).Trust);
        Assert.Equal(0,end.CoastVisits(terms.Issued,end.CurrentDate));
        Assert.Empty(end.InternationalPrograms.Single().Outcome!.Participants);
        Assert.Equal(terms,end.CoastOn(end.CurrentDate));
        Assert.Null(CampaignSimulator.ForLivePilot(end).EditionOffer(owner,NorthLetter));
    }
}
