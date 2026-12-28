extends SceneTree

var snapshot_path: String
var russian: bool

func _initialize() -> void:
    run.call_deferred()

func require(condition: bool, message: String) -> bool:
    if not condition:
        printerr(message)
        quit(1)
    return condition

func press(english: String, translated: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == (translated if russian else english):
            button.pressed.emit()
            return true
    return require(false, "Campaign action unavailable: " + english)

func run() -> void:
    var isolated := "terrace-codex-start-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not require(snapshot_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(snapshot_path),
        "The start route could not isolate its save."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    if not require(menu == "res://StartScene.tscn" and change_scene_to_file(menu) == OK, "Startup scene is unavailable."):
        return
    await scene_changed
    var resume := current_scene.find_child("start-continue", true, false) as Button
    var create := current_scene.find_child("start-new", true, false) as Button
    var seed := current_scene.find_child("start-seed", true, false) as LineEdit
    var error := current_scene.find_child("start-error", true, false) as Label
    if not require(resume != null and create != null and seed != null and error != null and resume.disabled,
        "Expected the new campaign menu without a saved campaign."):
        return
    var format := current_scene.find_child("start-format", true, false) as OptionButton
    var description := current_scene.find_child("start-format-description", true, false) as Label
    format.select(format.get_item_index(3))
    format.item_selected.emit(format.selected)
    if not require(description != null and description.text.contains("Harbour Field"),
        "Selecting the Northern Circuit did not explain where the campaign starts."):
        return
    format.select(format.get_item_index(0))
    format.item_selected.emit(format.selected)
    seed.text = "2147483648"
    create.pressed.emit()
    if not require(error.visible and error.text.contains("2147483647"), "An out-of-range seed was accepted."):
        return
    var personal := current_scene.find_child("start-supporter", true, false) as Button
    seed.text = "invalid"
    personal.pressed.emit()
    if not require(error.visible and not FileAccess.file_exists(snapshot_path), "Personal start bypassed seed validation."):
        return
    seed.text = "-72"
    create.pressed.emit()
    await scene_changed
    if not press("+1 day", "+1 день") or not press("Save", "Сохранить"):
        return
    var snapshot := FileAccess.get_file_as_string(snapshot_path)
    var state: Variant = JSON.parse_string(snapshot)
    if not require(state is Dictionary and state.get("RandomSeed") == -72 and state.get("CurrentDate") == "2026-07-02",
        "The selected seed or the campaign date did not reach the save."):
        return

    change_scene_to_file(menu)
    await scene_changed
    resume = current_scene.find_child("start-continue", true, false)
    if not require(resume != null and resume.visible and not resume.disabled, "Continue was unavailable for a saved campaign."):
        return
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if not require(root.get_texture().get_image().save_png(destination.path_join("start-menu.png")) == OK,
            "The menu capture could not be saved."):
            return
    resume.pressed.emit()
    await scene_changed
    if not press("+1 day", "+1 день") or not press("Save", "Сохранить"):
        return
    snapshot = FileAccess.get_file_as_string(snapshot_path)
    state = JSON.parse_string(snapshot)
    if not require(state is Dictionary and state.get("RandomSeed") == -72 and state.get("CurrentDate") == "2026-07-03",
        "Continue did not resume the saved date and seed."):
        return

    change_scene_to_file(menu)
    await scene_changed
    create = current_scene.find_child("start-new", true, false)
    create.pressed.emit()
    await scene_changed
    if not press("Save", "Сохранить"):
        return
    var confirmation := current_scene.find_child("replace-campaign-save", true, false) as ConfirmationDialog
    if not require(confirmation != null and confirmation.visible and FileAccess.get_file_as_string(snapshot_path) == snapshot,
        "A new campaign tried to replace the previous save without confirmation."):
        return
    confirmation.get_cancel_button().pressed.emit()
    if not require(FileAccess.get_file_as_string(snapshot_path) == snapshot, "Cancel altered the previous save."):
        return
    if not press("Save", "Сохранить"):
        return
    confirmation.get_ok_button().pressed.emit()
    state = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    if not require(state is Dictionary and state.get("RandomSeed") != -72 and state.get("CurrentDate") == "2026-07-01",
        "Confirm did not save the new campaign."):
        return
    print("GODOT START PASS: seed validation, saved campaign continuation and explicit save replacement.")
    quit()
