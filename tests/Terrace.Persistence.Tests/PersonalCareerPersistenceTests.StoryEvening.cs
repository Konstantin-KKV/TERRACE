using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState MuseumReply()
    {
        var world=ExhibitionExchangeTests.ClosedShow();
        var sim=new CampaignSimulator(world);
        sim.AdvanceTo(Assert.Single(sim.MuseumExhibitionContactsOf(world.SelectedOrganizationId!.Value)).ReplyDueOn);
        return CoastsLoad(world);
    }

    [Fact]
    public void StoryEvening_only_the_invited_council_can_decline_its_mail()
    {
        var w=MuseumReply();
        var owner=w.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(w);
        var letter=Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        var request=letter.InvitationId!.Value;
        SavePriorities(w,"letter");
        w.SelectOrganization(letter.PartnerId);
        var before=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.ResolveEvent(request,MuseumCollaborationPolicy.Decline));
        Assert.NotNull(sim.ChoiceUnavailableReason(request,MuseumCollaborationPolicy.Decline));
        Assert.Equal(before,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Equal(MuseumContactStatus.Declined,Assert.Single(sim.MuseumExhibitionContactsOf(owner)).Status);
        Assert.Equal(sim.MuseumExhibitionContactsOf(owner),new CampaignSimulator(CoastsLoad(w)).MuseumExhibitionContactsOf(letter.PartnerId));
    }

    [Fact]
    public void StoryEvening_partner_receives_the_answer_without_the_private_cash_source()
    {
        var w=MuseumReply();
        var owner=w.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(w);
        var letter=Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        var request=letter.InvitationId!.Value;
        sim.ResolveEvent(request,MuseumCollaborationPolicy.FundFromCash);
        var record=w.History.Single(h=>h.Type=="EventResolved" && h.RelatedEntityIds.First()==request.Value);
        Assert.Contains("ordinary cash",sim.HistoryTextFor(record.Id,owner));
        var observer=sim.HistoryTextFor(record.Id,letter.PartnerId);
        Assert.NotNull(observer);
        Assert.DoesNotContain("cash",observer);
        Assert.DoesNotContain("units",observer);
        Assert.Null(sim.HistoryTextFor(record.Id,InternationalExchangeCatalogue.TidegateRopeCrew));
        Assert.Equal(observer,new CampaignSimulator(CoastsLoad(w)).HistoryTextFor(record.Id,letter.PartnerId));
    }

    [Fact]
    public void StoryEvening_a_small_fund_is_never_topped_up_from_cash()
    {
        var w=MuseumReply();
        var sim=new CampaignSimulator(w);
        var owner=w.SelectedOrganizationId!.Value;
        var request=Assert.Single(sim.MuseumExhibitionContactsOf(owner)).InvitationId!.Value;
        var gift=sim.HoldFundraiser(owner,CommunityEventCatalog.FundingPurpose);
        var terms=Assert.IsType<MuseumEveningQuote>(sim.PreviewMuseumEvening(request,MuseumCollaborationPolicy.FundFromCommunityFund));
        Assert.NotNull(terms.Block);
        Assert.Equal((30m,5m),(terms.Balance,terms.Cost-terms.Balance));
        var state=(w.IdentifierSequence,w.History.Count,w.Transactions.Count,w.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMuseumEvening(terms));
        Assert.Equal(state,(w.IdentifierSequence,w.History.Count,w.Transactions.Count,w.Organizations[owner].Cash));
        SavePriorities(w,"short");
        sim.ResolveEvent(request,MuseumCollaborationPolicy.Decline);
        var copy=CoastsLoad(w);
        Assert.Equal(gift.Balance,copy.RestrictedFunds.Single(f=>f.Id==gift.Id).Balance);
        Assert.Equal(state.Item4,copy.Organizations[owner].Cash);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StoryEvening_quote_binds_date_source_attendance_and_one_debit(bool earmarked)
    {
        var w=MuseumReply();
        var owner=w.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(w);
        var letter=Assert.Single(sim.MuseumExhibitionContactsOf(owner));
        var request=letter.InvitationId!.Value;
        Assert.Null(sim.PreviewMuseumEvening(request,MuseumCollaborationPolicy.Decline));
        Assert.Null(sim.PreviewMuseumEvening(request,MuseumCollaborationPolicy.FundFromCommunityFund));
        if (earmarked)
        {
            sim.RecruitMember(owner,sim.RecruitmentProspects(owner).First().Id);
            sim.HoldFundraiser(owner,CommunityEventCatalog.FundingPurpose);
            SavePriorities(w,"funded");
        }
        var pay=earmarked ? MuseumCollaborationPolicy.FundFromCommunityFund : MuseumCollaborationPolicy.FundFromCash;
        var cash=w.Organizations[owner].Cash;
        var partner=w.Organizations[letter.PartnerId].Cash;
        var start=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        var quote=Assert.IsType<MuseumEveningQuote>(sim.PreviewMuseumEvening(request,pay));
        Assert.Equal(earmarked,quote.Fund.HasValue);
        Assert.Null(quote.Block);
        Assert.Equal(letter.ContactId,quote.Sender);
        Assert.Equal(35m,quote.Cost);
        Assert.Equal(new DateOnly(2026,8,1),quote.Date);
        Assert.Equal(2,quote.Required);
        Assert.Equal(quote,new CampaignSimulator(CoastsLoad(w)).PreviewMuseumEvening(request,pay));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMuseumEvening(quote with {Cost=0}));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMuseumEvening(quote with {Expected=quote.Expected+1}));
        Assert.Equal(start,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
        var previous=CoastsLoad(w);
        var later=new CampaignSimulator(previous);
        later.AdvanceTo(previous.CurrentDate.AddDays(1));
        var after=previous.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>later.ConfirmMuseumEvening(quote));
        Assert.Equal(after,previous.Transactions.Count);
        Assert.Equal(MuseumContactStatus.Invited,Assert.Single(later.MuseumExhibitionContactsOf(owner)).Status);
        sim.ConfirmMuseumEvening(quote);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMuseumEvening(quote));
        Assert.Null(sim.PreviewMuseumEvening(request,pay));
        var scheduled=Assert.Single(w.CommunityEvents.Where(e=>e.Outcome==null && e.OrganizationId==owner));
        Assert.Equal((quote.Date,quote.Fund,quote.Cost,quote.Required),
            (scheduled.EventDate,scheduled.FundId,scheduled.Cost,scheduled.RequiredParticipants));
        Assert.Equal(partner,w.Organizations[letter.PartnerId].Cash);
        Assert.Equal(cash-(earmarked?0m:35m),w.Organizations[owner].Cash);
        if(earmarked) Assert.Equal(quote.Balance-35m,w.RestrictedFunds.Single(f=>f.Id==quote.Fund).Balance);
        var payment=Assert.Single(w.Transactions.Skip(start.Item3));
        Assert.Equal((scheduled.TransactionId,-35m),(payment.Id,payment.Amount));
        Assert.Null(sim.HistoryTextFor(scheduled.SchedulingHistoryId,letter.PartnerId));
        var shared=w.History.Single(h=>h.Type=="EventResolved" && h.RelatedEntityIds.First()==request.Value);
        Assert.Contains(MuseumCollaborationPolicy.Acceptance,sim.HistoryTextFor(shared.Id,letter.PartnerId));
        sim.AdvanceTo(scheduled.EventDate);
        var copy=CoastsLoad(w);
        var again=new CampaignSimulator(copy);
        var receipt=Assert.Single(again.MuseumExhibitionContactsOf(owner));
        Assert.Equal(receipt,Assert.Single(again.MuseumExhibitionContactsOf(letter.PartnerId)));
        Assert.Equal(MuseumContactStatus.Held,receipt.Status);
        Assert.Contains(copy.Collectibles,c=>c.SourceEventId==scheduled.Id && c.OwnerId==owner);
    }
}
