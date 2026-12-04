using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string PremisesCopy(string english, string russian) => _russian ? russian : english;

    private void BuildPremisesDecision(VBoxContainer place, Organization organization)
    {
        var offer = _simulator.PreviewHeadquarters(organization.Id);
        var rented = offer.Premises == HeadquartersPremisesKind.RentedRoom;
        Rule(place, TerracePresentation.Rule, 1);
        SpreadLabel(place, rented ? PremisesCopy("Rented room", "Арендованная комната")
            : PremisesCopy("Informal meeting place", "Неформальное место встреч"), 21, TerracePresentation.Text).Name = "hq-premises-state";
        var terms = rented
            ? PremisesCopy($"Rent {Money(offer.WeeklyRent)} per week. Next payment {MatchDate(offer.NextRentDueOn ?? _world.CurrentDate)}.",
                $"Аренда {Money(offer.WeeklyRent)} в неделю. Следующий платёж {MatchDate(offer.NextRentDueOn ?? _world.CurrentDate)}.")
            : PremisesCopy($"Deposit {Money(offer.Deposit)}. Rent {Money(offer.WeeklyRent)} per week. After the first payment: {Money(offer.CashAfterRenting)}.",
                $"Залог {Money(offer.Deposit)}. Аренда {Money(offer.WeeklyRent)} в неделю. После первого платежа: {Money(offer.CashAfterRenting)}.");
        SpreadLabel(place, terms, 18, TerracePresentation.QuietText);
        var capacity = rented ? offer.IndoorCapacity : offer.IndoorCapacityWithRoom;
        SpreadLabel(place, PremisesCopy($"The rented room holds {capacity} people and adds three recorded stories to a completed story evening.",
            $"Арендованная комната вмещает {capacity} человек. Удачный вечер историй добавит ещё три записи."), 18, TerracePresentation.QuietText);
        var actions = new HFlowContainer { Theme = _campaignFrame };
        place.AddChild(actions);
        if (!rented)
        {
            var rent = AddButton(actions, PremisesCopy($"Rent room for {Money(offer.CostToRent)}", $"Снять комнату за {Money(offer.CostToRent)}"),
                () => RunCultureAction(() =>
                {
                    _simulator.RentHeadquartersRoom(organization.Id);
                    return PremisesCopy("Room rented. The deposit and first week were paid.", "Комната арендована. Залог и первая неделя оплачены.");
                }));
            rent.Name = "hq-rent-room";
            SetAvailability(rent, LocalizedPremisesBlock(offer.RentUnavailableReason, offer.NextDecisionFrom,
                PremisesCopy("There is insufficient cash for the deposit and first week.", "В кассе не хватает денег на залог и первую неделю.")));
            return;
        }

        var leave = AddButton(actions, PremisesCopy($"Give up room and recover {Money(offer.DepositRefund)}",
            $"Сдать комнату и вернуть {Money(offer.DepositRefund)}"), () => RunCultureAction(() =>
        {
            var result = _simulator.ReturnToInformalPremises(organization.Id);
            return result.Decision.Kind == HeadquartersDecisionKind.ReturnToInformal
                ? PremisesCopy("The deposit went back to the group.", "Залог возвращён в кассу группы.")
                : PremisesCopy("The group lost the room and the deposit.", "Группа потеряла комнату и залог.");
        }));
        leave.Name = "hq-leave-room";
        SetAvailability(leave, LocalizedPremisesBlock(offer.ReturnUnavailableReason, offer.NextDecisionFrom, null));
    }

    private string LocalizedPremisesBlock(string reason, System.DateOnly? nextDecision, string cashReason)
    {
        if (reason is null || !_russian) return reason;
        if (nextDecision is { } next && next > _world.CurrentDate)
            return $"Место встреч можно сменить с {MatchDate(next)}.";
        return cashReason ?? reason;
    }
}
