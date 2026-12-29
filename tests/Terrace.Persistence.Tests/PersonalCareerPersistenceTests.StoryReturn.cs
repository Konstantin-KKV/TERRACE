using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void StoryEvening_return_after_three_seasons_needs_another_shared_visit()
    {
        var world=MuseumReply();
        var sim=new CampaignSimulator(world);
        var owner=world.SelectedOrganizationId!.Value;
        var first=Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        var guest=first.PartnerId;
        sim.ResolveEvent(first.InvitationId!.Value,MuseumCollaborationPolicy.Decline);
        var old=Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        Assert.Equal(MuseumContactStatus.Declined,old.Status);
        sim.AdvanceTo(new DateOnly(2029,8,2));
        world=CoastsLoad(world);
        sim=new CampaignSimulator(world);
        Assert.Equal(old,Assert.Single(sim.MuseumExhibitionContactsOf(owner)));
        var working=sim.NextStoryEvening(owner)!;
        var story=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            working.Preview.Date,null);
        sim.AdvanceTo(story.EventDate);
        var programme=Assert.Single(sim.CollectiblesOf(owner).Where(p=>p.SourceEventId==story.Id));
        void Exhibit()
        {
            sim.OpenMuseumExhibition(owner,[programme.Id.Value]);
            var gallery=sim.MuseumExhibitionsOf(owner).Single(e=>e.ClosedOn==null);
            sim.AdvanceTo(world.CurrentDate.AddDays(MuseumCollaborationPolicy.MinimumExhibitionDays));
            sim.CloseMuseumExhibition(owner,gallery.Id);
        }
        Exhibit();
        Assert.Equal(old,Assert.Single(sim.MuseumExhibitionContactsOf(owner)));
        var offer=sim.PreviewInternationalProgram(owner,InternationalProgramKind.HostExchange,guest);
        Assert.Null(offer.UnavailableReason);
        var visit=sim.ArrangeInternationalProgram(owner,offer.Kind,guest);
        sim.ConfirmMatchdayPlan(owner,visit.FixtureId,MatchdayPlanCatalog.HomeBanner);
        world.SelectOrganization(guest);
        sim.ConfirmMatchdayPlan(guest,visit.FixtureId,MatchdayPlanCatalog.InternationalCoach);
        world.SelectOrganization(owner);
        sim.AdvanceTo(offer.Date);
        Assert.NotEmpty(sim.MatchdayPlanFor(guest,visit.FixtureId)!.Outcome!.Attendees);
        Exhibit();
        var next=sim.MuseumExhibitionContactsOf(owner).Last();
        Assert.Equal(visit.Id,next.ProgramId);
        Assert.Equal(MuseumContactStatus.AwaitingReply,next.Status);
        sim.AdvanceTo(next.ReplyDueOn);
        var letters=sim.MuseumExhibitionContactsOf(owner);
        Assert.Equal(2,letters.Count);
        Assert.Equal(old,letters[0]);
        Assert.Equal(MuseumContactStatus.Invited,letters[1].Status);
        Assert.Null(sim.PreviousExhibitionAnswer(owner,old.InvitationId!.Value));
        var answer=Assert.IsType<HistoricalEvent>(sim.PreviousExhibitionAnswer(owner,letters[1].InvitationId!.Value));
        Assert.Equal(old.InvitationId.Value.Value,answer.RelatedEntityIds.First());
        Assert.Null(sim.PreviousExhibitionAnswer(guest,letters[1].InvitationId!.Value));
        Assert.Null(sim.ExhibitionMailFor(InternationalExchangeCatalogue.TidegateRopeCrew,next.Id));
        Assert.Equal(sim.ExhibitionMailFor(owner,next.Id),sim.ExhibitionMailFor(guest,next.Id));
        foreach (var side in new[]{(owner,guest),(guest,owner)})
        {
            var timeline=sim.ViewIceberg(side.Item1,side.Item2).BelowSurface;
            Assert.Single(timeline.Where(t=>t.Record==answer.Id && t.WordingKey=="exhibition-declined"));
            Assert.Single(timeline.Where(t=>t.Record==next.Id && t.WordingKey=="exhibition-mail"));
        }
        SavePriorities(world,"return");
        var done=sim.PreviewMuseumEvening(letters[1].InvitationId!.Value,MuseumCollaborationPolicy.FundFromCash)!;
        Assert.Null(done.Block);
        Console.WriteLine($"LETTER {done.Date} sender={done.Sender} cost={done.Cost} cash={done.Balance} expected={done.Expected} history={world.History.Count}");
        sim.ConfirmMuseumEvening(done);
        sim.AdvanceTo(done.Date);
        var saved=new CampaignSimulator(CoastsLoad(world));
        Assert.Equal(sim.MuseumExhibitionContactsOf(owner),saved.MuseumExhibitionContactsOf(guest));
        var turn=saved.MuseumExhibitionContactsOf(guest).Last();
        Assert.Equal(MuseumContactStatus.Held,turn.Status);
        Assert.Equal(old,saved.MuseumExhibitionContactsOf(guest).First());
        Assert.Single(saved.ViewIceberg(guest,owner).BelowSurface.Where(t=>t.Record==turn.OutcomeHistoryId));
        Assert.NotNull(saved.ExhibitionMailFor(owner,turn.OutcomeHistoryId!.Value));
    }
}
