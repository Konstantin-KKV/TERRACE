extends SceneTree

var ru: bool
var folder: String
var failed := false

func _initialize() -> void:
    run.call_deferred()

func need(ok: bool, why: String) -> bool:
    if not ok:
        push_error(why)
        failed = true
    return ok

func local(en: String, rus: String) -> String:
    return rus if ru else en

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func button(en: String, rus: String) -> Button:
    for item in current_scene.find_children("*", "Button", true, false):
        if item.is_visible_in_tree() and item.text == local(en, rus): return item
    return null

func choose(target: Button) -> bool:
    if not need(target != null and target.is_visible_in_tree() and not target.disabled, "Unavailable action " + str(target)): return false
    var scroll := named("campaign-scroll") as ScrollContainer
    target.grab_focus()
    if scroll and scroll.is_ancestor_of(target): scroll.ensure_control_visible(target)
    await process_frame
    var fired := [false]
    target.pressed.connect(func(): fired[0] = true, CONNECT_ONE_SHOT)
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    return need(fired[0], "Keyboard activation failed for " + str(target))

func shot(key: String, anchor: Control = null) -> bool:
    if folder.is_empty() or DisplayServer.get_name() == "headless": return true
    for i in 3: await process_frame
    var scroll := named("campaign-scroll") as ScrollContainer
    if scroll != null:
        if anchor != null and scroll.is_ancestor_of(anchor):
            scroll.scroll_vertical += roundi(anchor.global_position.y - scroll.global_position.y) - 5
        else: scroll.scroll_vertical = 0
    await process_frame
    await RenderingServer.frame_post_draw
    return need(root.get_texture().get_image().save_png(folder.path_join(key + ".png")) == OK, "Could not capture " + key)

func snapshot() -> Dictionary:
    if not await choose(button("Save", "Сохранить")): return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    return data if data is Dictionary else {}

func classic_archive() -> void:
    (named("start-new") as Button).pressed.emit()
    await scene_changed
    var season: Dictionary
    for tick in 32:
        if not await choose(named("campaign-advance-fixture") as Button): return
        if tick >= 3:
            var data := await snapshot()
            var closed: Array = data["Seasons"].filter(func(item): return item.get("CompletedOn") != null)
            if not closed.is_empty():
                season = closed[0]
                break
    if not need(not season.is_empty(), "No closed pilot season was available"): return
    if not await choose(button("World & calendar", "Мир и календарь")) or not await choose(named("season-open-archive") as Button): return
    var picker := named("table-season") as OptionButton
    if not need(picker != null and str(picker.get_item_metadata(picker.selected)) == str(season["Id"]), "Pilot archive lost its season identity"): return
    if not await choose(named("season-generic-return-week") as Button): return
    if not need(named("season-open-next") != null and (named("campaign-scroll") as ScrollContainer).scroll_vertical < 10, "Pilot table did not return to the current campaign"): return
    print("CLASSIC SEASON DESK PASS · ", season["Name"], " · ", season["CompletedOn"])

func exercise() -> void:
    var format := named("start-format") as OptionButton
    format.select(format.get_item_index(5))
    format.item_selected.emit(format.selected)
    var start := named("start-new") as Button
    start.pressed.emit()
    await scene_changed
    if OS.get_cmdline_user_args().has("--larger"):
        root.content_scale_factor = 1.25
    var initial := await snapshot()
    var own: Dictionary = initial["Organizations"].filter(func(group): return group["Id"] == initial["SelectedOrganizationId"])[0]
    var club: String = own["ClubId"]
    if OS.get_cmdline_user_args().has("--long-names"):
        # A typography fixture in the isolated QA save. Preserve all IDs, coordinates, fixtures and results.
        var raw := FileAccess.get_file_as_string("user://campaign-save.json")
        var original := "Aliso Molino"
        var full_name := original + local(" · Supporters' Association of the Western Railway Works", " · Объединение болельщиков Западных железнодорожных мастерских")
        var from := JSON.stringify(original)
        if not need(raw.count(from) == 1, "The synthetic name must change exactly one field"): return
        var fixture_file := FileAccess.open("user://campaign-save.json", FileAccess.WRITE)
        fixture_file.store_string(raw.replace(from, JSON.stringify(full_name)))
        fixture_file.close()
        if not await choose(button("Load", "Загрузить")): return
        for tick in 1000:
            await process_frame
            if named("campaign-loading") == null: break
    if not await choose(named("hq-open-week") as Button): return
    var lead := named("season-open-next") as Button
    var away := named("season-away-action") as Button
    if not need(lead != null and away != null and away.get_meta("booking_open", false), "HQ did not reach a usable club calendar"): return
    var first_id := str(lead.get_meta("fixture_id"))
    var away_id := str(away.get_meta("fixture_id"))
    var booked_fixture: Dictionary = initial["Fixtures"].filter(func(f): return f["Id"] == away_id)[0]
    var own_fixtures: Array = initial["Fixtures"].filter(func(f): return club in [f["HomeClubId"], f["AwayClubId"]] and f["Date"] >= initial["CurrentDate"] and not f.get("Result"))
    own_fixtures.sort_custom(func(a,b): return a["Date"] < b["Date"])
    if not need(own_fixtures[0]["Id"] == first_id and booked_fixture["AwayClubId"] == club, "Calendar uses a different team's fixture"): return
    var date := named("season-next-date") as Label
    var arena := named("season-next-ground") as Label
    var state := named("season-away-status") as Label
    if not need(date != null and not date.text.is_empty() and arena != null and arena.text.length() > 5 and state.text.contains(local("Book by", "Бронь по")), "Missing venue or booking deadline"): return
    var scroll := named("campaign-scroll") as ScrollContainer
    for key in ["season-open-next", "season-away-action", "season-next-clubs"]:
        var node := named(key)
        if not need(node.global_position.x >= scroll.global_position.x - 2 and node.global_position.x + node.size.x <= scroll.global_position.x + scroll.size.x + 2, "Clipped calendar control: " + key): return
    if OS.get_cmdline_user_args().has("--long-names") and not need(local("Western Railway", "железнодорожных") in (named("season-next-clubs") as Label).text,
            "The isolated long-club-name fixture did not reach the live calendar"): return
    if DisplayServer.get_name() != "headless":
        for key in ["season-open-next", "season-away-action"]:
            var rect := named(key).get_global_rect()
            if not need(scroll.get_global_rect().encloses(rect), "First-screen calendar action extends past viewport: " + key): return
    if not need(not "2026" in (named("clock-next-match").get_child(-1) as Label).text and not "2026" in (named("clock-deadline").get_child(-1) as Label).text,
            "The same-year match or cutoff redundantly repeats the campaign year"): return
    if not await shot("01-club-week"): return
    print("Season desk · ", date.text, " · ", arena.text, " · ", state.text, " · ", away_id)
    if not await choose(away): return
    var rail := button("Group rail tickets", "Групповые билеты на поезд")
    if not await choose(rail): return
    var pay: Button
    for target in current_scene.find_children("*", "Button", true, false):
        if target.is_visible_in_tree() and target.text.begins_with(local("Pay ", "Оплатить ")) and local("Group rail tickets", "Групповые билеты на поезд") in target.text: pay = target
    if not await choose(pay): return
    var booked := await snapshot()
    var tickets: Array = booked["MatchdayPlans"].filter(func(item): return item["FixtureId"] == away_id and item["OrganizationId"] == own["Id"] and item["OptionId"] == "away-rail")
    if not need(tickets.size() == 1 and float(tickets[0]["Cost"]) > 0, "Reserved trip is absent from save"): return
    if not await choose(named("hq-open-week") as Button): return
    state = named("season-away-status") as Label
    if not need(not named("season-away-action").get_meta("booking_open", true) and local("Paid", "Оплачено") in state.text, "Paid trip was offered for purchase again"): return
    if not await shot("02-booked-week"): return
    if not await choose(named("season-away-action") as Button): return
    var receipt := named("matchday-net-paid") as Label
    if not need(receipt != null and is_equal_approx(float(receipt.text.replace(",", ".")), float(tickets[0]["Cost"])), "Ticket paid amount does not match the travel ledger"): return
    var writing := named("matchday-payment-writing")
    if not need(writing != null and writing.is_ancestor_of(receipt) and named("season-away-writing") != null,
            "The printed ticket seam was left underneath the fare"): return
    if not await shot("03-travel-receipt"): return
    if OS.get_cmdline_user_args().has("--cancel"):
        if not await choose(named("matchday-cancel-travel") as Button): return
        var dialog := current_scene.find_child("cancel-away-travel-dialog", true, false) as ConfirmationDialog
        if not need(dialog != null and dialog.visible, "Cancellation preview did not open"): return
        dialog.get_ok_button().pressed.emit()
        await process_frame
        if not await choose(button("World & calendar", "Мир и календарь")): return
        var cancelled := await snapshot()
        var trip: Dictionary = cancelled["MatchdayPlans"].filter(func(p): return p["Id"] == tickets[0]["Id"])[0]
        if not need(trip.get("Cancellation") != null and local("Withdrawn", "Бронь снята") in (named("season-away-status") as Label).text
                and not named("season-away-action").get_meta("booking_open",true), "Cancelled trip still permits a fresh reservation"): return
        if not await shot("04-withdrawn-week"): return
        print("CANCELLED SEASON DESK PASS · ", trip["Cost"], " / ", trip["Cancellation"]["Refund"])
        return
    var history: Dictionary
    for tick in 25:
        if not await choose(named("campaign-advance-fixture") as Button): return
        if tick >= 10:
            history = await snapshot()
            if history["History"].any(func(e): return e["Type"] == "SerrandiaDivisionPlacesDecided"): break
    if not await choose(button("World & calendar", "Мир и календарь")): return
    if not await choose(named("season-open-archive") as Button): return
    var place := named("season-own-standing") as Label
    var change := named("serrandia-review-after-movement") as Label
    if not need(place != null and place.is_visible_in_tree() and "Aliso Molino" in place.text and change != null and "Paso Teja" in change.text,
        "Archived club identity and actual promotion failed to match"): return
    var consequence := named("season-own-consequence") as Label
    if not need(consequence != null and not consequence.text.is_empty() and local("8 pts", "очков: 8") in place.text and local("6 played", "игр: 6") in place.text, "Historic club rank or recorded division outcome missing"): return
    var ranking := named("season-own-place") as Label
    if not need(ranking != null and local("3rd of 4", "3-е место из 4") in ranking.text and not consequence.get_meta("division_changed", true)
            and not "→" in consequence.text, "The retained division is styled or labelled as a move"): return
    if not await shot("04-own-final-standing", named("season-own-panel")): return
    if not await shot("05-season-movements", change): return
    print("Archived club · ", place.text, " · ", change.text)
    if not await choose(named("season-return-week") as Button): return
    if not need(named("season-open-next") != null and (named("campaign-scroll") as ScrollContainer).scroll_vertical < 10, "Archive did not return to the current week"): return
    var year := named("serrandia-season-year") as OptionButton
    if not need(year != null and year.selected == 0, "The regional chart was left pinned to the archived year"): return
    var footer := (named("season-desk-club-position") as Label).text
    if not need("2027" in footer and local("this season", "В этом сезоне") in footer and "2027" in (named("clock-next-match").get_child(-1) as Label).text
            and "2027" in (named("clock-deadline").get_child(-1) as Label).text, "Return from 2026 archive obscures the year of the next match, cutoff or standings"): return
    if OS.get_cmdline_user_args().has("--larger") and DisplayServer.get_name() != "headless":
        for key in ["campaign-header", "presentation-open"]:
            var rect := named(key).get_global_rect()
            if not need(root.get_visible_rect().encloses(rect), "Returned season clipped " + key + ": " + str(rect) + " within " + str(root.get_visible_rect())): return
    if not await shot("06-current-calendar"): return
    var resumed := await snapshot()
    if not need(history["CurrentDate"] == resumed["CurrentDate"] and history["Seasons"] == resumed["Seasons"], "Browsing a closed season changed the campaign"): return
    if OS.get_cmdline_user_args().has("--promoted-club"):
        # Switch only the selected organization in this isolated clone of the actual completed season.
        var decision: Dictionary = resumed["History"].filter(func(item): return item["Type"] == "SerrandiaDivisionPlacesDecided")[0]
        var promoted: String = decision["RelatedEntityIds"][8]
        var org: Dictionary = resumed["Organizations"].filter(func(item): return item["ClubId"] == promoted)[0]
        var old_field := '"SelectedOrganizationId":' + JSON.stringify(resumed["SelectedOrganizationId"])
        var new_field := '"SelectedOrganizationId":' + JSON.stringify(org["Id"])
        var raw := FileAccess.get_file_as_string("user://campaign-save.json")
        if not need(raw.count(old_field) == 1, "Could not isolate the selected organization field"): return
        var sample := FileAccess.open("user://campaign-save.json", FileAccess.WRITE)
        sample.store_string(raw.replace(old_field, new_field))
        sample.close()
        if not await choose(button("Load", "Загрузить")): return
        for tick in 1000:
            await process_frame
            if named("campaign-loading") == null: break
        if not await choose(button("World & calendar", "Мир и календарь")) or not await choose(named("season-open-archive") as Button): return
        var promotion := named("season-own-consequence") as Label
        if not need(promotion != null and promotion.get_meta("division_changed",false) and "→" in promotion.text and "Paso Teja" in (named("season-own-standing") as Label).text,
            "The genuine promoted club did not receive a movement arrow and emphasis"): return
        if not await shot("07-promoted-club", named("season-own-panel")): return
        print("PROMOTED SEASON DESK PASS · ", promotion.text)
    print("SEASON DESK PASS · ", resumed["CurrentDate"], " · paid ", tickets[0]["Cost"], " · ", root.size, " · scale ", root.content_scale_factor)

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated := "terrace-codex-season-desk-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not need(ProjectSettings.globalize_path("user://").trim_suffix("/").get_file() == isolated, "Unsafe save directory"):
        quit(1)
        return
    change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene")))
    await scene_changed
    if OS.get_cmdline_user_args().has("--classic"): await classic_archive()
    else: await exercise()
    quit(1 if failed else 0)
