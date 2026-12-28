using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Opening material stays separate from the history created since the start.
/// A local example identifies its own group even if read from another club.</summary>
public sealed record StandReading(CircuitRegister Register,FootballUnion Association,
    OrganizationId? Example,OralSubject? Table,PrintContext? Reference,EditorialContext? Editorial,
    IReadOnlyList<string> Languages,CommunityEvent? Origin,CommunityEvent? Last,int Meetings);
public sealed record EveningDraft(OrganizationId Owner,CommunityEventScale Scale,CommunityEventPreview Preview,CommunityFundingOption Funding);

public sealed partial class CampaignSimulator
{
    public StandReading? ReadStand(OrganizationId id)
    {
        if(!_world.Organizations.TryGetValue(id,out var owner) || _world.RegisterFor(owner.ClubId) is not {} register ||
            register.AssociationOn(owner.ClubId,register.Epoch) is not {} union) return null;
        var local=_world.Clubs[owner.ClubId].City;
        OrganizationId? example=null;
        OralSubject? table=null;
        EditorialContext? book=null;
        // Prefer this club, then another group in the same city, then a clearly named example.
        foreach(var group in _world.Organizations.Values.Where(g=>_world.RegisterFor(g.ClubId)==register)
            .OrderBy(g=>g.Id==id ? 0 : g.ClubId==owner.ClubId ? 1 : _world.Clubs[g.ClubId].City==local ? 2 : 3)
            .ThenBy(g=>g.Id.Value))
        {
            table=NeighbourhoodVoices.Subject(_world,group.Id);
            book=EditorialRegister.Context(_world,group.Id);
            if(table==null && book==null) continue;
            example=group.Id;
            break;
        }
        var context=example is {} source ? NeighbourhoodVoices.Context(_world,source) : null;
        var controlled=IsPlayerControlled(id);
        var evenings=_world.CommunityEvents.Where(e=>controlled && e.OrganizationId==id && e.Kind==CommunityEventKind.Culture &&
            e.Outcome?.Result==CommunityEventResult.Completed && e.EventDate<=_world.CurrentDate).ToList();
        return new(register,union,example,table,context,book,
            book?.Languages ?? NeighbourhoodVoices.OfferedTerms(register.Key,true),
            evenings.FirstOrDefault(e=>e.Outcome!.TraditionHistoryId!=null),evenings.MaxBy(e=>e.EventDate),evenings.Count);
    }

    /// <summary>Find a payable evening with enough readers. No money changes hands here.</summary>
    public EveningDraft? NextStoryEvening(OrganizationId id,CommunityEventScale scale=CommunityEventScale.Local)
    {
        if(!Enum.IsDefined(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
        if(!IsPlayerControlled(id) ||
            _world.CommunityEvents.Any(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture && e.Outcome==null))
            return null;
        var template=CommunityEventCatalog.Find(CommunityEventKind.Culture);
        var lead=CommunityLeadDays(id,template.Kind,scale);
        var horizon=Math.Min(CommunityEventCatalog.MaximumPlanningDays,DateOnly.MaxValue.DayNumber-_world.CurrentDate.DayNumber);
        for(int days=lead;days<=horizon;days++)
        {
            var day=_world.CurrentDate.AddDays(days);
            if(CommunityCalendarReason(GetOrganization(id),template.Kind,day,lead)!=null) continue;
            var quote=PreviewCommunityEvent(id,template.Kind,scale,day);
            if(quote.ExpectedParticipants>=quote.Required &&
                quote.Funding.FirstOrDefault(f=>f.UnavailableReason==null) is {} source)
                return new(id,scale,quote,source);
        }
        return null;
    }
}
