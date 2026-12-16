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
        OverviewLabel(ticket, ThroughDates(path), 18, Ink);
        OverviewLabel(ticket, BiographyText($"Paid for both matches · {Money(paid)} · nights away {path.Nights}",
            $"За оба матча оплачено {Money(paid)} · ночей в пути {path.Nights}"), 18, Burgundy);
    }

    private void ItineraryOptions(VBoxContainer ticket, Fixture first, System.Collections.Generic.IReadOnlyList<Fixture> matches,
        decimal funds, HouseholdForecast budget)
    {
        foreach (var next in matches.Where(m => m.Date > first.Date
                     && m.Date.DayNumber - first.Date.DayNumber <= PersonalItinerary.MaximumNights && m.AwayClubId == first.AwayClubId))
        {
            if (_simulator.PreviewItinerary(first.Id, next.Id) is not { } offer) continue;
            var route = offer.Journey;
            Rule(ticket, RuleInk, 1);
            CareerKicker(ticket, BiographyText("TWO MATCHES BY RAIL", "ДВА МАТЧА НА ПОЕЗДЕ"), Burgundy);
            BoldLabel(ticket, RouteLine(route), 20, Ink).Name = $"itinerary-terms-{next.Id.Value}";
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
            OverviewLabel(ticket, BiographyText($"Book by {OverviewDate(route.Deadline)} · non-refundable",
                $"Бронь до {OverviewDate(route.Deadline)} · без возврата"), 17, MutedInk);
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
}
