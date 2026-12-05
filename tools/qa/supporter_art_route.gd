extends SceneTree

var scene: Node
var russian: bool
var captures: String

func _initialize() -> void:
    run.call_deferred()

func local(en: String, ru: String) -> String:
    return ru if russian else en

func fail(reason: String) -> bool:
    push_error(reason)
    quit(1)
    return false

func click(label: String, by_name := false) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and (str(button.name) if by_name else str(button.text)) == label:
            button.pressed.emit()
            await process_frame
            await process_frame
            return true
    return fail("Missing playable action " + label)

func shot(file: String, id: String) -> bool:
    var anchor := scene.find_child(id, true, false) as Control
    if anchor == null or not anchor.is_visible_in_tree():
        return fail("Missing playable view " + id)
    await process_frame
    var parent := anchor.get_parent()
    while parent != null and not parent is ScrollContainer:
        parent = parent.get_parent()
    if parent is ScrollContainer:
        parent.scroll_vertical += roundi(anchor.global_position.y - parent.global_position.y - 5)
    await process_frame
    await process_frame
    if not captures.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(captures.path_join(file + ".png")) != OK:
            return fail("Could not save " + file)
    return true

func run() -> void:
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", "terrace-codex-art-" + str(OS.get_process_id()))
    russian = OS.get_cmdline_user_args().has("--language=ru")
    captures = OS.get_environment("TERRACE_CAPTURE_DIR")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not await click(local("Personal career", "Личная карьера")): return
    if not await shot("01-career-chooser", "career-chooser-jacket"): return
    var candidates := scene.find_child("career-candidate", true, false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Elena Sokolova"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    await process_frame
    if not await click(local("Begin as Elena Sokolova", "Начать за: Elena Sokolova")): return
    if not await shot("02-career-journal", "career-journal-cover"): return
    if not await click(local("Organization mode", "Режим группы")): return
    if not await click(local("Terrace Workshop", "Мастерская")): return
    var tabs := scene.find_child("workshop-tabs", true, false) as TabContainer
    tabs.current_tab = 3
    await process_frame
    var title := scene.find_child("fanzine-title", true, false) as LineEdit
    var body := scene.find_child("fanzine-text", true, false) as TextEdit
    title.text = local("The last carriage", "Последний вагон")
    title.text_changed.emit(title.text)
    body.text = local("The station roof is just visible from our row. We left a page for notes on the return train.", "С верхнего ряда видно крышу вокзала. Оставили страницу под заметки для тех, кто возвращается вечерней электричкой.")
    body.text_changed.emit()
    if not await shot("03-fanzine-proof", "fanzine-proof"): return
    if not await click("fanzine-print", true): return
    if not await shot("04-printed-issue", "fanzine-reader"): return
    if not await click(local("Relationships", "Отношения")): return
    if not await shot("05-iceberg", "relationship-network"): return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT SUPPORTER ART PASS")
    quit()
