extends SceneTree
# Opens each register from its campaign workspace, writes a real issue, and files a tier based on played fixtures.
var scene: Node
var russian: bool
var destination: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> void:
    push_error(reason)
    quit(1)

func choose(english: String, translated: String) -> String:
    return translated if russian else english

func button(label: String, named := false) -> Button:
    for candidate in scene.find_children("*", "Button", true, false):
        var value := str(candidate.name) if named else str(candidate.text)
        if candidate.is_visible_in_tree() and not candidate.disabled and value == label:
            return candidate
    return null

func press(label: String, named := false) -> bool:
    var action := button(label, named)
    if action == null:
        fail("Missing register action: " + label)
        return false
    action.pressed.emit()
    await process_frame
    await process_frame
    return true

func shot(name: String, anchor: Control) -> bool:
    if anchor == null or not anchor.is_visible_in_tree():
        fail("Unreachable register: " + name)
        return false
    var parent := anchor.get_parent()
    while parent != null and not parent is ScrollContainer:
        parent = parent.get_parent()
    if parent is ScrollContainer:
        var scroller := parent as ScrollContainer
        scroller.scroll_vertical += roundi(anchor.global_position.y - scroller.global_position.y)
    await process_frame
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return true
    if not DirAccess.dir_exists_absolute(destination):
        fail("Capture folder is unavailable.")
        return false
    await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(destination.path_join(name + ".png")) != OK:
        fail("Screenshot failed: " + name)
        return false
    return true

func run() -> void:
    var isolated := "terrace-codex-folios-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    russian = OS.get_cmdline_user_args().has("--language=ru")
    destination = OS.get_environment("TERRACE_CAPTURE_DIR")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not await press("nav-culture", true):
        return
    var workshop := scene.find_child("workshop-tabs", true, false) as TabContainer
    workshop.current_tab = 3
    await process_frame
    var title := scene.find_child("fanzine-title", true, false) as LineEdit
    var text := scene.find_child("fanzine-text", true, false) as TextEdit
    title.text = choose("The last carriage", "Последний вагон")
    title.text_changed.emit(title.text)
    text.text = choose("From the terrace the roofs of the station are just visible. This issue is for the regulars who take the afternoon train and for anyone looking for our stand for the first time.\n\nFor the return trip we have left a page in the issue for notes. Keep the ticket with your copy and bring both to the next gathering.",
        "С верхнего ряда видны крыши вокзала. Этот выпуск для тех, кто ездит на дневной электричке, и для всех, кто впервые ищет наш сектор. В редакцию принесли старый билет и несколько строк о дороге до стадиона.\n\nДля обратной поездки мы оставили место под заметки. Вложите билет в свой экземпляр и принесите его на следующую встречу.")
    text.text_changed.emit()
    var editors := scene.find_child("fanzine-byline", true, false) as OptionButton
    editors.select(1)
    editors.item_selected.emit(1)
    if not await shot("publication-proof", scene.find_child("fanzine-proof", true, false)):
        return
    if not await press("fanzine-print", true) or not await shot("printed-publication", scene.find_child("fanzine-reader", true, false)):
        return
    if not await press("nav-group", true):
        return
    var register := scene.find_child("group-register", true, false) as FoldableContainer
    register.folded = false
    await process_frame
    await process_frame
    var filed := scene.find_child("group-register-sheet", true, false)
    if filed.get_child_count() == 0:
        fail("Opening the active charter did not populate its identity.")
        return
    if not await shot("group-identity", register) or not await press("group-register-page-1", true):
        return
    var members := scene.find_child("group-register-members", true, false) as ItemList
    if members == null or members.item_count < 2:
        fail("Expected the pilot group's active members.")
        return
    if not await shot("membership-register", register):
        return
    members.select(1)
    members.item_selected.emit(1)
    if not await shot("member-face-sheet", register) or not await press("group-register-page-2", true):
        return
    if not await shot("group-inventory", register):
        return
    for turn in range(3):
        if not await press(choose("To next fixture", "К матчу")):
            return
    if not await press("nav-culture", true):
        return
    var board := scene.find_child("tier-board", true, false) as Control
    if board == null or board.is_visible_in_tree():
        fail("The tier board must be filed separately from the design canvas.")
        return
    if not await press("read-programme", true): return
    var first := scene.find_child("collection-choose-event", true, false) as Button
    var programme := scene.find_child("community-programme-kind", true, false) as OptionButton
    if first != null and first.is_visible_in_tree():
        if not await press("collection-choose-event", true): return
        if programme == null or not programme.has_focus():
            fail("Empty collection did not lead to the event selector.")
            return
    if not await press("read-ranking", true): return
    if not board.is_visible_in_tree():
        fail("The tier board was not available through the workshop.")
        return
    var kind := scene.find_child("tier-board-kind", true, false) as OptionButton
    kind.select(1)
    kind.item_selected.emit(1)
    var entries := scene.find_child("tier-board-entries", true, false) as ItemList
    var tier := scene.find_child("tier-board-choice", true, false) as OptionButton
    if entries.item_count < 1:
        fail("Played fixtures did not reach the tier board.")
        return
    entries.select(0)
    entries.item_selected.emit(0)
    tier.select(2)
    tier.item_selected.emit(2)
    if not await press("tier-board-save", true) or not await shot("tier-board", board):
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT GROUP FOLIOS PASS: signed issue, charter, membership dossier, holdings and recorded tier.")
    quit()
