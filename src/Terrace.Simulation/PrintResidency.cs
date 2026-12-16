using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public PrintResidency? PrintStayOffer(OrganizationId host)
    {
        var day=_world.CurrentDate;
        if (_world.PrintStay!=null || _world.CoastAgreements.Count==0 || !IsPlayerControlled(host) ||
            _world.Career?.CharacterId==PrintResidency.Guest || _world.IsDissolved(host) ||
            !_world.Characters.TryGetValue(PrintResidency.Guest,out var guest) ||
            guest.Locality!=null || guest.SteppedBackOn<=day ||
            !_world.Organizations.TryGetValue(PrintResidency.Assembly,out var partner) ||
            partner.LeaderId==guest.Id || _world.IsDissolved(partner.Id) ||
            !MatchdayRoster(partner).Contains(guest.Id)) return null;
        var p=_world.InternationalPrograms.LastOrDefault(x=>PrintResidency.Route(_world,host,day,x));
        if (p==null || !MatchdayRoster(GetOrganization(host)).Any(p.Outcome!.Participants.Contains)) return null;
        return new(host,p.Id,p.Outcome.HistoryId,_world.CoastOn(day)!.Record,day,default,default);
    }

    public PrintResidency HostPrintGuest(PrintResidency offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var group=GetOrganization(offer.Host);
        if (offer!=PrintStayOffer(group.Id) || group.Cash<PrintResidency.Cost)
            throw new InvalidOperationException("Recheck the crossing, host, guest, housing cost and current agreement.");
        var guest=GetCharacter(PrintResidency.Guest);
        var agreed=offer with {Charge=_world.NextDeterministicGuid()};
        _world.Transactions.Add(new FinancialTransaction(agreed.Charge,agreed.Arrival,-PrintResidency.Cost,
            group.Id.Value.ToString(),"Print cooperative",PrintResidency.Account));
        _world.Organizations[group.Id]=group with {Cash=group.Cash-PrintResidency.Cost};
        var paper=AddHistory(agreed.Arrival,PrintResidency.Began,agreed.Caption(),agreed.References());
        _world.Characters[guest.Id]=guest with {Locality=_world.Cities[DepotPlacement.Destination].Name};
        return _world.PrintStay=agreed with {Opening=paper.Id};
    }

    private void ReviewPrintGuest(DateOnly on)
    {
        if (_world.PrintStay is not {Decision:null} stay || stay.ReviewOn()!=on) return;
        var choice=stay with {Settled=stay.Work(_world).Length==2};
        var h=AddHistory(on,choice.Settled ? PrintResidency.Stayed : PrintResidency.Left,
            choice.OutcomeText(),choice.OutcomeLinks(_world));
        _world.PrintStay=choice with {Decision=h.Id};
        if (!choice.Settled)
        {
            var person=GetCharacter(PrintResidency.Guest);
            _world.Characters[person.Id]=person with {Locality=null};
        }
    }

    // Uses the standard community calendar, event price, actual venue capacity and receipts.
    public CommunityEventPreview? NextSharedEvening(OrganizationId host)
    {
        if (_world.PrintStay is not { } stay || stay.Host!=host || !IsPlayerControlled(host) ||
            stay.Decision!=null && !stay.Settled) return null;
        for (int d=2;d<=CommunityEventCatalog.MaximumPlanningDays && _world.CurrentDate.DayNumber<=DateOnly.MaxValue.DayNumber-d;d++)
        {
            var on=_world.CurrentDate.AddDays(d);
            if (CommunityCalendarReason(GetOrganization(host),CommunityEventKind.Culture,on,2)!=null) continue;
            var (people,_)=CommunityVenueRoster(GetOrganization(host),CommunityEventKind.Culture,on,
                CommunityEventScale.Local,_world.CurrentDate,out _);
            if (people.Contains(PrintResidency.Guest) || _world.PrintLessons.LastOrDefault() is { } lesson &&
                people.Contains(lesson.Pupil) && !GetOrganization(host).Members.ContainsKey(lesson.Pupil))
                return PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,on);
        }
        return null;
    }
}
