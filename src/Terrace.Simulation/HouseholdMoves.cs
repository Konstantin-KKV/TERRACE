using Terrace.Core;

namespace Terrace.Simulation;

public enum MovingBlock { Changed, Office, Time, Funds }

public sealed partial class CampaignSimulator
{
    public HouseholdMove? PreviewHouseholdMove()
    {
        var career=ActiveCareer();
        return HouseholdMove.Offer(_world,career,_world.CurrentDate,career.Moves?.LastOrDefault(),_=>true);
    }

    public MovingBlock? MoveUnavailable(HouseholdMove offer)
    {
        var career=ActiveCareer();
        if (PreviewHouseholdMove()!=offer || LocalityOf(GetCharacter(career.CharacterId))!=_world.Cities[offer.From].Name)
            return MovingBlock.Changed;
        if (_world.Organizations.Values.Any(o=>o.LeaderId==career.CharacterId && LocalityOf(o)==_world.Cities[offer.From].Name
            && !_world.IsDissolved(o.Id))) return MovingBlock.Office;
        if (PersonalFreeHours(offer.On)<HouseholdMove.Hours) return MovingBlock.Time;
        if (_world.PersonalBalance(career.CharacterId)<offer.Price) return MovingBlock.Funds;
        return null;
    }

    public HouseholdMove MoveHousehold(HouseholdMove offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var career=ActiveCareer();
        if (MoveUnavailable(offer) is { } issue)
            throw new InvalidOperationException($"Review the residence offer ({issue}).");
        var fan=GetCharacter(career.CharacterId);
        var paid=offer with { Payment=PersonalPayment(fan.Id,-offer.Price,HouseholdMove.Fee) };
        var receipt=AddPersonalHistory(HouseholdMove.Evidence,paid.Caption(),paid.References(fan.Id));
        var moved=paid with { Record=receipt.Id };
        (career.Moves??=[]).Add(moved);
        _world.Characters[fan.Id]=fan with { Locality=_world.Cities[moved.To].Name };
        return moved;
    }
}
