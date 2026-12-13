extends SceneTree

var russian: bool
var snapshot_path: String

func _initialize() -> void:
    run.call_deferred()

func check(condition: bool, message: String) -> bool:
    if not condition:
        printerr(message)
        quit(1)
    return condition

func press(en: String, ru: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == (ru if russian else en):
            button.pressed.emit()
            return true
    return check(false, "Campaign action unavailable: " + en)

func save_and_read() -> Dictionary:
    if not press("Save", "Сохранить"):
        return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    return data if data is Dictionary else {}

func run() -> void:
    var isolated := "terrace-codex-operations-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(snapshot_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(snapshot_path),
        "The operations route could not isolate its save."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    if not check(change_scene_to_file(menu) == OK, "Startup scene is unavailable."):
        return
    await scene_changed
    var format := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(format != null and format.item_count > 1, "The expanded mode is unavailable."):
        return
    format.select(1)
    if not press("New campaign", "Новая кампания"):
        return
    await scene_changed

    var payment: Dictionary = {}
    for season in range(15):
        for round_number in range(6):
            if not press("To next fixture", "К матчу"):
                return
        var saved := save_and_read()
        if saved.is_empty():
            return
        for entry in saved.get("Transactions", []):
            if entry["Category"] == "Organization operations":
                payment = entry
                break
        if not payment.is_empty():
            break
    if not check(not payment.is_empty() and payment["Amount"] < 0, "No large group paid operating costs in the simulated campaign."):
        return

    var groups := current_scene.find_child("campaign-group", true, false) as OptionButton
    if not check(groups != null, "The organization selector is unavailable."):
        return
    for index in groups.item_count:
        if str(groups.get_item_metadata(index)) == payment["Source"]:
            groups.select(index)
            groups.item_selected.emit(index)
            break
    if not check(str(groups.get_item_metadata(groups.selected)) == payment["Source"], "The paying group could not be selected."):
        return
    if not press("Save", "Сохранить") or not press("Load", "Загрузить") or not press("Ledger & archive", "Касса и архив"):
        return

    var projection := current_scene.find_child("budget-projection", true, false) as Label
    var costs := "текущие расходы" if russian else "operating costs"
    if not check(projection != null and projection.is_visible_in_tree() and projection.text.contains(costs) and not projection.tooltip_text.is_empty(),
        "The localized budget did not explain how recurring operating costs affect the dues retained."):
        return
    var saved := save_and_read()
    var reloaded := false
    for transaction in saved.get("Transactions", []):
        if transaction["Id"] == payment["Id"] and transaction["Amount"] == payment["Amount"]:
            reloaded = true
            break
    if not check(reloaded, "The actual operating payment was lost after reload."):
        return
    var captures := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not captures.is_empty() and DisplayServer.get_name() != "headless":
        var viewport: Node = projection.get_parent()
        while viewport != null and not viewport is ScrollContainer:
            viewport = viewport.get_parent()
        if viewport is ScrollContainer:
            await process_frame
            viewport.ensure_control_visible(projection)
        await process_frame
        await RenderingServer.frame_post_draw
        if not check(root.get_texture().get_image().save_png(captures.path_join("operations-budget.png")) == OK,
            "The budget projection could not be captured."):
            return
    print("GODOT OPERATIONS PASS: actual monthly expense and localized cash forecast after reload.")
    quit()
