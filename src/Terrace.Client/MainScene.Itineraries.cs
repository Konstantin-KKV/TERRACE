using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string RouteLine(PersonalItinerary trip)
    {
        var home = AtlasCityLabel(trip.Home.Name);
        var stop = AtlasCityLabel(trip.Stop.Name);
        var end = AtlasCityLabel(trip.End.Name);
        return $"{home} → {stop} → {end} → {home}";
    }

    private string ThroughDates(PersonalItinerary route) =>
        $"{OverviewDate(route.First.Date)} · {CareerUi("hours-short", route.FirstHours)}   /   "
        + $"{OverviewDate(route.Last.Date)} · {CareerUi("hours-short", route.LastHours)}";

    private void ItineraryReceipt(VBoxContainer ticket, PersonalCareer career, PersonalItinerary path)
    {
        var paid = career.Trips.Where(t => t.FixtureId == path.First.Id || t.FixtureId == path.Last.Id).Sum(t => t.Cost);
        BoldLabel(ticket, RouteLine(path), 20, Ink).Name = "itinerary-receipt";
        var last=career.Trips.Single(t=>t.FixtureId==path.Last.Id);
        if(last.Morning is {} moved)
        {
            OverviewLabel(ticket,BiographyText($"Tickets and lodging · {Money(paid+moved.Lodging)} · nights away {path.Nights+1}",
                $"Билеты и проживание · {Money(paid+moved.Lodging)} · ночей в пути {path.Nights+1}"),18,Burgundy);
            OverviewLabel(ticket,MorningTerms(moved),18,Ink).Name="return-morning-paid";
            return;
        }
        OverviewLabel(ticket, ThroughDates(path), 18, Ink);
        OverviewLabel(ticket, BiographyText($"Paid for both matches · {Money(paid)} · nights away {path.Nights}",
            $"За оба матча оплачено {Money(paid)} · ночей в пути {path.Nights}"), 18, Burgundy);
        if(_simulator.PreviewMorningReturn(path.Last.Id) is not {} choice) return;
        var night=Money(choice.Night);
        var day=OverviewDate(choice.TravelOn);
        var notice=choice.Block switch
        {
            ReturnChangeBlock.Committed=>BiographyText("The next day is already committed.","Следующий день занят."),
            ReturnChangeBlock.MatchHours=>BiographyText("Still short of time for this match.","На сам матч времени всё равно не хватит."),
            ReturnChangeBlock.ReturnHours=>BiographyText($"On {day} you need {-choice.AtHome} more h for the return.",
                $"На обратную дорогу {day} не хватает {-choice.AtHome} ч."),
            ReturnChangeBlock.Funds=>BiographyText("Not enough personal funds for the room.","Личных средств на ночлег не хватает."),
            _=>null
        };
        var detail=notice ?? BiographyText($"Free after the change · matchday {choice.AtGame} h · next day {choice.AtHome} h",
            $"Свободно после переноса · в день матча {choice.AtGame} ч · на следующий день {choice.AtHome} ч");
        OverviewLabel(ticket,detail,17,notice==null?Ink:Burgundy).Name="return-morning-hours";
        OverviewLabel(ticket,BiographyText($"Return on {day} · {choice.Moved} h. The extra night is non-refundable.",
            $"Обратно {day} · {choice.Moved} ч. Дополнительная ночь без возврата."),17,Ink);
        var action=RoomLink(ticket,BiographyText($"Move the return · pay {night} for one night",
            $"Перенести обратную дорогу · оплатить ночь за {night}"),()=>RunCareerAction(()=>
        {
            var order=_simulator.MoveReturnToMorning(choice);
            _personalFixture=path.Last.Id;
            return MorningTerms(order);
        },"post-"+path.Last.Id.Value));
        action.Name="return-morning";
        SetAvailability(action,notice);
    }

    private string MorningTerms(MorningReturn change)=>BiographyText(
        $"Home on {OverviewDate(change.TravelOn)} · {change.Moved} h · room paid {Money(change.Lodging)}",
        $"Обратно {OverviewDate(change.TravelOn)} · {change.Moved} ч · за ночь оплачено {Money(change.Lodging)}");

    private void ItineraryOptions(VBoxContainer ticket, Fixture first,
        decimal funds, HouseholdForecast budget)
    {
        foreach (var offer in _simulator.ItineraryConnections(first.Id))
        {
            var route = offer.Journey;
            var next = route.Last;
            Rule(ticket, RuleInk, 1);
            CareerKicker(ticket, BiographyText("TWO MATCHES BY RAIL", "ДВА МАТЧА НА ПОЕЗДЕ"), Burgundy);
            var heading = BoldLabel(ticket, RouteLine(route), 20, Ink);
            heading.Name = $"itinerary-terms-{next.Id.Value}";
            heading.FocusMode = Control.FocusModeEnum.All;
            heading.AccessibilityName = heading.Text + " · " + ThroughDates(route);
            OverviewLabel(ticket, ThroughDates(route) + " · " + FixtureLabel(next), 17, Ink);
            if (_simulator.GuestTickets(first.Id) is { } left && _simulator.GuestTickets(next.Id) is { } right)
                OverviewLabel(ticket, BiographyText($"Guest tickets open · {left.Remaining}/{left.Capacity} and {right.Remaining}/{right.Capacity}",
                    $"Гостевые билеты в продаже · {left.Remaining}/{left.Capacity} и {right.Remaining}/{right.Capacity}"),
                    17, Ink).Name = $"itinerary-open-{next.Id.Value}";
            var nights = route.Nights;
            var rooms = Money(offer.Stay);
            var fares = Money(offer.Total - offer.Stay);
            OverviewLabel(ticket, BiographyText(
                $"Rail and entry {fares} · {route.Kilometres} km · lodging {rooms} for {nights} nights. Local activities unavailable between matches.",
                $"Проезд и вход {fares} · {route.Kilometres} км · ночлег {rooms} за {nights} н. Между матчами дела дома недоступны."), 17, Ink);
            var date = OverviewDate(offer.ConflictDay ?? route.Deadline);
            var blocked = offer.Block switch
            {
                ItineraryBlock.SoldOut => BiographyText($"Sold out on {date}", $"На {date} билетов нет"),
                ItineraryBlock.Access => BiographyText($"No admission on {date}", $"Нет допуска на {date}"),
                ItineraryBlock.Deadline => BiographyText($"Booking closed on {date}", $"Бронь закрылась {date}"),
                ItineraryBlock.Committed => BiographyText($"Already committed on {date}", $"На {date} уже есть планы"),
                ItineraryBlock.Home => BiographyText($"Home or study commitment on {date}", $"На {date} запланированы дела дома или учёба"),
                ItineraryBlock.Health => BiographyText("Rest first · requires 52 health", "Сначала отдохните · нужно 52 здоровья"),
                ItineraryBlock.Funds => CareerUi("trade-funds-short", Money(funds), Money(offer.Total - funds)),
                ItineraryBlock.Hours => OverviewDate(offer.ConflictDay.Value) + " · " + BiographyText("Too few free hours", "Не хватает времени"),
                null => null,
                _ => BiographyText("Unavailable dates", "Даты недоступны")
            };
            OverviewLabel(ticket, BiographyText($"Book by {OverviewDate(route.Deadline)} · return both before leaving",
                $"Бронь до {OverviewDate(route.Deadline)} · до выезда возврат только вместе"), 17, MutedInk);
            OverviewLabel(ticket, BiographyText("Miss the first departure and only 25% of the second fare returns. Once away, returning the second ticket pays 10%.",
                "Пропуск отправления вернёт лишь 25% цены второго билета. После выезда за второй билет вернётся 10%."), 17, MutedInk);
            var balance = blocked ?? CareerUi("trade-funds", Money(funds), Money(funds - offer.Total));
            OverviewLabel(ticket, balance, 18, blocked == null ? Ink : Burgundy);
            if (blocked == null && budget != null && budget.Remaining < offer.Total)
            {
                var gap = Money(budget.Shortfall + offer.Total - budget.Remaining);
                OverviewLabel(ticket, BiographyText($"Household shortfall on {OverviewDate(budget.Due)} · {gap}",
                    $"На хозяйство {OverviewDate(budget.Due)} не хватит {gap} ед."), 17, Burgundy);
            }
            var key = $"itinerary-{next.Id.Value}";
            var button = AddButton(ticket, BiographyText($"Pay {Money(offer.Total)} for both matches",
                $"Оплатить оба матча за {Money(offer.Total)}"), () => RunCareerAction(() =>
            {
                _simulator.BookItinerary(first.Id, next.Id);
                _personalFixture = first.Id;
                return RouteLine(route);
            }, key));
            button.Name = key;
            button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            PrimaryStyle(button);
            SetAvailability(button, blocked);
        }
    }

    private (DateOnly Day, Guid Credit, decimal Amount) ReturnedFare(PersonalTrip ticket)
    {
        var record = _world.History.First(e => e.Id == ticket.OutcomeId);
        var credit = _world.Transactions.First(t => t.Id == record.RelatedEntityIds.Last());
        return (record.Date, credit.Id, credit.Amount);
    }

    private void ReturnedTicket(VBoxContainer decision, PersonalTrip ticket)
    {
        var refund = ReturnedFare(ticket);
        CareerKicker(decision, TripResultText(ticket.Result.Value), Burgundy);
        var route = _simulator.BookedItinerary(ticket.FixtureId);
        if (route != null && refund.Day < route.First.Date)
        {
            var legs = _world.Career.Trips.Where(t => t.FixtureId == route.First.Id || t.FixtureId == route.Last.Id).ToList();
            var total = legs.Sum(t => ReturnedFare(t).Amount);
            var held = Money(legs.Sum(t => t.Cost) - total);
            OverviewLabel(decision, BiographyText(
                $"Both tickets · returned {Money(total)} · retained {held}",
                $"Оба билета · вернулось {Money(total)} · удержано {held}"), 19, Ink).Name = "ticket-returned";
            OverviewLabel(decision, BiographyText(
                $"{OverviewDate(refund.Day)} · this ticket accounted for {Money(refund.Amount)} of the refund",
                $"{OverviewDate(refund.Day)} · из них за этот билет {Money(refund.Amount)}"), 17, MutedInk);
        }
        else
        {
            var loss = Money(ticket.Venue==MatchdayVenue.Home ? 0m : ticket.Cost - refund.Amount);
            OverviewLabel(decision, BiographyText(
                $"{OverviewDate(refund.Day)} · returned {Money(refund.Amount)} · retained {loss}",
                $"{OverviewDate(refund.Day)} · возвращено {Money(refund.Amount)} · удержано {loss}"), 19, Ink).Name = "ticket-returned";
            if(ticket.Morning is {} move)
                OverviewLabel(decision,MorningTerms(move),17,Ink).Name="return-morning-paid";
            if (route != null && ticket.Result == PersonalTripResult.Cancelled)
                OverviewLabel(decision, BiographyText($"Lodging and return still booked · {PersonalRefund.ReturnHours(ticket)}h on the last day",
                    $"Ночлег и обратная дорога сохранены · в последний день занято {PersonalRefund.ReturnHours(ticket)} ч"), 17, MutedInk);
        }
        OverviewLabel(decision, BiographyText("This match cannot be rebooked.", "Повторная бронь на этот матч закрыта."), 17, Burgundy);
    }

    private void TicketReturnControl(VBoxContainer paper, FixtureId id, string prefix = "ticket-return")
    {
        if (_simulator.PreviewTicketReturn(id) is not { } quote) return;
        if(quote.Tickets[0].Home is { } change)
        {
            var day=change.Effective.ToString("dd.MM.yyyy");
            var terms=quote.Tickets[0].Ticket.Cost==0 ?
                BiographyText("Only this date will be removed. Other season places stay paid.",
                    "Возврат за одну игру. Остальные места по абонементу сохранятся.") :
                BiographyText("Full refund for this game.","Полный возврат за эту игру.");
            var last = OverviewDate(quote.Departure.AddDays(-1));
            var notice = OverviewLabel(paper, BiographyText(
                $"Fan ID required from {day}. Register privately or through your group. Return the ticket by {last}. ",
                $"С {day} нужен Fan ID. Оформите его лично или через группу. Сдать билет можно до {last} включительно. ") + terms, 18, Burgundy);
            notice.Name = "home-access-changed";
            notice.FocusMode = Control.FocusModeEnum.All;
            notice.AccessibilityName = notice.Text;
        }
        var scope = quote.OnRoad ? BiographyText("Return second admission · lodging and return travel stay booked",
                "Сдать второй билет на матч · ночлег и обратная дорога останутся")
            : quote.Tickets.Count > 1 ? BiographyText("Return both tickets", "Сдать оба билета")
            : BiographyText("Return ticket", "Сдать билет");
        var amount = Money(quote.Refund);
        OverviewLabel(paper, BiographyText($"Refund {amount} · retained {Money(quote.Loss)} · no rebooking",
            $"Вернётся {amount} · удержание {Money(quote.Loss)} · без повторной брони"), 17, Burgundy).Name = prefix + "-terms";
        var confirm = new HFlowContainer { Visible = false };
        Button start = null;
        start = AddButton(paper, scope, () =>
        {
            start.Visible = false;
            confirm.Visible = true;
            ((Button)confirm.GetChild(0)).GrabFocus();
        });
        start.Name = prefix;
        paper.AddChild(confirm);
        var yes = AddButton(confirm, BiographyText($"Confirm refund · {amount}", $"Подтвердить возврат · {amount}"), () =>
            RunCareerAction(() =>
            {
                _simulator.ReturnPersonalTicket(id, quote);
                if (prefix == "ticket-return") _personalFixture = id;
                return BiographyText($"Returned {amount}", $"Возвращено {amount}");
            }, $"post-{id.Value}"));
        yes.Name = prefix + "-confirm";
        var no = AddButton(confirm, BiographyText("Keep booking", "Оставить бронь"), () =>
        {
            confirm.Visible = false;
            start.Visible = true;
            start.GrabFocus();
        });
        no.Name = prefix + "-keep";
    }
}
