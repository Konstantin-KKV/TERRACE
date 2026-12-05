extends SceneTree
# One supporter performs real scoped member actions without ever entering organization mode.
var scene: Node
var russian: bool
var path: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> void:
    push_error(reason)
    quit(1)

func choose(english: String, translated: String) -> String:
    return translated if russian else english

func press(value: String, by_name := false) -> bool:
    for b in scene.find_children("*", "Button", true, false):
        var label := str(b.name) if by_name else str(b.text)
        if b.is_visible_in_tree() and not b.disabled and label == value:
            b.pressed.emit()
            await process_frame
            await process_frame
            return true
    fail("Unreachable personal command: " + value)
    return false

func select_kind(index: int) -> void:
    var node := scene.find_child("career-duty-kind", true, false) as OptionButton
    node.select(index)
    node.item_selected.emit(index)

func capture(label: String, anchor: Control) -> bool:
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if destination.is_empty() or DisplayServer.get_name() == "headless": return true
    if anchor == null or not anchor.is_visible_in_tree(): fail("Missing screenshot action " + label); return false
    await process_frame
    await process_frame
    var parent := anchor.get_parent()
    while parent != null and not parent is ScrollContainer:
        parent = parent.get_parent()
    if parent is ScrollContainer:
        var fold := scene.find_child("career-duties", true, false) as Control
        if fold != null:
            parent.scroll_vertical += roundi(fold.get_global_rect().position.y - parent.get_global_rect().position.y - 95)
        await process_frame
        parent.ensure_control_visible(anchor)
    await process_frame
    await process_frame
    await RenderingServer.frame_post_draw
    if not root.get_visible_rect().has_point(anchor.get_global_rect().get_center()):
        fail("Career action remained outside viewport: " + label); return false
    var name := "%s-%s.png" % [label, choose("en", "ru")]
    if root.get_texture().get_image().save_png(destination.path_join(name)) != OK:
        fail("Cannot capture " + name); return false
    return true

func run() -> void:
    var isolated := "terrace-codex-career-duties-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    path = ProjectSettings.globalize_path("user://campaign-save.json")
    russian = OS.get_cmdline_user_args().has("--language=ru")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not await press(choose("Personal career", "Личная карьера")): return
    var candidates := scene.find_child("career-candidate", true, false) as OptionButton
    var found := false
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Elena Sokolova"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            found = true
            break
    if not found: fail("Missing common career supporter."); return
    await process_frame
    if not await press(choose("Begin as Elena Sokolova", "Начать за: Elena Sokolova")): return
    var duties := scene.find_child("career-duties", true, false) as FoldableContainer
    duties.folded = false
    duties.folding_changed.emit(false)
    await process_frame
    select_kind(1)
    var title := scene.find_child("career-duty-title", true, false) as LineEdit
    var copy := scene.find_child("career-duty-copy", true, false) as TextEdit
    if title == null or copy == null: fail("Member cannot edit a group fanzine."); return
    title.text = choose("Railway notebook", "Тетрадь у путей")
    title.text_changed.emit(title.text)
    copy.text = choose("Notes from our stand.", "Записки с трибуны.")
    copy.text_changed.emit()
    if not await capture("signed-edition", scene.find_child("career-duty-print", true, false)): return
    if not await press("career-duty-print", true): return
    select_kind(2)
    if not await press("career-duty-club-funded-materials", true): return
    for day in 3:
        if not await press("act-Study", true) or not await press(choose("+1 day", "+1 день")): return
    select_kind(0)
    if not await capture("group-travel", scene.find_child("career-duty-away-rail", true, false)): return
    if not await press("career-duty-away-rail", true): return
    if not await press(choose("+7 days", "+7 дней")): return
    select_kind(4)
    if not await capture("council-ballot", scene.find_child("career-duty-vote-For", true, false)): return
    if not await press("career-duty-vote-For", true): return
    var vote_count := 1
    if scene.find_child("career-duty-vote-Against", true, false) != null:
        if not await press(choose("+7 days", "+7 дней")): return
        select_kind(4)
        if not await press("career-duty-vote-Against", true): return
        vote_count += 1
    if not await capture("council-result", scene.find_child("career-ballot-receipt", true, false)): return
    if not await press(choose("Save", "Сохранить")) or not await press(choose("Load", "Загрузить")): return
    var save: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    var career: Dictionary = save.get("PersonalCareer", {})
    var filed: Array = career.get("Duties", [])
    if not career.get("IsPersonalMode", false) or filed.size() != 3 + vote_count or save.get("FormatVersion") != 28:
        fail("The four duty receipts did not survive reloading in personal mode."); return
    if filed[3].get("Ballot", {}).get("For", 0) < 1:
        fail("The supporter's vote is absent from the recorded tally."); return
    if save.get("FanzineIssues", []).size() != 1 or save.get("PolicyDisputes", []).is_empty():
        fail("Expected the real publication and council file."); return
    var own_trip := false
    for plan in save.get("MatchdayPlans", []):
        if str(plan.get("Id")) == str(filed[2].get("Subject")):
            own_trip = true
    if save.get("PolicyDisputes", [])[0].get("SettledOn") == null:
        fail("The native member vote did not settle the real group question."); return
    print("Native career result: %d ballots; final tally %s" % [vote_count, JSON.stringify(filed.back().get("Ballot", {}))])
    if not own_trip: fail("The recorded duty did not point to the paid group booking."); return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT CAREER DUTIES PASS: member published, tabled and voted on a motion and arranged travel in personal mode.")
    quit()
