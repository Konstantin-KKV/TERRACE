extends SceneTree
class_name VeylandQaLoop

const COMPETITION := "50000000-0000-0000-0000-000000000003"
const BREAKWATER := "20000000-0000-0002-0000-000000000001"

var russian: bool
var snapshot_path: String
var split_process: bool

func _initialize() -> void:
    run.call_deferred()

func check(condition: bool, message: String) -> bool:
    if not condition:
        push_error(message)
        quit(1)
    return condition

func press(en: String, ru: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == (ru if russian else en):
            button.pressed.emit()
            return true
    return check(false, "Missing enabled action: " + en)

func activate_focused_menu_action(en: String, ru: String) -> bool:
    # The windowed/native route sends Enter. The two-process export route uses the same button action
    # independently of the hosted runner's keyboard focus and desktop service.
    if split_process:
        return press(en, ru)
    await process_frame
    var focused := root.gui_get_focus_owner() as Button
    if not check(focused != null and focused.text == (ru if russian else en), "The menu did not focus " + en):
        return false
    for pressed in [true, false]:
        var key := InputEventKey.new()
        key.keycode = KEY_ENTER
        key.pressed = pressed
        root.push_input(key)
    return true

func save() -> Dictionary:
    if not press("Save", "Сохранить"):
        return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    return data if data is Dictionary else {}

func veyland_seasons(snapshot: Dictionary) -> Array:
    return snapshot.get("Seasons", []).filter(func(item: Dictionary) -> bool: return item["CompetitionId"] == COMPETITION)

func capture(filename: String) -> bool:
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return true
    await process_frame
    await RenderingServer.frame_post_draw
    return check(root.get_texture().get_image().save_png(destination.path_join(filename)) == OK, "Screenshot failed: " + filename)

func run() -> void:
    var args := OS.get_cmdline_user_args()
    split_process = args.has("--prepare") or args.has("--continue")
    var continuing := args.has("--continue")
    # macOS reuses process ids. Keep intentional two-process restore runs paired,
    # but never inherit a previous standalone campaign on a later test.
    var identity := OS.get_environment("TERRACE_QA_RUN_ID") if split_process else Crypto.new().generate_random_bytes(12).hex_encode()
    var legal := RegEx.new()
    legal.compile("^[A-Za-z0-9_-]+$")
    if not check(legal.search(identity) != null, "The QA run identifier is missing or malformed."):
        return
    var isolated := "terrace-codex-veyland-" + identity
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(snapshot_path.get_base_dir().get_file() == isolated and FileAccess.file_exists(snapshot_path) == continuing,
        "Expected a fresh isolated save for preparation and its presence for Continue."):
        return
    russian = args.has("--language=ru")
    print("GODOT VEYLAND QA: " + ("continue" if continuing else "prepare") + (" RU" if russian else " EN"))
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    if not check(change_scene_to_file(menu) == OK, "Startup scene is unavailable."):
        return
    await scene_changed

    if args.has("--serrandia-pyramid"):
        await serrandia_pyramid()
        return

    if args.has("--regional-circuit"):
        await regional_circuit()
        return

    if args.has("--northern-circuit"):
        await northern_circuit()
        return

    if not continuing:
        if not await prepare_campaign():
            return
        if split_process:
            print("GODOT VEYLAND PREPARED: paid booking and home result saved.")
            quit()
            return
        var exit_to_menu := current_scene.find_child("campaign-main-menu", true, false) as Button
        if not check(exit_to_menu != null and exit_to_menu.is_visible_in_tree(), "Missing return to menu."):
            return
        exit_to_menu.pressed.emit()
        var dialog := current_scene.find_child("leave-campaign", true, false) as ConfirmationDialog
        if not check(dialog != null and dialog.visible, "The return confirmation was not shown."):
            return
        dialog.get_ok_button().pressed.emit()
        await scene_changed

    if not await activate_focused_menu_action("Continue campaign", "Продолжить кампанию"):
        return
    await scene_changed
    var resumed := save()
    if not check(resumed.get("SelectedOrganizationId") == BREAKWATER and veyland_seasons(resumed).size() == 1
        and resumed.get("CurrentDate") == "2026-07-10" and resumed.get("Choreographies", []).size() == 1,
        "Continue did not recover Breakwater, the home result and the saved display."):
        return
    for round_number in range(6):
        if not press("To next fixture", "К матчу"):
            return
    var progressed := save()
    var seasons := veyland_seasons(progressed)
    if not check(seasons.size() == 2 and seasons[0].get("CompletedOn") != null and seasons[1]["Name"] == "2027"
        and seasons[1]["FixtureIds"].size() == 12 and progressed.get("CurrentDate", "").begins_with("2027"),
        "The foreign season did not complete and start its own second calendar."):
        return
    print("GODOT VEYLAND PASS: foreign group, atlas, paid display, Continue and the next season.")
    quit()

func prepare_campaign() -> bool:
    var format := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(format != null and format.get_item_index(2) >= 0, "The foreign league is unavailable in the start menu."):
        return false
    format.select(format.get_item_index(2))
    if not await activate_focused_menu_action("New campaign", "Новая кампания"):
        return false
    await scene_changed
    if not press("World & calendar", "Мир и календарь"):
        return false
    var cities := current_scene.find_child("world-atlas-city-directory", true, false) as OptionButton
    var ground := current_scene.find_child("world-atlas-fixture", true, false) as Button
    var domestic_map := current_scene.find_child("world-atlas-map", true, false) as Control
    if not check(cities != null and cities.visible and cities.item_count == 5 and cities.text == "Breakwater"
        and ground != null and ground.is_visible_in_tree() and not ground.disabled
        and domestic_map != null and not domestic_map.is_visible_in_tree(), "The atlas did not open Breakwater's regional fixture sheet."):
        return false
    var breakwater := cities.selected
    cities.select(0)
    cities.item_selected.emit(0)
    if not check(domestic_map.is_visible_in_tree(), "The atlas could not return to the domestic map."):
        return false
    cities.select(breakwater)
    cities.item_selected.emit(breakwater)
    if not await capture("veyland-atlas.png"):
        return false
    ground.pressed.emit()
    if not press("Compare options in the Group Room  →", "Сравнить варианты в штабе  →"):
        return false
    var selected := false
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.toggle_mode and not button.disabled and button.text == ("Флаги по секторам" if russian else "Coordinated flags"):
            button.button_pressed = true
            selected = true
            break
    if not check(selected, "The home group could not select the flags display."):
        return false
    if not press("Pay 60 and confirm Coordinated flags", "Внести 60 и утвердить «Флаги по секторам»") or not press("To next fixture", "К матчу"):
        return false
    var played := save()
    var displays: Array = played.get("Choreographies", [])
    return check(played.get("CurrentDate") == "2026-07-10" and displays.size() == 1 and displays[0].get("Outcome") != null,
        "The paid flags display did not produce a recorded result.")

func northern_circuit() -> void:
    var picker := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(picker != null and picker.get_item_index(3) >= 0, "The Northern Circuit was missing from the menu."):
        return
    picker.select(picker.get_item_index(3))
    if not await activate_focused_menu_action("New campaign", "Новая кампания"):
        return
    await scene_changed
    var club := current_scene.find_child("campaign-club-identity", true, false) as Label
    var groups := current_scene.find_child("campaign-group", true, false) as OptionButton
    if not check(club != null and groups != null and club.text == "Northport Athletic",
        "The opening Norhaven group did not set its club identity."):
        return
    var original := groups.selected
    # The selected chapter carries the club accent. Check its rendered border
    # and the crest independently of how the masthead groups its labels.
    var selected := current_scene.find_child("nav-overview", true, false) as Button
    var badge := current_scene.find_child("campaign-club-print", true, false) as TextureRect
    if not check(selected != null and selected.button_pressed and badge != null and badge.is_visible_in_tree()
            and badge.texture != null and club.is_visible_in_tree(), "Missing active chapter or club identity."): return
    var northport_badge := badge.texture
    var northport_color := (selected.get_theme_stylebox("pressed") as StyleBoxFlat).border_color
    var other := -1
    for index in groups.item_count:
        if groups.get_item_text(index) == "The Quayside Committee":
            other = index
            break
    if not check(other >= 0, "The Stonehaven group was unavailable."):
        return
    groups.select(other)
    groups.item_selected.emit(other)
    if not check(club.text == "Stonehaven Rovers" and badge.texture != null and badge.texture != northport_badge
        and (selected.get_theme_stylebox("pressed") as StyleBoxFlat).border_color != northport_color,
        "Changing group did not refresh its club name, crest and accent."):
        return
    groups.select(original)
    groups.item_selected.emit(original)
    if not press("World & calendar", "Мир и календарь"):
        return
    var cities := current_scene.find_child("world-atlas-city-directory", true, false) as OptionButton
    if not check(cities != null and cities.item_count == 9 and cities.text == ("Нортпорт" if russian else "Northport"),
        "Northport did not open among the eight foreign cities."):
        return
    if not await capture("northern-circuit-northport.png"):
        return
    if not press("Relationships", "Отношения"):
        return
    var graph := current_scene.find_child("relationship-network", true, false) as FoldableContainer
    var list_mode := current_scene.find_child("relationship-network-list-mode", true, false) as CheckButton
    var list := current_scene.find_child("relationship-network-known-list", true, false) as ItemList
    var dossier := current_scene.find_child("relationship-subject", true, false) as OptionButton
    if not check(graph != null and list_mode != null and list != null and dossier != null,
        "The Northern Circuit did not expose a dossier and known network."):
        return
    graph.folded = false
    graph.folding_changed.emit(false)
    list_mode.button_pressed = true
    if not check(dossier.item_count > 8 and list.item_count < dossier.item_count,
        "The network included every rostered group, regardless of knowledge."):
        return
    if not press("Group Room", "Штаб"):
        return
    var competition := "50000000-0000-0000-0000-000000000004"
    var initial := save()
    if not check(initial.get("Seasons", []).size() == 4, "Expected four seeded competitions."):
        return
    for round_index in range(6):
        if not press("To next fixture", "К матчу"):
            return
    var calendar := save()
    var seasons: Array = calendar.get("Seasons", []).filter(func(item: Dictionary) -> bool: return item["CompetitionId"] == competition)
    if not check(seasons.size() == 2 and seasons[0].get("CompletedOn") != null
        and seasons[1]["Name"] == "2027" and seasons[1]["FixtureIds"].size() == 12,
        "Norhaven did not complete and roll over its own season."):
        return
    if not press("Load", "Загрузить") or not press("World & calendar", "Мир и календарь"):
        return
    if not await capture("northern-circuit-after-reload.png"):
        return
    print("GODOT NORTHERN CIRCUIT PASS: selectable campaign, foreign city directory, four competitions, Norhaven rollover and reload.")
    quit()


func regional_circuit() -> void:
    var picker := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(picker != null and picker.get_item_index(4) >= 0, "Regional circuit is unavailable in the launcher."):
        return
    picker.select(picker.get_item_index(4))
    picker.item_selected.emit(picker.selected)
    if not await activate_focused_menu_action("New campaign", "Новая кампания"):
        return
    await scene_changed
    var club := current_scene.find_child("campaign-club-identity", true, false) as Label
    if not check(club != null and club.text == "Puerto Calandra Athletic", "Regional campaign opened the wrong supporter group."):
        return
    var snapshot := save()
    var leagues := snapshot.get("Seasons", []) as Array
    if not check(leagues.size() == 6 and int(snapshot.get("FormatVersion", 0)) >= 25, "Regional calendar or economic profile did not save."):
        return
    if not press("World & calendar", "Мир и календарь"):
        return
    await process_frame
    var directory := current_scene.find_child("world-atlas-city-directory", true, false) as OptionButton
    if not check(directory != null, "Regional atlas directory is missing."):
        return
    var cities := []
    for index in directory.item_count:
        cities.append(directory.get_item_text(index))
    if not check(cities.any(func(item): return "Coraine" in item) and cities.any(func(item): return "Puerto Calandra" in item),
        "The two playable regional cohorts did not appear in the atlas."):
        return
    if not await capture("regional-circuit-atlas.png"): return
    print("GODOT REGIONAL CIRCUIT PASS: actual launcher, regional group, six calendars, saved prices and two atlas cohorts.")
    quit()

func serrandia_pyramid() -> void:
    var picker := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(picker != null and picker.get_item_index(5) >= 0, "Serrandia's pyramid is unavailable."):
        return
    picker.select(picker.get_item_index(5))
    picker.item_selected.emit(picker.selected)
    if not await activate_focused_menu_action("New campaign", "Новая кампания"):
        return
    await scene_changed
    var club := current_scene.find_child("campaign-club-identity", true, false) as Label
    if not check(club != null and club.text == "Aliso Molino", "The inland group was not selected."):
        return
    var initial := save()
    if not check(int(initial.get("FormatVersion", 0)) >= 27 and initial.get("Seasons", []).size() == 7, "Missing saved divisions."):
        return
    if not press("World & calendar", "Мир и календарь"):
        return
    var cities := current_scene.find_child("world-atlas-city-directory", true, false) as OptionButton
    var rule := current_scene.find_child("serrandia-division-rule", true, false) as Label
    if not check(cities != null and rule != null and rule.is_visible_in_tree(), "Missing local atlas or promotion rule."):
        return
    var station := current_scene.find_child("serrandia-station-276", true, false) as Button
    if not check(station != null and station.is_visible_in_tree(), "Missing keyboard-accessible Paso Teja station."):
        return
    station.pressed.emit()
    var distance := current_scene.find_child("serrandia-selected-line", true, false) as Label
    if not check(cities.text == "Paso Teja" and distance != null and "58" in distance.text, "The line diagram did not select the 58 km away destination."):
        return
    if not open_paso_trip(cities):
        return
    var journey := current_scene.find_child("serrandia-journey", true, false) as Label
    if not check(journey != null and journey.is_visible_in_tree() and "58" in journey.text and "Paso Teja" in journey.text,
        "The match ticket did not identify the 58 km journey to Paso Teja."):
        return
    if not await capture_regional("away-journey", journey):
        return
    if not press("Compare options in the Group Room  →", "Сравнить варианты в штабе  →"):
        return
    var rail_name := "Групповые билеты на поезд" if russian else "Group rail tickets"
    for btn in current_scene.find_children("*", "Button", true, false):
        if btn.is_visible_in_tree() and btn.toggle_mode and btn.text == rail_name:
            btn.button_pressed = true
            break
    var paid := false
    for btn in current_scene.find_children("*", "Button", true, false):
        if btn.is_visible_in_tree() and not btn.disabled and btn.text.begins_with("Оплатить " if russian else "Pay ") and rail_name in btn.text:
            btn.pressed.emit()
            paid = true
            break
    if not check(paid, "Failed to pay the fixture-specific rail quote."):
        return
    var after := save()
    var bookings: Array = after.get("MatchdayPlans", []).filter(func(item): return item["OrganizationId"] == initial["SelectedOrganizationId"] and item["OptionId"] == "away-rail")
    if not check(bookings.size() == 1 and is_equal_approx(float(bookings[0]["Cost"]), 81.84), "Paid rail receipt differs from the quoted group fare."):
        return
    if not press("World & calendar", "Мир и календарь") or not open_paso_trip(cities):
        return
    var amount := current_scene.find_child("matchday-net-paid", true, false) as Label
    if not check(amount != null and amount.text.replace(",", ".") == "81.84", "The paid ticket shows a different amount."):
        return
    if not await capture_regional("paid-ticket", amount):
        return
    print("Serrandia rail booking · 58 km · " + amount.text + " · " + str(bookings[0]["FixtureId"]))
    if not await check_paid_document(bookings[0]):
        return
    var movements: Array = []
    var arrived := false
    for round_index in range(24):
        if not press("To next fixture", "К матчу"):
            return
        if not arrived:
            var match_state := save()
            var ticket: Dictionary = match_state["MatchdayPlans"].filter(func(item): return item["Id"] == bookings[0]["Id"])[0]
            if ticket.get("Outcome") != null:
                if not press("Matchday", "День матча"): return
                var dispatch := current_scene.find_child("travel-departure-board", true, false) as Control
                var line := current_scene.find_child("travel-manifest-state", true, false) as Label
                if not check(dispatch != null and dispatch.get_meta("phase", "") == "Actual" and line != null and str(ticket["Outcome"]["AttendeeIds"].size()) in line.text, "Arrival board does not reflect the played train booking."): return
                if not await capture_regional("played-arrivals", line): return
                print("Verified actual away arrival · ", line.text)
                arrived = true
        if round_index >= 9 and round_index % 2 == 1:
            var advanced := save()
            movements = advanced.get("History", []).filter(func(item): return item["Type"] == "SerrandiaDivisionPlacesDecided")
            if not movements.is_empty():
                break
    if not check(arrived and movements.size() == 1, "Advancing the controlled club did not complete both regional divisions."):
        return
    if not press("Load", "Загрузить"):
        return
    for wait_frame in range(600):
        await process_frame
        if current_scene.find_child("campaign-loading", true, false) == null:
            break
    var loaded_text := "Кампания загружена." if russian else "Campaign loaded."
    var loaded := current_scene.find_children("*", "Label", true, false).any(func(item): return item.is_visible_in_tree() and item.text == loaded_text)
    if not check(loaded, "The asynchronous campaign load did not finish.") or not press("World & calendar", "Мир и календарь"):
        return
    var published := current_scene.find_child("serrandia-division-movement", true, false) as Label
    if not check(published != null and published.is_visible_in_tree() and not published.text.is_empty(), "Missing published division decision after reload."):
        return
    if not await capture_regional("division-decision", published):
        return
    var decision_date := current_scene.find_child("serrandia-division-date", true, false) as Label
    if not check(decision_date != null and not decision_date.text.is_empty(), "Missing season decision date."):
        return
    print("Serrandia rollover · " + decision_date.text + " · " + published.text)
    var year := current_scene.find_child("serrandia-season-year", true, false) as OptionButton
    if not check(year != null and year.item_count >= 2 and year.get_item_metadata(0) == "2027", "Missing historical regional season selector."): return
    year.select(1)
    year.item_selected.emit(1)
    await process_frame
    var tables := current_scene.find_child("serrandia-division-rosters", true, false)
    var outgoing := current_scene.find_child("serrandia-review-after-movement", true, false) as Label
    if not check(tables != null and tables.get_child_count() == 2 and outgoing != null and not outgoing.text.is_empty(), "Missing outgoing 2026 historic table and division decision."): return
    var inland := tables.get_child(1).find_children("*", "Label", true, false)
    if not check(inland.any(func(row): return "Paso Teja" in row.text) and inland.any(func(row): return "Aliso Molino" in row.text), "The founding inland roster was overwritten by promotion."): return
    if not await capture_regional("2026-final-tables", tables): return
    if not await capture_regional("2026-movement", outgoing): return
    var back := current_scene.find_child("serrandia-season-current", true, false) as Button
    if not check(back != null, "Missing return to current season."): return
    back.pressed.emit()
    print("2026 archived tables and recorded outgoing decision verified; returned to 2027.")
    print("SERRANDIA_PYRAMID_ROUTE_PASS: seven calendars, 58 km away ticket, paid rail receipt, regional rollover and saved division decision.")
    quit()


func check_paid_document(booking: Dictionary) -> bool:
    if not press("Ledger & archive", "Касса и архив"):
        return false
    var receipt := current_scene.find_child("cashbook-receipt", true, false) as Control
    var ticket := current_scene.find_child("ledger-open-paid-fixture", true, false) as Button
    var caption := current_scene.find_child("ledger-ticket-caption", true, false) as Label
    if not check(caption != null and caption.is_visible_in_tree() and "Paso Teja" in caption.text and ticket.is_visible_in_tree(),
        "The cashbook receipt is not attached to the paid away fixture."):
        return false
    if not await capture_regional("ledger", receipt):
        return false
    ticket.pressed.emit()
    await process_frame
    var link := current_scene.find_child("matchday-booking-record", true, false) as Button
    var expected := str(booking.get("ConfirmationHistoryId", "")).replace("-", "").to_lower()
    if not check(link != null and link.is_visible_in_tree() and link.get_meta("history_id", "") == expected,
        "The ticket must point to the booking's own confirmation."):
        return false
    link.grab_focus()
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    await process_frame
    var file := current_scene.find_child("archive-open-document", true, false) as Control
    if not check(file != null and file.is_visible_in_tree() and file.has_focus() and file.get_meta("history_id", "") == expected,
        "The keyboard action did not open the saved confirmation document."):
        return false
    return await capture_regional("archive", file)


func open_paso_trip(cities: OptionButton) -> bool:
    var stop := -1
    for i in cities.item_count:
        if cities.get_item_text(i) == "Paso Teja":
            stop = i
    if not check(stop >= 0, "Paso Teja station missing from the directory."):
        return false
    cities.select(stop)
    cities.item_selected.emit(stop)
    var trip := current_scene.find_child("world-atlas-own-trip", true, false) as Button
    if trip == null or not trip.is_visible_in_tree():
        trip = current_scene.find_child("world-atlas-fixture", true, false) as Button
    if not check(trip != null and not trip.disabled, "The away calendar could not open."):
        return false
    trip.pressed.emit()
    return true

func capture_regional(label: String, anchor: Control) -> bool:
    if DisplayServer.get_name() == "headless" or OS.get_environment("TERRACE_CAPTURE_DIR").is_empty():
        return true
    await process_frame
    var ancestor: Node = anchor.get_parent()
    while ancestor != null:
        if ancestor is ScrollContainer:
            (ancestor as ScrollContainer).ensure_control_visible(anchor)
        ancestor = ancestor.get_parent()
    return await capture("serrandia-" + label + ("-ru.png" if russian else "-en.png"))
