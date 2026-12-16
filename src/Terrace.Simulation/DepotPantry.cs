using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PantryQuote(DepotPantry Order, decimal Held, decimal Collection, bool CanCollect, bool CanOrder);

public sealed partial class CampaignSimulator
{
    public PantryQuote? PreviewPantry(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner) || _world.Pantry!=null || RegionalCrisisOf(owner) is not { } crisis ||
            crisis.OrganizerId!=owner || !DepotPantry.Window(crisis,_world.CurrentDate) ||
            GetOrganization(owner).ClubId!=DepotPlacement.Club) return null;
        var fund=_world.RestrictedFunds.FirstOrDefault(f=>f.HolderId==owner && f.IsOpen &&
            f.Source==FundSource.Fundraising && f.PurposeId==CommunityEventCatalog.FundingPurpose);
        var order=new DepotPantry(crisis.Id,owner,fund?.Id??default,_world.CurrentDate,
            PersonalCareer.NextPayDay(_world.CurrentDate),default,default);
        var held=fund?.Balance??0m;
        return new PantryQuote(order,held,FundraiserAmount(GetOrganization(owner)),
            held<DepotPantry.Cost && FundraiserUnavailableReason(owner,CommunityEventCatalog.FundingPurpose)==null,
            held>=DepotPantry.Cost);
    }

    public DepotPantry OrderPantry(DepotPantry offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (PreviewPantry(offer.Organizer) is not {CanOrder:true} quote || quote.Order!=offer)
            throw new InvalidOperationException("Recheck this week's depot delivery and restricted community balance.");
        var fund=_world.RestrictedFunds.Single(f=>f.Id==offer.Fund);
        var booking=offer with {Payment=_world.NextDeterministicGuid()};
        var evidence=AddRestrictedHistory(DepotPantry.Booked,booking.OrderText(),[booking.Organizer],
            booking.Sources(RegionalCrisisOf(booking.Organizer)!));
        booking=booking with {Order=evidence.Id};
        _world.Transactions.Add(new FinancialTransaction(booking.Payment,booking.Ordered,-DepotPantry.Cost,
            booking.Organizer.Value.ToString(),DepotPantry.Pantry,DepotPantry.Account));
        var spent=new FundMovement(booking.Ordered,FundMovementKind.PurposeSpend,DepotPantry.Cost,
            DepotPantry.Account,booking.Payment,evidence.Id);
        var updated=fund with {Movements=fund.Movements.Append(spent).ToArray()};
        ReplaceFund(fund,updated.Balance==0 ? updated with {ClosedOn=booking.Ordered} : updated);
        return _world.Pantry=booking;
    }

    private void DeliverPantry(DateOnly date)
    {
        if (_world.Pantry is not {Delivery:null} order || order.Monday!=date) return;
        var slip=AddRestrictedHistory(DepotPantry.Delivered,order.SlipText(),[order.Organizer],
            order.Organizer.Value,order.Crisis.Value,order.Order.Value,order.Payment);
        _world.Pantry=order with {Delivery=slip.Id};
    }
}
