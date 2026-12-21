extends "phase8_platform_route.gd"

# Start from the v16 paid home ticket. The personal fixture rail only shows
# upcoming games, so revisit the settlement through its dated journal entry.
func welcome_entry(record: String) -> bool:
    var rows := platform_control("career-path-events") as ItemList
    if not check(rows != null and rows.item_count > 0, "Empty match journal"): return false
    rows.grab_focus()
    for i in rows.item_count:
        if current_record() == record: return true
        if rows.get_selected_items().is_empty() or rows.get_selected_items()[0] == 0: break
        await step(KEY_UP)
    for i in rows.item_count:
        if current_record() == record: return true
        await step(KEY_DOWN)
    return check(false, "Missing welcome or attendance record " + record)

func welcome_layout(button: String) -> bool:
    var action := platform_control(button)
    var credit := platform_control("welcome-credit") as Label
    return check(action != null and action.size.y <= 64 and action.size.x >= 120 and
        credit != null and credit.size.x >= 250 and credit.get_line_count() <= 3,
        "Collapsed button or vertically stacked welcome text")

func contribution(before: Dictionary) -> bool:
    var serve := OS.get_cmdline_user_args().has("--serve")
    var who: String = before.PersonalCareer.CharacterId.Value
    var group: String = before.SelectedOrganizationId
    var ticket: Dictionary = before.PersonalCareer.Trips[0]
    var game: String = ticket.FixtureId.Value
    var keys := [who, ticket.Id.Value, game, ticket.BookedId.Value, ticket.TransactionId]
    if not check(before.FormatVersion == 16 and before.CurrentDate == "2026-07-05" and
        ticket.Cost == 22 and ticket.Result == null and ticket.get("Welcome") == null,
        "Expected the original personal home ticket"): return false
    if not await click("post-" + game, true): return false
    if not check(platform_control("welcome-join") != null and platform_control("welcome-release") == null
        and platform_control("end-mine-gallery") != null, "Missing original choice of duties"): return false
    if not await capture_folio("01-terms.png", platform_control("welcome-terms")): return false
    if not welcome_layout("welcome-join"): return false
    if not await click("welcome-join", true): return false
    var held := await read_pointer_save()
    var signup: Array = held.History.filter(func(h): return h.Type == "WelcomeDeskBooked")
    var shift: Dictionary = held.PersonalCareer.Trips[0].Welcome
    if not check(held.FormatVersion == 162 and held.Transactions == before.Transactions and
        held.MatchdayPlans == before.MatchdayPlans and held.PassportStamps == before.PassportStamps and
        shift.Joined == before.CurrentDate and shift.MatchDay == "2026-07-10" and shift.get("End") == null and
        signup.size() == 1 and signup[0].RelatedEntityIds == keys and signup[0].RestrictedTo == [] and
        not held.History.any(func(h): return h.Type == "WelcomeDeskClosed"),
        "Signup duplicated a charge, revealed a private record or granted attendance"): return false
    if not await reload_career() or not await click("post-" + game, true): return false
    if not check(platform_control("welcome-join") == null and platform_control("welcome-release") != null and
        platform_control("end-mine-gallery") == null and platform_control("end-mine-level") != null,
        "The shift or gallery restriction did not survive reloading"): return false
    if not await capture_folio("02-held.png", platform_control("welcome-release")): return false
    if not welcome_layout("welcome-release"): return false
    if not serve:
        if not await click("welcome-release", true): return false
        if not check(platform_control("welcome-join") == null and platform_control("welcome-release") == null and
            platform_control("welcome-filed") != null and platform_control("end-mine-gallery") != null,
            "Release was not final or kept the gallery unavailable"): return false
    var choice := await read_pointer_save()
    var pending: Dictionary = choice.PersonalCareer.Trips[0]
    if not check(choice.Transactions == before.Transactions and choice.MatchdayPlans == before.MatchdayPlans
        and pending.Result == null and pending.TransactionId == ticket.TransactionId and
        (pending.Welcome.get("End") == null if serve else pending.Welcome.End.Result == 0),
        "Decision changed admission or payment"): return false
    if not await capture_folio("03-choice.png", platform_control("career-fixture-page") if serve else
        platform_control("welcome-filed")): return false
    if not await click("campaign-advance-week", true): return false
    var end := await read_pointer_save()
    var actual: Dictionary = end.PersonalCareer.Trips[0]
    var result: Dictionary = actual.Welcome.End
    var close: Array = end.History.filter(func(h): return h.Type == "WelcomeDeskClosed")
    var marks: Array = end.PassportStamps.filter(func(t): return t.FixtureId == game and t.CharacterId == who)
    var plans: Array = end.MatchdayPlans.filter(func(p): return p.FixtureId == game and p.OrganizationId == group)
    var count := 2 if serve else 3
    if serve: keys.append(actual.OutcomeId.Value)
    if not check(end.CurrentDate == "2026-07-12" and actual.Id == ticket.Id and
        actual.Result == (0 if serve else 1) and result.Result == (6 if serve else 0) and
        result.Day == (shift.MatchDay if serve else shift.Joined) and
        result.get("Source") == (actual.OutcomeId if serve else null) and
        end.History.filter(func(h): return h.Type == "WelcomeDeskBooked") == signup and
        close.size() == 1 and close[0].Date == result.Day and close[0].RestrictedTo == [] and
        close[0].RelatedEntityIds == keys, "Wrong shift result, date, provenance or privacy"): return false
    if not check(marks.size() == 1 and marks[0].Date == shift.MatchDay and
        marks[0].get("PersonalTripId") == (ticket.Id.Value if serve else null) and
        marks[0].OrganizationId == (null if serve else group) and
        (not serve or marks[0].HistoryId == actual.OutcomeId.Value) and
        plans.size() == 1 and plans[0].Outcome.AttendeeIds.size() == count and
        plans[0].Outcome.AttendeeIds.has(who) != serve, "Ticket and crew disagree on attendance"): return false
    var fares: Array = end.Transactions.filter(func(t): return t.Source == who and t.Category == "Personal: Home ticket")
    if not check(fares.size() == 1 and fares[0].Id == ticket.TransactionId and fares[0].Amount == -ticket.Cost,
        "Duplicate or replaced personal admission"): return false
    if not await reload_career() or not await click("read-career-path", true): return false
    if not await click("career-path-Matches", true) or not await welcome_entry(close[0].Id): return false
    var outcome := platform_control("welcome-outcome") as Label
    if not check(outcome != null and not outcome.text.strip_edges().is_empty(), "Missing duty receipt"): return false
    if not await capture_folio("04-outcome.png", outcome): return false
    if not await welcome_entry(actual.OutcomeId.Value) or not await click("career-source-travel-book", true): return false
    if not await capture_folio("05-stamp.png", platform_control("career-passport-stamp-0")): return false
    var restored := await read_pointer_save()
    if not check(restored.PersonalCareer.Trips == end.PersonalCareer.Trips and restored.History == end.History and
        restored.PassportStamps == end.PassportStamps and restored.Transactions == end.Transactions and
        restored.MatchdayPlans == end.MatchdayPlans, "Reading the outcome repeated settlement"): return false
    print("GODOT WELCOME PASS ", choose("EN", "RU"), " ", root.size, " served=", int(serve), " group=", count, " reload=2")
    return true
