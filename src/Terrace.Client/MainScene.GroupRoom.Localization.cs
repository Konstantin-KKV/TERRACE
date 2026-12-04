using System;
using System.Collections.Generic;

public partial class MainScene
{
    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> GroupRoomText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            // ---- projected and recorded display outcomes ----
            ["outcome.complete"] = ("complete display", "полное оформление"),
            ["outcome.partial"] = ("incomplete display", "неполное оформление"),
            ["outcome.none"] = ("not shown", "оформление не состоится"),
            // ---- option rows: home display ----
            ["option.with_partner"] = ("{0} with {1}", "{0}, партнёр: {1}"),
            ["option.need_display"] = ("Needs {0} people. {1} projected: {2}.", "Нужно участников: {0}. Ожидается: {1}, {2}."),
            ["option.need_partner"] = (" {0} from us and {1} from them. Their share is {2}.",
                " От нас: {0}, от партнёра: {1}. Взнос партнёра: {2}."),
            ["option.quality"] = (" Projected quality {0} of 100.", " Ожидаемое качество: {0} из 100."),
            ["confirm.display"] = ("Pay {0} and confirm {1}", "Внести {0} и утвердить «{1}»"),
            ["confirm.propose"] = ("Propose {0} to {1}", "Предложить «{0}» группе «{1}»"),

            // ---- option rows: away travel ----
            ["seats.count"] = ("{0} seats", "Мест: {0}"),
            ["seats.unlimited"] = ("No seat limit", "Без ограничения мест"),
            ["option.need_travel"] = ("{0}. {1} of {2} available members projected to go.",
                "{0}. По прогнозу поедут {1} из {2} участников, свободных в этот день."),
            ["confirm.travel"] = ("Pay {0} and book {1}", "Оплатить {0} и забронировать «{1}»"),

            // ---- what a display leaves for the next away trip ----
            ["followup.paid"] = ("Travel on {0} is already paid · {1}", "Выезд {0} уже оплачен · {1}"),
            ["followup.left"] = ("{0} · {1} · {2} left after fare", "{0} · {1} · после оплаты проезда останется {2}"),
            ["followup.short"] = ("{0} · {1} · {2} short", "{0} · {1} · не хватает {2}"),

            // ---- left spread: the place ----
            ["place.away_title"] = ("Away at {0}", "Гостевой выезд: {0}"),
            ["place.away_cash"] = ("{0} · {1} available for travel", "{0} · средства группы на выезд: {1}"),
            ["place.option_price"] = ("{0}, {1}", "{0}, {1}"),
            ["place.covered"] = ("Covered, {0} would remain.", "Средств хватает, останется {0}."),
            ["desk.steward"] = ("Profile of {0}", "Профиль: {0}"),
            ["place.home_ground"] = ("Home ground", "Домашний стадион"),
            ["place.group_today"] = ("Our group today · {0}", "Наша группа в этот день · {0}"),
            ["place.more_people"] = (" · +{0}", " · ещё {0}"),
            ["place.committed"] = ("{0} for {1}, paid.", "«{0}» на {1}, оплачено."),
            ["place.nothing_planned"] = ("No display is planned for the coming fixtures.",
                "На ближайшие матчи оформление трибуны не запланировано."),

            // ---- right spread: the minutes ----
            ["minutes.supporters"] = ("{0} supporters", "Болельщики клуба «{0}»"),
            ["minutes.cash_unit"] = ("in the group’s cash box", "средства группы"),
            ["minutes.last_match"] = ("Last match", "Прошлый матч"),
            ["minutes.none_open"] = ("No fixture decision is open.", "Открытых решений по матчам нет."),
            ["minutes.no_fixtures"] = ("There are no unplayed fixtures for the club in the calendar.",
                "В календаре клуба нет несыгранных матчей."),
            ["minutes.review_fixtures"] = ("Review payments and closed bookings in Matchday.",
                "Оплаты и закрытые брони можно проверить на экране «День матча»."),
            ["minutes.open_plan"] = ("Open the matchday plan", "Открыть план на день матча"),

            // ---- the open item ----
            ["item.display_title"] = ("What can we put on the stand?", "Как оформим трибуну?"),
            ["item.travel_title"] = ("How do we get to {0}?", "Гостевой выезд: {0}. Как добираемся?"),
            ["item.deadline_cross"] = ("{0} · Away at {1} · Check the booking deadlines below",
                "{0} · Гостевой выезд: {1} · Сроки бронирования указаны ниже"),
            ["item.deadline"] = ("{0} · {1} · Decide by {2}", "{0} · {1} · Решить не позднее {2}"),

            // ---- one option row ----
            ["row.short"] = ("Not available: {0} short of {1}.", "Недоступно: не хватает {0} из {1}."),
            ["row.left_after"] = ("{0} left after booking", "После оплаты останется {0}"),

            // ---- stand plan caption ----
            ["plan.selected"] = ("{0} · {1} available / {2} needed", "{0} · есть {1} / нужно {2}"),
            ["plan.example"] = ("Preview · {0} would need {1} · {2} available", "Предпросмотр · «{0}»: нужно {1} · есть {2}"),

            // ---- decision line ----
            ["terms.joint"] = ("If the partner agrees, {0} is paid from our funds and {1} remains.",
                "Если партнёр согласится, из средств группы уйдёт {0}, останется {1}."),
            ["terms.binding"] = ("The payment is binding. {0} leaves {1}.",
                "Оплата окончательная. Взнос {0}, останется {1}."),
            ["joint.hide"] = ("Hide joint options", "Скрыть совместные варианты"),
            ["joint.compare"] = ("Compare joint displays", "Показать совместные варианты"),

            // ---- further items ----
            ["later.events_more"] = ("{0} and {1} more", "{0} и ещё {1}"),
            ["later.open_group"] = ("Open in Group", "Открыть собрание"),
            ["later.banner"] = ("{0}, quoted {1}. A separate commitment from the display.",
                "{0}: цена {1}. Оплачивается отдельно от оформления трибуны."),
            ["later.matchday"] = ("Matchday", "День матча"),
            ["later.following_home"] = ("{0}, home.", "{0}, дома."),
            ["later.following_away"] = ("{0}, away.", "{0}, в гостях."),
            ["later.plan"] = ("Plan", "План"),

            // ---- paid commitments ----
            ["record.missed_travel"] = ("{0}, {1}. Booking closed after {2}. No fare paid.",
                "{0}, {1}. Бронь закрыта после {2}. Оплаты за проезд не было."),
            ["record.open_fixture"] = ("Open the match on {0}", "Открыть матч {0}"),
            ["record.jointly"] = (" Jointly with {0}.", " Совместно с группой «{0}»."),
            ["record.display"] = ("{0}, {1}: {2}.{3} Needs {4}; {5} Binding.",
                "{0}, {1}: «{2}».{3} Нужно участников: {4}; {5} Отмене не подлежит."),
            ["record.projected"] = ("{0} projected from today's members.", "по сегодняшнему составу ожидается {0}."),
            ["record.no_projection"] = ("no projection for this design today.", "прогноза по этому оформлению сегодня нет."),
            ["record.travel"] = ("{0}, {1}: {2}. {3}. Binding.", "{0}, {1}: «{2}». {3}. Отмене не подлежит."),
            ["record.stamp"] = ("Paid {0}\n{1}", "Оплачено {0}\n{1}"),

            // ---- last played fixture ----
            ["latest.display"] = ("{0}: {1}, {2} took part, with {3} needed.", "«{0}»: {1}. Участвовали {2}, требовалось {3}."),
            ["latest.travel"] = ("{0}: {1} of {2} members attended.", "{0}: были {1} из {2} участников."),
            ["latest.nothing"] = ("The group had nothing committed.", "У группы не было оплаченных обязательств."),
            ["latest.line"] = ("{0}, {1}{2}. {3}", "{0}, {1}{2}. {3}"),

            // ---- status line after a commitment ----
            ["status.confirmed"] = ("{0} confirmed {1}. The payment was recorded in the ledger with today's date.",
                "{0}: оформление «{1}» утверждено. Взнос внесён в кассовую книгу сегодняшним числом."),
            ["status.booked"] = ("{0} booked {1}. The payment was recorded in the ledger with today's date.",
                "{0}: бронь «{1}» оформлена. Платёж внесён в кассовую книгу сегодняшним числом."),
            ["status.not_confirmed"] = ("Not confirmed: {0} No funds were spent.", "Не подтверждено: {0} Средства группы не списаны."),

            // ---- fixture rail (shared with the Matchday plan) ----
            ["rail.earlier"] = ("{0} earlier", "раньше: {0}"),
            ["rail.later"] = ("{0} later", "позже: {0}"),
            ["rail.home"] = ("Home", "Дома"),
            ["rail.away"] = ("Away", "Выезд"),
            ["rail.venue_home"] = ("home", "дома"),
            ["rail.venue_away"] = ("away", "в гостях"),
            ["rail.tooltip"] = ("{0}, {1}, {2}{3}", "{0}, {1}, {2}{3}")
        };

    /// <summary>Group Room wording in the active language; arguments are formatted by the shared <c>LocalText</c> helper.</summary>
    private string RoomText(string key, params object[] args) => LocalText(GroupRoomText, key, args);
}
