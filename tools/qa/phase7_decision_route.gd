extends "career_path_route.gd"

# Start as a real non-member. No fixture, contact, payment or role is injected.
const NORTH := "20000000-0000-0000-0000-000000000001"
const AIDA := "30000000-0000-0000-0000-000000000002"
const NIKITA := "30000000-0000-0000-0000-000000000005"
var clock_actions: Array[String] = []
var manual := false

func film_pause() -> void:
    if OS.get_cmdline_user_args().has("--film"):
        for frame in 72: await process_frame

func team(state: Dictionary) -> Dictionary:
    for group in state.Organizations:
        if group.Id == NORTH: return group
    return {}

func until(topic: String, date: String, proof := "") -> bool:
    if manual:
        # Reference play on the same save rules, using +1, +7 or next fixture
        # to reach each actual date. Count only successful time-control actions.
        var commands: Array[String] = []
        if topic == "Admission": commands.assign(["day", "day"])
        if topic == "PersonalTicket": commands.assign(["day", "day", "day", "day", "day", "day"])
        if topic == "TravelResponse": commands.assign(["week", "day", "day", "day", "day", "day"])
        if topic == "Match": commands.assign(["fixture"])
        for command in commands:
            if not await click("campaign-advance-" + command, true): return false
            clock_actions.append(command)
        var reference := await read_pointer_save()
        if not check(reference.get("CurrentDate") == date, "Manual step missed " + date): return false
        if topic == "Admission": return await click("read-membership", true)
        if topic != "Match": return await click("read-day", true)
        return true
    if not await click("campaign-advance-decision", true): return false
    var reason := str(node("campaign-advance-decision").get_meta("stop_reason", ""))
    var line := (node("campaign-status") as Label).text
    print("DECISION ", reason, " ", line)
    if not check(reason == topic and line.contains("/"), "Wrong or unexplained stop, expected " + topic): return false
    clock_actions.append(topic)
    if not proof.is_empty() and not await capture(proof + ".png"): return false
    await film_pause()
    var state := await read_pointer_save()
    return check(state.get("CurrentDate") == date, "Wrong stop date for " + topic + " " + str(state.get("CurrentDate")))

func inspect_journal() -> bool:
    if not await click("campaign-decision-journal", true): return false
    var menu := (node("campaign-decision-journal") as MenuButton).get_popup()
    var entries: Array[String] = []
    for i in menu.item_count: entries.append(menu.get_item_text(i))
    var combined := " ".join(entries)
    if not check(menu.visible and choose("Personal ticket", "Личный билет") in combined
        and not choose("Group payments", "Платежи группы") in combined and not "Railway Terrace" in combined,
        "Missing personal deadline or leaked group information " + combined): return false
    await film_pause()
    await step(KEY_ESCAPE)
    await create_timer(0.35).timeout
    return check(not menu.visible, "Decision journal did not close")

func group_decisions() -> void:
    if not await click(choose("New campaign", "Новая кампания")): return
    if not await click("campaign-decision-journal", true): return
    var menu := (node("campaign-decision-journal") as MenuButton).get_popup()
    var booking := false
    for i in menu.item_count:
        if choose("Group booking", "Бронь группы") in menu.get_item_text(i): booking = true
        if not check(not choose("Household", "Домашние расходы") in menu.get_item_text(i), "Private costs disclosed"): return
    if not check(booking, "Missing group booking deadline"): return
    for i in menu.item_count:
        var index := menu.get_focused_item()
        if index >= 0 and menu.get_item_id(index) == 7: break
        await step(KEY_UP)
    if not check(menu.get_focused_item() >= 0 and menu.get_item_id(menu.get_focused_item()) == 7, "Cannot choose a week"): return
    await step(KEY_ENTER)
    await create_timer(0.35).timeout
    var state := await read_pointer_save()
    if not check(state.get("CurrentDate") == "2026-07-08" and node("campaign-advance-decision").get_meta("stop_reason", "") == "Period",
        "Quiet week did not reach requested date"): return
    # Choose the twelfth on a rebuilt calendar. The ninth is the last day
    # to book, so the calendar must interrupt before the selected date.
    if not await click("campaign-decision-journal", true): return
    for i in menu.item_count:
        var index := menu.get_focused_item()
        if index >= 0 and menu.get_item_text(index) == choose("Choose a date", "Выбрать дату"): break
        await step(KEY_UP)
    var dates := menu.get_node_or_null("campaign-decision-dates") as PopupMenu
    if not check(dates != null and dates.item_count == 28 and choose("12 July", "12 июля") in dates.get_item_text(3),
        "Date chooser did not refresh after the week"): return
    await step(KEY_RIGHT)
    for i in 5:
        if dates.get_focused_item() == 3: break
        await step(KEY_DOWN)
    if not check(dates.visible and dates.get_focused_item() == 3, "Could not choose the twelfth"): return
    await step(KEY_ENTER)
    await create_timer(0.35).timeout
    if not check(node("campaign-advance-decision").get_meta("stop_reason", "") == "GroupBooking",
        "Selecting the twelfth skipped a July 9 deadline"): return
    if not await capture("01-ticket.png"): return
    var interrupted := await read_pointer_save()
    if not check(interrupted.get("CurrentDate") == "2026-07-09", "Wrong protected date"): return
    var ticket := find_button("matchday-book-on-ticket-home-banner", true)
    if not check(ticket != null and "80" in ticket.text and choose("10 July", "10 июля") in ticket.text, "Missing dated banner payment"): return
    if not await click("matchday-book-on-ticket-home-banner", true): return
    if not await until("Match", "2026-07-10", "02-result"): return
    var resolved := await read_pointer_save()
    var team_plans: Array = resolved.MatchdayPlans.filter(func(p): return p.OrganizationId == NORTH)
    if not check(team_plans.size() == 1 and team_plans[0].Outcome != null and team(resolved).Cash == team(state).Cash - 80,
        "Expected one settled group plan"): return
    print("GODOT PHASE7 DECISIONS PASS ", choose("EN", "RU"), " group week, chosen July 12 stopped July 9, one payment and outcome")
    root.close_requested.emit()

func run() -> void:
    var isolated := "terrace-decisions-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    var args := OS.get_cmdline_user_args()
    manual = args.has("--manual")
    russian = args.has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if args.has("--group"):
        await group_decisions()
        return
    if not await career_open("Nikita Lebedev"): return
    await film_pause()
    var opening := await read_pointer_save()
    if not check(opening.PersonalCareer.CharacterId.Value == NIKITA and not team(opening).Members.has(NIKITA), "Expected an outsider"): return
    if not manual and not await inspect_journal(): return
    if not await click("read-membership", true): return
    if not await click("person-MeetSupporter-" + AIDA, true): return
    await film_pause()
    if not await click("role-Apply-", true, true): return
    if not await click("person-SeekSponsor-" + AIDA, true): return
    await film_pause()
    if not await click("read-day", true) or not await click("act-Study", true): return
    await film_pause()
    var applied := await read_pointer_save()
    if not check(team(applied).Members[NIKITA] == 0 and applied.PersonalCareer.Activities.size() == 1
        and team(applied).Cash == team(opening).Cash, "Application bypassed review or used treasury"): return
    if not await reload_career() or not await until("Admission", "2026-07-03", "01-admission"): return
    if not await click("role-HelpGroup-", true, true): return
    await film_pause()
    if not await until("PersonalTicket", "2026-07-09"): return
    if not await reload_career(): return
    if manual:
        if not await click("read-day", true): return
    else:
        if not await until("PersonalTicket", "2026-07-09"): return
        clock_actions.pop_back() # Deliberate reload/no-drift test, no date change.
    if not await click("trip-HomeTicket", true): return
    await film_pause()
    var paid := await read_pointer_save()
    if not check(paid.PersonalCareer.Trips.size() == 1 and paid.Transactions.back().Amount == -22
        and paid.Transactions.back().Source == NIKITA, "Ticket did not debit personal funds"): return
    if not await until("Match", "2026-07-10"): return
    if not await click("read-membership", true) or not await click("role-Promote-", true, true): return
    await film_pause()
    if not await until("TravelResponse", "2026-07-22", "02-away"): return
    var member := await read_pointer_save()
    if not check(team(member).Members[NIKITA] == 3 and team(member).LeaderId != NIKITA, "Expected active member without office"): return
    var shift := args.has("--shift")
    if not await click("away-day-" + ("StationShift" if shift else "WithGroup"), true, true): return
    await film_pause()
    var agreed := await read_pointer_save()
    var fixture: String = agreed.PersonalCareer.AwayDays[0].Fixture.Value
    if not check(agreed.MatchdayPlans.all(func(p): return p.FixtureId != fixture), "Group has already allocated seats"): return
    if not await reload_career() or not await until("Match", "2026-07-24", "03-story"): return
    var result := await read_pointer_save()
    var stamps: Array = result.PassportStamps.filter(func(s): return s.CharacterId == NIKITA)
    var wages: Array = result.Transactions.filter(func(t): return t.Category == "Personal: Station shift" and t.Destination == NIKITA)
    var group_plans: Array = result.MatchdayPlans.filter(func(p): return p.FixtureId == fixture and p.OrganizationId == NORTH)
    if not check(stamps.size() == (1 if shift else 2) and wages.size() == (1 if shift else 0)
        and group_plans.size() == 1 and group_plans[0].Outcome.AttendeeIds.has(NIKITA) != shift, "Wrong stamps, passengers or wages"): return
    if not await reload_career(): return
    var restored := await read_pointer_save()
    if not check(restored.PersonalCareer == result.PersonalCareer and restored.Transactions == result.Transactions
        and restored.PassportStamps == result.PassportStamps and restored.History == result.History,
        "History or payments changed on reload"): return
    print("Clock actions changing date: ", clock_actions.size(), " ", clock_actions)
    if not check(clock_actions.size() == (16 if manual else 5), "Unexpected clock action count"): return
    print("GODOT PHASE7 DECISIONS PASS ", choose("EN", "RU"), " admission, shift=", shift,
        " promotion, 2 protected decisions, stamps=", stamps.size(), " wages=", wages.size())
    root.close_requested.emit()
