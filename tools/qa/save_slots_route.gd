extends SceneTree

var russian: bool
var slot_one: String
var slot_two: String
var slot_three: String

func _initialize() -> void:
    run.call_deferred()

func check(condition: bool, message: String) -> bool:
    if not condition:
        printerr(message)
        quit(1)
    return condition

func press(en: String, ru: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == (ru if russian else en):
            button.pressed.emit()
            return true
    return check(false, "Campaign action unavailable: " + en)

func pick_slot(number: int, occupied: bool, expect_summary := true) -> bool:
    var picker := current_scene.find_child("start-save-slot", true, false) as OptionButton
    var resume := current_scene.find_child("start-continue", true, false) as Button
    if not check(picker != null and picker.item_count == 3 and resume != null, "The startup menu did not offer three save slots."):
        return false
    var index := picker.get_item_index(number)
    if not check(index >= 0, "The requested save slot is missing."):
        return false
    picker.select(index)
    picker.item_selected.emit(index)
    if not check(resume.visible == occupied and resume.disabled != occupied, "Continue did not reflect the selected slot."):
        return false
    if not occupied:
        return true
    var description := current_scene.find_child("start-continue-saved", true, false) as Label
    if not check(description != null and description.visible, "The slot is missing its save detail."):
        return false
    var hint := picker.get_popup().get_item_tooltip(index)
    if not check(hint.contains("North Stand Collective")==expect_summary and picker.accessibility_description==hint,
        "Save picker preview or accessible name describes a different file."):return false
    return check(description.text.contains("North Stand Collective") == expect_summary,
        "The slot displayed the wrong summary for its current file.")


func prepare_new(seed: int) -> bool:
    var entry := current_scene.find_child("start-seed", true, false) as LineEdit
    if not check(entry != null, "The startup menu lost campaign options."):
        return false
    entry.text = str(seed)
    return press("New campaign", "Новая кампания")

func request_menu() -> ConfirmationDialog:
    var action := current_scene.find_child("campaign-main-menu", true, false) as Button
    if not check(action != null and action.is_visible_in_tree(), "The active campaign could not return to the menu."):
        return null
    action.pressed.emit()
    var dialog := current_scene.find_child("leave-campaign", true, false) as ConfirmationDialog
    if not check(dialog != null and dialog.visible, "Returning could abandon unsaved changes without confirmation."):
        return null
    return dialog

func snapshot_matches(path: String, seed: int, date: String) -> bool:
    var snapshot: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
    return snapshot is Dictionary and snapshot.get("RandomSeed") == seed and snapshot.get("CurrentDate") == date

func slot_survives_language_change(number: int) -> bool:
    var picker := current_scene.find_child("interface-language", true, false) as OptionButton
    if not check(picker != null, "The campaign language selector is unavailable."):
        return false
    var other := 0 if russian else 1
    picker.select(other)
    picker.item_selected.emit(other)
    await process_frame
    await process_frame
    if not check(current_scene.find_children("event-crew","VBoxContainer",true,false).size()==1,
        "Expected exactly one event crew after the first language change."):return false
    var preferences := ConfigFile.new()
    if not check(preferences.load("user://interface.cfg") == OK and preferences.get_value("campaign", "slot", 0) == number,
        "Changing language overwrote the last selected save slot."):
        return false
    picker = current_scene.find_child("interface-language", true, false)
    picker.select(1 - other)
    picker.item_selected.emit(1 - other)
    await process_frame
    await process_frame
    return check(current_scene.find_children("event-crew","VBoxContainer",true,false).size()==1,
        "Expected exactly one event crew after returning to the original language.")

func run() -> void:
    var isolated := "terrace-codex-save-slots-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    slot_one = ProjectSettings.globalize_path("user://campaign-save.json")
    slot_two = ProjectSettings.globalize_path("user://campaign-save-2.json")
    slot_three = ProjectSettings.globalize_path("user://campaign-save-3.json")
    if not check(slot_one.get_base_dir().get_file() == isolated and not FileAccess.file_exists(slot_one)
        and not FileAccess.file_exists(slot_two) and not FileAccess.file_exists(slot_three), "The save slots are not isolated."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    if not check(change_scene_to_file(menu) == OK, "Startup scene is unavailable."):
        return
    await scene_changed

    if not pick_slot(2, false) or not prepare_new(-41):
        return
    await scene_changed
    if not press("+1 day", "+1 день") or not press("Save", "Сохранить"):
        return
    if not check(snapshot_matches(slot_two, -41, "2026-07-02") and not FileAccess.file_exists(slot_one), "Saving to slot two altered the legacy slot."):
        return
    if not await slot_survives_language_change(2):
        return
    var active := current_scene
    var leave := request_menu()
    if leave == null:
        return
    leave.get_cancel_button().pressed.emit()
    if not check(current_scene == active, "Cancel abandoned the campaign."):
        return
    leave = request_menu()
    if leave == null:
        return
    leave.get_ok_button().pressed.emit()
    await scene_changed
    var selected := current_scene.find_child("start-save-slot", true, false) as OptionButton
    if not check(selected != null and selected.get_selected_id() == 2, "The last selected save slot was not remembered."):
        return

    if not pick_slot(3, false) or not prepare_new(42):
        return
    await scene_changed
    if not press("+7 days", "+7 дней") or not press("Save", "Сохранить"):
        return
    if not check(snapshot_matches(slot_three, 42, "2026-07-08") and snapshot_matches(slot_two, -41, "2026-07-02"),
        "Two saves did not stay distinct."):
        return
    leave = request_menu()
    if leave == null:
        return
    leave.get_ok_button().pressed.emit()
    await scene_changed

    var captures := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not pick_slot(2, true):
        return
    var description := current_scene.find_child("start-continue-saved", true, false) as Label
    if not check(description.text.contains("Red Stars — White Borough"), "The next fixture is missing from this slot."):
        return
    if not captures.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if not check(root.get_texture().get_image().save_png(captures.path_join("save-slots.png")) == OK, "The save selection could not be captured."):
            return
    var compressed := FileAccess.get_file_as_bytes(slot_two).compress(FileAccess.COMPRESSION_GZIP)
    var file := FileAccess.open(slot_two, FileAccess.WRITE)
    if not check(file != null and compressed.size() > 2 and compressed[0] == 0x1f and compressed[1] == 0x8b,
        "The compact slot fixture could not be created."):
        return
    file.store_buffer(compressed)
    file.close()
    if not pick_slot(3, true) or not pick_slot(2, true, false):
        return
    if not check(description.text.contains("Подробности кампании" if russian else "Campaign details"),
            "An absent or stale summary should not be presented as a failed load."):return
    if not press("Continue campaign", "Продолжить кампанию"):
        return
    await scene_changed
    if not press("+1 day", "+1 день") or not press("Save", "Сохранить"):
        return
    if not check(snapshot_matches(slot_two, -41, "2026-07-03") and snapshot_matches(slot_three, 42, "2026-07-08"),
        "Continue did not use the requested save slot."):
        return
    if not press("+1 day", "+1 день"):
        return
    file = FileAccess.open(slot_two, FileAccess.WRITE)
    if not check(file != null, "Could not create the damaged slot fixture."):
        return
    file.store_string('{"FormatVersion":1,"Organizations":null}')
    file.close()
    if not press("Load", "Загрузить"):
        return
    var status := current_scene.find_child("campaign-status", true, false) as Label
    if not check(status != null and status.text.begins_with("Не удалось загрузить" if russian else "Could not load"),
        "Loading a damaged slot did not display a localized failure."):
        return
    var damaged:=FileAccess.get_sha256(slot_two)
    if not check(status.get_meta("feedback","")=="Failed","Missing failure prefix"):return
    if not press("Save","Сохранить"):return
    var rescue:=current_scene.find_child("campaign-save-elsewhere",true,false) as Button
    for tick in 5:await process_frame
    if not check(status.get_meta("feedback","")=="Changed" and rescue and rescue.is_visible_in_tree() and
        "1" in rescue.text and root.get_visible_rect().encloses(rescue.get_global_rect()) and
        FileAccess.get_sha256(slot_two)==damaged and not FileAccess.file_exists(slot_one),"Conflict lost the original"):return
    if not captures.is_empty() and DisplayServer.get_name()!="headless":
        await RenderingServer.frame_post_draw
        if not check(root.get_texture().get_image().save_png(captures.path_join("01-recover.png"))==OK,"Capture"):return
    rescue.grab_focus()
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_SPACE
        event.pressed=down
        root.push_input(event)
        await process_frame
    if not check(not rescue.visible and status.get_meta("feedback","")=="Saved" and
        snapshot_matches(slot_one,-41,"2026-07-04") and FileAccess.get_sha256(slot_two)==damaged and
        snapshot_matches(slot_three,42,"2026-07-08"),"Fresh recovery lost the day or changed another slot"):return
    if not captures.is_empty() and DisplayServer.get_name()!="headless":
        await RenderingServer.frame_post_draw
        if not check(root.get_texture().get_image().save_png(captures.path_join("02-rescued.png"))==OK,"Capture"):return
    var large_save := FileAccess.get_file_as_string(slot_one)
    file = FileAccess.open(slot_one, FileAccess.WRITE)
    if not check(file != null, "Could not create the large slot fixture."):return
    file.store_string(large_save + " ".repeat(1024 * 1024))
    file.close()
    if not press("+1 day", "+1 день") or not press("Load", "Загрузить"):return
    if not check(current_scene.has_node("campaign-loading"), "Large slot loading did not start in the background."):
        return
    var deadline := Time.get_ticks_msec() + 5000
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec() < deadline:
        await process_frame
    if not check(not current_scene.has_node("campaign-loading") and status.get_meta("feedback","")=="Loaded" and status.text == ("Кампания загружена." if russian else "Campaign loaded."),
        "The background campaign did not become active."):
        return
    if not press("Save", "Сохранить") or not check(snapshot_matches(slot_one, -41, "2026-07-04"),
        "Background loading did not replace the active campaign with the saved date."):
        return
    leave = request_menu()
    if leave == null:
        return
    leave.get_ok_button().pressed.emit()
    await scene_changed

    if not pick_slot(1, true): return
    var state := current_scene.find_child("start-slot-state", true, false) as Label
    if not check(state != null and state.is_visible_in_tree() and state.text.begins_with(
        "Перед заменой" if russian else "A new campaign asks"), "A failed-load notice survived a successful save."):
        return
    if not prepare_new(77): return
    await scene_changed
    if not press("Save", "Сохранить"):
        return
    var replace := current_scene.find_child("replace-campaign-save", true, false) as ConfirmationDialog
    if not check(replace != null and replace.visible and snapshot_matches(slot_one, -41, "2026-07-04"),
        "Starting a new campaign overwrote the occupied slot."):
        return
    replace.get_ok_button().pressed.emit()
    if not check(snapshot_matches(slot_one, 77, "2026-07-01") and snapshot_matches(slot_three, 42, "2026-07-08")
        and FileAccess.get_sha256(slot_two)==damaged, "Replacement changed another slot."):
        return
    print("GODOT SLOTS PASS: separate campaign files, compact continue with stale summary, failed-load recovery, background loading, return confirmation and targeted replacement.")
    root.close_requested.emit()
