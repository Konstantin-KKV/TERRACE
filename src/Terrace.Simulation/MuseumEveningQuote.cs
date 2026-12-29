using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>One invited council's current booking terms. A view, never a reservation.</summary>
public sealed record MuseumEveningQuote(TriggeredEventId Invitation,string Choice, OrganizationId Owner,
    OrganizationId Partner,CharacterId Sender,DateOnly LetterOn,DateOnly Date,string Venue,
    decimal Cost,int Required,int Expected,RestrictedFundId? Fund,decimal Balance,string? Block);

public sealed partial class CampaignSimulator
{
    public MuseumEveningQuote? PreviewMuseumEvening(TriggeredEventId id,string choiceId)
    {
        if (choiceId is not (MuseumCollaborationPolicy.FundFromCash or MuseumCollaborationPolicy.FundFromCommunityFund))
            return null;
        if (_world.TriggeredEvents.FirstOrDefault(e=>e.Id==id) is not {ResolvedOn:null} request ||
            request.DefinitionId!=MuseumCollaborationPolicy.Invitation || !IsPlayerControlled(request.OrganizationId) ||
            request.CounterpartOrganizationId is not {} partner ||
            !_world.EventDefinitions.TryGetValue(request.DefinitionId,out var definition) ||
            definition.Choices.FirstOrDefault(c=>c.Id==choiceId) is not {} choice)
            return null;
        var plan=PlanMuseumEvening(request,choice);
        if (plan.Preview is not {} evening || plan.Payment is not {} payment) return null;
        var letter=MuseumExhibitionContactsOf(request.OrganizationId).SingleOrDefault(l=>l.InvitationId==id);
        if (letter==null || letter.PartnerId!=partner || letter.OwnerId!=request.OrganizationId) return null;
        var balance=payment.FundId is {} fund ? _world.RestrictedFunds.Single(f=>f.Id==fund).Balance
            : GetOrganization(request.OrganizationId).Cash;
        return new(id,choiceId,request.OrganizationId,partner,letter.ContactId,letter.On,
            evening.Date,evening.Venue,evening.Cost,evening.Required,evening.ExpectedParticipants,
            payment.FundId,balance,plan.Reason);
    }

    public void ConfirmMuseumEvening(MuseumEveningQuote shown)
    {
        if (shown==null || shown.Block!=null || PreviewMuseumEvening(shown.Invitation,shown.Choice)!=shown)
            throw new InvalidOperationException("Recheck the invitation, date and source of payment.");
        ResolveEvent(shown.Invitation,shown.Choice);
    }
}
