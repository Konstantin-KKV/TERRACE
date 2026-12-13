extends SceneTree
# Opens an isolated campaign and exercises the live Group Room, Matchday and archive.
# Optional: TERRACE_CAPTURE_DIR points to an existing absolute output directory.


var scene: Node
var snapshot_path: String
var destination: String
var russian := false

func caption(english: String, translated: String) -> String:
    return translated if russian else english

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func press(label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and (action_text == label or (label.ends_with("(") and button.text.begins_with(label))):
            if button.disabled:
                fail("Disabled button: " + label)
                return false
            button.pressed.emit()
            return true
    fail("Missing button: " + label)
    return false

func text_visible(fragment: String) -> bool:
    for kind in ["Label", "Button"]:
        for item in scene.find_children("*", kind, true, false):
            if item.is_visible_in_tree() and item.text.contains(fragment):
                return true
    return false

func heading_visible(title: String) -> bool:
    for label in scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text == title:
            return true
    return false

func capture(name: String) -> void:
    await process_frame
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return
    await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(destination.path_join(name + ".png")) != OK:
        fail("Capture failed: " + name)

func snapshot() -> Dictionary:
    if not press(caption("Save", "Сохранить")):
        return {}
    var payload := FileAccess.get_file_as_string(snapshot_path)
    var parsed: Variant = JSON.parse_string(payload)
    return parsed if parsed is Dictionary else {}

func choose_room_option(option_label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.toggle_mode and button.text == option_label and not button.disabled:
            button.button_pressed = true
            return true
    fail("Room option unavailable: " + option_label)
    return false

func run() -> void:
    destination = OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and (not destination.is_absolute_path() or not DirAccess.dir_exists_absolute(destination)):
        fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
        return
    var flags := OS.get_cmdline_user_args().has("flags")
    russian = OS.get_cmdline_user_args().has("russian")
    var isolated := "terrace-codex-native-design-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("Save destination failed isolation check.")
        return
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if russian:
        if not await switch_language(1, "RU"):
            return
    if not press(caption("Ledger & archive", "Касса и архив")):
        return
    var description: LineEdit
    for field in scene.find_children("*", "LineEdit", true, false):
        if field.is_visible_in_tree() and field.placeholder_text == caption("Spending purpose", "Назначение расхода"):
            description = field
            break
    if description == null:
        fail("Spending controls unavailable.")
        return
    var inputs := description.get_parent().find_children("*", "SpinBox", false, false)
    inputs[0].value = 790
    description.text = caption("Workshop rent and materials already paid (design playtest)", "Аренда мастерской и материалы")
    if not press(caption("Spend", "Оплатить")) or not press(caption("Group Room", "Штаб")):
        return
    if not text_visible("209") or not text_visible(caption("Coordinated flags", "Флаги по секторам")) or not text_visible(caption("Card stripes", "Полосы из карточек")) or not text_visible(caption("21 short", "не хватает 21")):
        fail("The open room does not show both real alternatives and their cash consequences.")
        return
    if not choose_room_option(caption("Coordinated flags", "Флаги по секторам") if flags else caption("Card stripes", "Полосы из карточек")):
        return
    await capture("01-open-room")
    if not press(caption("Pay 60 and confirm Coordinated flags", "Внести 60 и утвердить «Флаги по секторам»") if flags else caption("Pay 140 and confirm Card stripes", "Внести 140 и утвердить «Полосы из карточек»")):
        return
    if not text_visible("149" if flags else "69"):
        fail("The room did not refresh its balance.")
        return
    await capture("02-committed-room")
    if not press(caption("Matchday", "День матча")):
        return
    if not text_visible(caption("1 July 2026", "1 июля 2026")):
        fail("Expected the real payment date on the stadium plan.")
        return
    await capture("03-committed-ground")
    if heading_visible(caption("Bookings, partners and designs", "Бронь, партнёры и эскизы")) or not press(caption("Bookings, partners and designs for any fixture  →", "Бронь, партнёры и эскизы по матчам  →")):
        fail("Detailed booking controls should open on request.")
        return
    if not heading_visible(caption("Bookings, partners and designs", "Бронь, партнёры и эскизы")) or not press(caption("Back to the plan  →", "Назад к схеме  →")):
        fail("The player should be able to return from detailed booking controls.")
        return
    if not press(caption("Save", "Сохранить")) or not press(caption("Load", "Загрузить")) or not press(caption("To next fixture", "К матчу")):
        return
    var after := snapshot()
    var records: Array = after.get("Choreographies", [])
    if records.size() != 1 or records[0].get("Outcome") == null:
        fail("Exactly one recorded display and its outcome were expected.")
        return
    var display: Dictionary = records[0]
    var outcome: Dictionary = display["Outcome"]
    if outcome["Result"] != (2 if flags else 1) or outcome["OrganizerParticipantIds"].size() != 2 or outcome["PartnerParticipantIds"].size() != 0:
        fail("The display outcome did not match the selected route.")
        return
    await capture("04-outcome-ground")
    if not press(caption("Group Room", "Штаб")):
        return
    if not text_visible(caption("incomplete display", "неполное оформление") if not flags else caption("complete display", "полное оформление")):
        fail("The room did not carry the match outcome forwards.")
        return
    await capture("05-next-decision-room")
    if flags:
        if not choose_room_option(caption("Group rail tickets", "Групповые билеты на поезд")) or not press(caption("Pay 90 and book Group rail tickets", "Оплатить 90 и забронировать «Групповые билеты на поезд»")):
            return
        var boarded := snapshot()
        if boarded.get("Organizations", []).is_empty() or boarded["Organizations"][0]["Cash"] != 59:
            fail("Rail booking should leave 59 units.")
            return
    elif not text_visible(caption("21 short", "не хватает 21")):
        fail("The rail shortfall is missing.")
        return
    if not press(caption("Ledger & archive", "Касса и архив")) or not filter_archive(flags):
        return
    await capture("06-filtered-archive")
    if not verify_archive(flags):
        return
    if russian and not await verify_language_roundtrip():
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("NATIVE DESIGN PASS: open choice, actual payment date, save and reload, recorded attendance, and the next away decision. Flags route: ", flags, "; locale: ", ("RU" if russian else "EN"))
    quit()

func switch_language(index: int, code: String) -> bool:
    var language := scene.find_child("interface-language", true, false) as OptionButton
    if language == null or language.get_item_text(index) != code:
        fail("Missing interface language: " + code)
        return false
    language.select(index)
    language.item_selected.emit(index)
    await process_frame
    await process_frame
    var preferences := ConfigFile.new()
    if preferences.load("user://interface.cfg") != OK or preferences.get_value("interface", "language") != code.to_lower():
        fail("The selected interface language was not saved.")
        return false
    return true

func verify_language_roundtrip() -> bool:
    var previous := snapshot()
    if previous.is_empty() or not await switch_language(0, "EN"):
        return false
    russian = false
    if not text_visible("MATCHDAY") or snapshot() != previous:
        fail("Switching language changed the ongoing campaign.")
        return false
    if not await switch_language(1, "RU"):
        return false
    russian = true
    scene.queue_free()
    await process_frame
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not text_visible("КАССА И АРХИВ") or not press("Загрузить") or snapshot() != previous:
        fail("The saved language or campaign did not survive re-opening the game.")
        return false
    return true

func filter_archive(flags: bool) -> bool:
    for field in scene.find_children("*", "LineEdit", true, false):
        if not field.is_visible_in_tree() or field.name != "archive-search":
            continue
        field.text = "record-does-not-exist"
        field.text_changed.emit(field.text)
        if text_visible(caption("Open the fixture record", "Открыть запись матча")):
            fail("An empty archive search kept a stale fixture link.")
            return false
        field.text = caption("confirmed the choreography ", "подтверждено оформление «") + (caption("Coordinated flags", "Флаги по секторам") if flags else caption("Card stripes", "Полосы из карточек"))
        field.text_changed.emit(field.text)
        if text_visible(caption("Showing 1 of ", "Найдено: 1 из ")) and text_visible(caption("Open the fixture record", "Открыть запись матча")):
            return true
        fail("The archive filter did not isolate the paid display.")
        return false
    fail("The archive search field was missing.")
    return false

func verify_archive(flags: bool) -> bool:
    var layout := caption("Coordinated flags", "Флаги по секторам") if flags else caption("Card stripes", "Полосы из карточек")
    for list in scene.find_children("*", "ItemList", true, false):
        if not list.is_visible_in_tree():
            continue
        for index in list.item_count:
            if list.get_item_text(index).contains(caption("confirmed the choreography ", "подтверждено оформление «") + layout):
                list.select(index)
                list.item_selected.emit(index)
                if not press(caption("Open the fixture record  →", "Открыть запись матча  →")):
                    return false
                if text_visible(caption("2 took part · minimum 2", "Участвовали 2 · минимум 2") if flags else caption("2 took part · minimum 4", "Участвовали 2 · минимум 4")):
                    return true
                fail("The archive opened the wrong fixture outcome.")
                return false
    fail("The confirmed display was missing from the archive.")
    return false
