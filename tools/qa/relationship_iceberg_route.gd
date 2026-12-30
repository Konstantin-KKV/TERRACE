extends SceneTree

var scene: Node
var russian: bool
var snapshot_path: String
var capture_dir: String

const LEARNT := "the group is shorter of money than it says"
const PRIVATE_RESERVE := "pledged 700 units"

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func caption(english: String, translated: String) -> String:
    return translated if russian else english

func press(prefix: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text.begins_with(prefix):
            button.pressed.emit()
            return true
    fail("Iceberg route button unavailable: " + prefix)
    return false

func shows(fragment: String) -> bool:
    for label in scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(fragment):
            return true
    for list in scene.find_children("*", "ItemList", true, false):
        if not list.is_visible_in_tree():
            continue
        for row in list.item_count:
            if list.get_item_text(row).contains(fragment):
                return true
    return false

func snapshot() -> Dictionary:
    if not press(caption("Save", "Сохранить")):
        return {}
    var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    return parsed if parsed is Dictionary else {}

func capture(name: String) -> bool:
    if capture_dir.is_empty() or DisplayServer.get_name() == "headless":
        return true
    if not capture_dir.is_absolute_path() or not DirAccess.dir_exists_absolute(capture_dir):
        fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
        return false
    await process_frame
    await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png")) != OK:
        fail("Could not save " + name)
        return false
    return true

func select_railway() -> bool:
    for chooser in scene.find_children("*", "OptionButton", true, false):
        if not chooser.is_visible_in_tree() or chooser.item_count != 2:
            continue
        if chooser.get_item_text(0) == ("Северная трибуна" if russian else "North Stand Collective") and chooser.get_item_text(1) == ("Железнодорожная трибуна" if russian else "Railway Terrace Group"):
            chooser.select(1)
            chooser.item_selected.emit(1)
            return true
    fail("The organization chooser did not list Railway Terrace.")
    return false

func open_iceberg() -> bool:
    var link := scene.find_child("nav-relationships", true, false) as Button
    if link == null or not link.is_visible_in_tree() or link.disabled:
        fail("Relationships destination unavailable")
        return false
    link.pressed.emit()
    return true

func run() -> void:
    var isolated := "terrace-codex-iceberg-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("The Iceberg route could not isolate its save.")
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    capture_dir = OS.get_environment("TERRACE_CAPTURE_DIR")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not open_iceberg():
        return
    var learnt := caption(LEARNT, "меньше, чем она говорит")
    var tier := scene.find_child("relationship-tier", true, false) as Label
    if tier == null or not tier.text.begins_with("C") or shows(LEARNT) or shows(learnt) or shows(PRIVATE_RESERVE):
        fail("The initial observer saw a concealed lead or private facts.")
        return
    if not press(caption("Make discreet inquiries", "Навести справки")):
        return
    if not tier.text.begins_with("C") or not shows(learnt) or not shows("[Unconfirmed]" if not russian else "[Не проверено]") or shows(PRIVATE_RESERVE):
        fail("Inquiry did not surface exactly the unconfirmed lead.")
        return
    if not await capture("iceberg-unconfirmed"):
        return
    if not press(caption("Check with a second source", "Проверить у второго источника")):
        return
    var corroborated := caption("[Credible]", "[Подкреплено]")
    var basis := scene.find_child("relationship-basis", true, false) as Label
    if not tier.text.begins_with("D") or not shows(corroborated) or shows(PRIVATE_RESERVE) or basis == null or basis.text.contains(LEARNT):
        fail("Independent corroboration did not preserve the observer boundary.")
        return
    var saved := snapshot()
    if saved.get("KnowledgeClaims", []).size() != 1 or saved["KnowledgeClaims"][0]["Evidence"].size() != 2:
        fail("The save did not retain both sources of the claim.")
        return
    if saved["Organizations"][0]["Cash"] != 950:
        fail("The visible inquiry and second check did not cost 30 and 20 units.")
        return
    if not press(caption("Load", "Загрузить")) or not open_iceberg() or not shows(corroborated):
        fail("The relationship evidence did not survive reloading.")
        return
    var filter := scene.find_child("relationship-claim-confidence", true, false) as OptionButton
    var search := scene.find_child("relationship-claim-search", true, false) as LineEdit
    if filter == null or search == null:
        fail("The relationship filters are unavailable.")
        return
    filter.select(1)
    filter.item_selected.emit(1)
    if shows(learnt) or shows(corroborated):
        fail("The confidence filter exposed a claim outside its status or kept its detail visible.")
        return
    filter.select(0)
    filter.item_selected.emit(0)
    search.text = "no matching subject"
    search.text_changed.emit(search.text)
    if shows(learnt) or shows(corroborated):
        fail("Searching an unmatched term showed evidence or a stale detail.")
        return
    search.text = "денег" if russian else "money"
    search.text_changed.emit(search.text)
    if not shows(corroborated):
        fail("The search did not restore the known translated claim.")
        return
    if not shows(caption("Last checked", "Последняя проверка")) or not shows(caption("Independent source", "Независимый источник")):
        fail("The corroborated claim did not show a verification date and source type.")
        return
    if not await capture("iceberg-corroborated"):
        return
    var network := scene.find_child("relationship-network", true, false) as FoldableContainer
    var graph := scene.find_child("relationship-network-chart", true, false) as Control
    var list_mode := scene.find_child("relationship-network-list-mode", true, false) as CheckButton
    var list := scene.find_child("relationship-network-known-list", true, false) as ItemList
    var group_filter := scene.find_child("relationship-network-search", true, false) as LineEdit
    if network == null or graph == null or list_mode == null or list == null or group_filter == null:
        fail("The relationship graph and its list mode were unavailable.")
        return
    if network.folded:
        fail("The relationship graph was hidden when entering the workspace.")
        return
    await process_frame
    if not graph.is_visible_in_tree() or not await capture("iceberg-network"):
        return
    # Open the actually reported layer on the chart, ahead of the public record.
    graph.grab_focus()
    for code in [KEY_END, KEY_ENTER]:
        for is_down in [true, false]:
            var event := InputEventKey.new()
            event.keycode = code
            event.pressed = is_down
            root.push_input(event)
            await process_frame
    var source := scene.find_child("relationship-claim-source", true, false) as Label
    if not source or not source.is_visible_in_tree() or not source.text.contains("2026"):
        fail("The selected report lost its observer-visible dated source."); return
    var target := str(list.get_item_metadata(0))
    var depth := scene.find_child("relationship-network-depth", true, false) as OptionButton
    var report: Rect2 = graph.call("ConnectionBounds", target)
    if int(graph.call("IndexedDepthCount", 0)) != 1 or int(graph.call("IndexedDepthCount", 2)) != 1:
        fail("One contact with two kinds of evidence must count once in each relevant band."); return
    if not report.has_area() or not graph.get_tooltip(report.get_center()).ends_with(depth.get_item_text(3)):
        fail("The report tooltip showed the public layer of the same contact."); return
    if not await capture("iceberg-report-source"): return
    list_mode.button_pressed = true
    if not list.visible or list.item_count != 1 or not list.get_item_text(0).contains(("Железнодорожная трибуна" if russian else "Railway Terrace Group")):
        fail("The graph and its accessible list did not expose the known shared stand.")
        return
    group_filter.text = "Nonexistent connection"
    group_filter.text_changed.emit(group_filter.text)
    if list.item_count != 0:
        fail("The known network kept a filtered connection.")
        return
    group_filter.text = ""
    group_filter.text_changed.emit("")
    if list.item_count != 1:
        fail("The known network did not restore its filtered connection.")
        return
    list.item_activated.emit(0)
    if not press(caption("Hold an open meeting", "Провести открытую встречу")):
        return
    var request := scene.find_child("relationship-request", true, false) as Button
    var administration := scene.find_child("assembly-administration", true, false) as FoldableContainer
    if request == null or not request.is_visible_in_tree() or administration == null or not administration.folded:
        fail("The meeting did not offer a decision from the relationship file with assembly records still closed.")
        return
    var title := request.text.get_slice(" · ", 1)
    if not press(request.text):
        return
    await process_frame
    var agenda := scene.find_child("assembly-agenda-list", true, false) as ItemList
    if agenda == null or administration.folded or not agenda.is_visible_in_tree() or root.gui_get_focus_owner() != agenda:
        fail("Opening a relationship decision did not disclose and focus the assembly agenda.")
        return
    var selected := agenda.get_selected_items()
    if title.is_empty() or selected.size() != 1 or not agenda.get_item_text(selected[0]).ends_with(title):
        fail("The assembly did not select the decision from the relationship file.")
        return
    if not open_iceberg() or not select_railway():
        return
    if shows(LEARNT) or shows(learnt) or shows(corroborated):
        fail("A claim leaked into another organization's Iceberg.")
        return
    if list.item_count != 1 or not list.get_item_text(0).contains(("Северная трибуна" if russian else "North Stand Collective")):
        fail("The network still used the previous observer.")
        return
    if int(graph.call("IndexedDepthCount", 2)) > 0 or int(graph.call("IndexedDepthCount", 0)) != 1:
        fail("Private source counts crossed observer boundaries."); return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT ICEBERG PASS: inquiry, corroboration, payment, reload, claim filters, network list, decision deep link and observer switch.")
    quit()
