extends SceneTree

var scene: Node
var russian: bool
var snapshot_path: String

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func press(english: String, translated: String) -> bool:
    var caption := translated if russian else english
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == caption:
            button.pressed.emit()
            return true
    fail("Community route button unavailable: " + caption)
    return false

func select_railway() -> bool:
    for picker in scene.find_children("*", "OptionButton", true, false):
        if picker.is_visible_in_tree() and picker.item_count == 2 and picker.get_item_text(0) == "North Stand Collective" and picker.get_item_text(1) == "Railway Terrace Group":
            picker.select(1)
            picker.item_selected.emit(1)
            return true
    fail("Railway Terrace was missing from the group selector.")
    return false

func select_event(events: ItemList, event_id: String) -> bool:
    for row in events.item_count:
        if str(events.get_item_metadata(row)) != event_id:
            continue
        events.select(row)
        events.item_selected.emit(row)
        return true
    fail("The paid gathering was missing from the archive.")
    return false

func run() -> void:
    var isolated := "terrace-codex-community-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("The community route could not isolate its save.")
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    for fixture_index in range(24):
        if not press("To next fixture", "К матчу"):
            return
    if not press("+7 days", "+7 дней") or not press("Save", "Сохранить") or not press("Load", "Загрузить"):
        return
    var state: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    if not state is Dictionary or state.get("Collectibles", []).size() < 2:
        fail("Expected separate artifacts from at least two NPC gatherings.")
        return
    var artifact: Dictionary = state["Collectibles"][0]
    var source_id: String = artifact["SourceEventId"]
    if not select_railway() or not press("Terrace Workshop", "Мастерская"):
        return
    var events := scene.find_child("community-event-archive", true, false) as ItemList
    var display := scene.find_child("community-collectibles", true, false) as ItemList
    var source := scene.find_child("community-collectible-source", true, false) as Label
    if events == null or display == null or source == null:
        fail("The workshop did not expose its archive and collection.")
        return
    if not select_event(events, source_id) or not press("Open the event memento  →", "Открыть памятный предмет  →"):
        return
    var selected := display.get_selected_items()
    if selected.size() != 1 or str(display.get_item_metadata(selected[0])) != artifact["Id"] or not source.text.contains(artifact["Description"]):
        fail("The event did not open its own artifact with the recorded provenance.")
        return
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        if not destination.is_absolute_path() or not DirAccess.dir_exists_absolute(destination):
            fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
            return
        for frame in range(3):
            await process_frame
        var viewport := display.get_parent().get_global_rect() as Rect2
        if not root.get_visible_rect().has_point(viewport.get_center()):
            fail("The archive link left the collection outside the visible window.")
            return
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(destination.path_join("community-archive.png")) != OK:
            fail("Could not save the community archive.")
            return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT COMMUNITY PASS: event completion and specific artifact provenance after reload.")
    quit()
