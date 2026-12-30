extends SceneTree

var ru: bool
var captures: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> void:
    printerr("Late-career route: " + reason)
    quit(1)

func click_at(control: Control, point: Vector2) -> void:
    var at := control.get_global_transform_with_canvas() * point
    var hover := InputEventMouseMotion.new()
    hover.position = at
    hover.global_position = at
    root.push_input(hover, true)
    # Dispatch one tap as a pair so unrelated desktop motion cannot turn it into a drag.
    for down in [true, false]:
        var mouse := InputEventMouseButton.new()
        mouse.position = at
        mouse.global_position = at
        mouse.button_index = MOUSE_BUTTON_LEFT
        mouse.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        mouse.pressed = down
        root.push_input(mouse, true)
    await process_frame
    await process_frame

func key(code: Key) -> void:
    var event := InputEventKey.new()
    event.keycode = code
    event.pressed = true
    root.push_input(event)
    await process_frame
    event.pressed = false
    root.push_input(event)
    await process_frame

func type_into(edit: LineEdit, value: String) -> void:
    edit.grab_focus()
    edit.select_all()
    for letter in value:
        var event := InputEventKey.new()
        event.pressed = true
        event.keycode = OS.find_keycode_from_string(letter)
        event.unicode = letter.unicode_at(0)
        root.push_input(event)
        event.pressed = false
        root.push_input(event)
    await process_frame

func snap(name: String) -> void:
    if captures.is_empty():
        return
    await process_frame
    await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(captures.path_join(name + ".png")) != OK:
        fail("Could not save " + name)

func navigate(title: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and action_text == title:
            button.grab_focus()
            await key(KEY_ENTER)
            return true
    fail("Missing navigation: " + title)
    return false

func run() -> void:
    var args := OS.get_cmdline_user_args()
    var slot := OS.get_environment("TERRACE_QA_DENSE_SLOT")
    captures = OS.get_environment("TERRACE_CAPTURE_DIR")
    ru = args.has("--language=ru")
    var user_dir := "terrace-late-navigation-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", user_dir)
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    DirAccess.make_dir_recursive_absolute(path.get_base_dir())
    if not slot.is_absolute_path() or path.get_base_dir().get_file() != user_dir or FileAccess.file_exists(path) or DirAccess.copy_absolute(slot, path) != OK:
        fail("Supply an isolated prepared slot in TERRACE_QA_DENSE_SLOT")
        return
    if args.has("--large-ui"):
        var config := ConfigFile.new()
        config.set_value("presentation", "interface_scale", "larger")
        if config.save("user://presentation.cfg") != OK: fail("Cannot configure the isolated presentation scale."); return
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    var resume := current_scene.find_child("start-continue", true, false) as Button
    resume.grab_focus()
    await key(KEY_ENTER)
    var deadline := Time.get_ticks_msec() + 45000
    while Time.get_ticks_msec() < deadline:
        var status := current_scene.find_child("campaign-status", true, false) as Label if current_scene else null
        if status and status.text in ["Campaign loaded.", "Кампания загружена."]:
            break
        await process_frame
    var switcher:=current_scene.find_child("campaign-career-mode", true, false) as Button
    var contacts:=current_scene.find_child("nav-relationships", true, false) as Button
    if switcher and switcher.is_visible_in_tree() and (not contacts or not contacts.is_visible_in_tree()):
        switcher.grab_focus()
        await key(KEY_SPACE)
        for frame in 5: await process_frame
    if not args.has("--iceberg-sheets") and not args.has("--empty-contacts"):
        if not await navigate("Касса и архив" if ru else "Ledger & archive"):
            return
        var edit := current_scene.find_child("archive-search", true, false) as LineEdit
        var records := current_scene.find_child("archive-records", true, false) as ItemList
        if records.item_count != 80:
            fail("Expected a complete first archive page in the long campaign.")
            return
        await type_into(edit, "2026-07-01")
        await key(KEY_ENTER)
        if not records.has_focus() or records.item_count < 1:
            fail("Enter from date search must land on the record list.")
            return
        for i in records.item_count:
            if not records.get_item_text(i).begins_with("2026-07-01"):
                fail("Date search " + edit.text + " included " + records.get_item_text(i))
                return
        await key(KEY_ENTER)
        var selected_date := current_scene.find_child("archive-selected-date", true, false) as Label
        if selected_date.text.strip_edges() != "2026-07-01" or selected_date.get_line_count() != 1:
            fail("The selected document has the wrong or wrapped date.")
            return
        await snap("01-found-document")
        await key(KEY_ESCAPE)
        if not records.has_focus():
            fail("Escape from the document must return to the archive list.")
            return
        await key(KEY_ESCAPE)
        if not edit.has_focus():
            fail("Escape from records must return to search.")
            return
    if not await navigate("Отношения" if ru else "Relationships"):
        return
    var search := current_scene.find_child("relationship-network-search", true, false) as LineEdit
    var chart := current_scene.find_child("relationship-network-chart", true, false) as Control
    var list := current_scene.find_child("relationship-network-known-list", true, false) as ItemList
    for arg in args:
        if not arg.begins_with("--known="): continue
        var known := int(arg.trim_prefix("--known="))
        var width := maxi(2, str(known + 1).length())
        var first_name := "Archive terrace " + str(1).pad_zeros(width)
        var last_name := "Archive terrace " + str(known).pad_zeros(width)
        var hidden_name := "Archive terrace " + str(known + 1).pad_zeros(width)
        await type_into(search, "Archive terrace")
        var ranges := current_scene.find_child("relationship-contact-range", true, false) as OptionButton
        if list.item_count != known or not list.get_item_text(0).begins_with(first_name) or not list.get_item_text(known-1).begins_with(last_name):
            fail("Filtered cohort size, first or last group differs: " + str(list.item_count)); return
        if ranges == null or ranges.visible != (known > 12):
            fail("Alphabetic range selector did not match contact count."); return
        for i in list.item_count:
            if hidden_name in list.get_item_text(i) or hidden_name in list.get_item_tooltip(i) or hidden_name in str(list.get_item_metadata(i)):
                fail("Unrelated cohort member in list, tooltip or metadata."); return
        var strip: Rect2 = chart.call("ContactIndexBounds")
        if int(chart.call("IndexedDepthCount", 0)) != known or (known <= 12 and strip.has_area()):
            fail("Evidence summary counted a sheet or added an index for a small cohort."); return
        if known > 12:
            if DisplayServer.get_name() != "headless":
                if not strip.has_area():
                    fail("No direct index for the large network."); return
                var right := Vector2(strip.end.x - 3, strip.get_center().y)
                var left := Vector2(strip.position.x + 3, strip.get_center().y)
                if not chart.get_tooltip(right).ends_with(last_name):
                    fail("Direct index does not represent exactly the eligible contacts."); return
                await click_at(chart, right)
                var picked := list.get_selected_items()
                if picked.size() != 1 or not list.get_item_text(picked[0]).begins_with(last_name) or not chart.has_focus():
                    fail("Clicking the final index mark did not focus the last eligible contact."); return
                var mark: Rect2 = chart.call("ConnectionBounds", str(list.get_item_metadata(picked[0])))
                if not mark.has_area() or int(chart.call("IndexedDepthCount", 0)) != known:
                    fail("Jump lost the target or reset the evidence total to a single sheet."); return
                await click_at(chart, left)
                if not list.is_selected(0) or not list.get_item_text(0).begins_with(first_name):
                    fail("The first index mark did not restore the first eligible contact."); return
            var end := ranges.item_count - 1
            ranges.select(end)
            ranges.item_selected.emit(end)
            await process_frame
            if list.item_count != (known - 1) % 12 + 1:
                fail("Last range dropped a contact or counted a hidden member."); return
        chart.grab_focus()
        await key(KEY_END)
        await key(KEY_ENTER)
        var selected := list.get_selected_items()
        if selected.is_empty() or not list.get_item_text(selected[0]).begins_with(last_name):
            fail("End failed to focus the final eligible contact."); return
        await snap("01-network-last")
        await type_into(search, hidden_name)
        if list.item_count or ranges.visible or current_scene.find_child("iceberg-file-*", true, false):
            fail("An unknown contact survived text filtering."); return
        var empty_strip: Rect2 = chart.call("ContactIndexBounds")
        if empty_strip.has_area() or int(chart.call("IndexedDepthCount", 0)) or "Archive terrace" in chart.get_tooltip(strip.get_center()):
            fail("Hidden search retained index counts or hover names."); return
        await snap("02-unknown")
        print("GODOT OBSERVER NETWORK PASS ", known)
        root.close_requested.emit()
        return
    if args.has("--empty-contacts"):
        var blank := current_scene.find_child("network-register-photo", true, false) as Control
        if not chart.is_visible_in_tree() or not blank or not blank.is_visible_in_tree() or list.item_count != 0:
            fail("An observer with no known contacts should see an empty chart and field journal."); return
        chart.grab_focus()
        await key(KEY_HOME)
        await key(KEY_ENTER)
        if current_scene.find_child("iceberg-file-*", true, false) or current_scene.find_child("iceberg-review-meeting", true, false):
            fail("Keyboard input invented a group in the empty network."); return
        await snap("01-empty-contacts")
        print("GODOT EMPTY CONTACTS PASS")
        root.close_requested.emit()
        return
    if args.has("--iceberg-sheets"):
        var pager := current_scene.find_child("relationship-sheet-next", true, false) as Button
        var prev := current_scene.find_child("relationship-sheet-previous", true, false) as Button
        if not pager.is_visible_in_tree() or not prev.disabled or pager.disabled:
            fail("The dense map has no usable sheet index."); return
        if DisplayServer.get_name() != "headless" and not root.get_visible_rect().encloses(chart.get_global_rect()):
            fail("The dense map pushes its keel outside the viewport."); return
        var first_id := str(list.get_item_metadata(0))
        var bounds: Rect2 = chart.call("ConnectionBounds", first_id)
        if bounds.size.x <= 0: fail("First sheet has no first contact"); return
        await snap("01-first-sheet")
        pager.grab_focus()
        await key(KEY_ENTER)
        bounds = chart.call("ConnectionBounds", first_id)
        if prev.disabled or bounds.size.x != 0:
            fail("Turning the sheet retained the old pointer target."); return
        await snap("02-turned-sheet")
        prev.grab_focus()
        await key(KEY_ENTER)
        bounds = chart.call("ConnectionBounds", first_id)
        if not prev.disabled or bounds.size.x <= 0:
            fail("Previous sheet did not restore the pointer target."); return
    if args.has("--social-evidence"):
        if not is_equal_approx(root.content_scale_factor, 1.25 if args.has("--large-ui") else 1.0):
            fail("The selected interface scale did not apply."); return
        await snap("08-dense-map")
        var groups := current_scene.find_child("campaign-group", true, false) as OptionButton
        var starting_group := groups.selected
        for i in groups.item_count:
            if "North Stand Collective" in groups.get_item_text(i):
                groups.select(i)
                groups.item_selected.emit(i)
                break
        await process_frame
        await type_into(search, "Railway")
        await key(KEY_ENTER)
        if list.item_count != 1: fail("Late campaign no longer has the documented Railway peer."); return
        await key(KEY_HOME)
        await key(KEY_ENTER)
        var source := current_scene.find_child("relationship-evidence-source", true, false) as Label
        if source == null or not source.is_visible_in_tree() or not source.text.contains(" · "):
            fail("Missing the selected peer's observer-visible source and date."); return
        print("Native dated source: ", source.text, " · scale ", root.content_scale_factor)
        await snap("09-dated-source")
        await key(KEY_ESCAPE)
        groups.select(starting_group)
        groups.item_selected.emit(starting_group)
        await process_frame
    await type_into(search, "Archive terrace")
    await key(KEY_ENTER)
    if list.item_count != 24 or not chart.has_focus():
        fail("Expected exactly 24 known search results and keyboard focus on the iceberg. Count " + str(list.item_count))
        return
    await key(KEY_HOME)
    for position in list.item_count:
        if position > 0: await key(KEY_RIGHT)
        var picked := list.get_selected_items()
        var identity := str(list.get_item_metadata(position))
        var outline: Rect2 = chart.call("ConnectionBounds", identity)
        var preview := current_scene.find_child("iceberg-file-" + identity, true, false) as Button
        if picked.size() != 1 or picked[0] != position or outline.size.x <= 0 or not preview or not preview.is_visible_in_tree():
            fail("Chart, evidence and list diverged at group %d" % (position + 1)); return
    await key(KEY_END)
    await key(KEY_ENTER)
    var inspector := current_scene.find_child("relationship-network-inspector", true, false)
    var expected_name := OS.get_environment("TERRACE_QA_LONG_GROUP")
    if expected_name.is_empty(): expected_name = "Archive terrace 24"
    var found := false
    for label in inspector.find_children("*", "Label", true, false):
        found = found or label.text == expected_name
    if not found or not chart.has_focus():
        fail("Last offscreen node did not open its correct dossier with keyboard focus retained.")
        return
    await snap("02-iceberg-last-connection")
    var final_id := str(list.get_item_metadata(23))
    var before: Rect2 = chart.call("ConnectionBounds", final_id)
    var wheel := InputEventMouseButton.new()
    wheel.position = chart.get_global_transform() * before.get_center()
    wheel.global_position = wheel.position
    wheel.button_index = MOUSE_BUTTON_WHEEL_UP
    wheel.ctrl_pressed = true
    wheel.pressed = true
    root.push_input(wheel, true)
    await process_frame
    var zoomed: Rect2 = chart.call("ConnectionBounds", final_id)
    if zoomed.size.x <= before.size.x or list.get_selected_items()[0] != 23:
        fail("Wheel zoom lost the chosen connection or failed to scale it."); return
    var open := inspector.find_child("iceberg-dossier-open", true, false) as Button
    open.grab_focus()
    await key(KEY_ENTER)
    for frame in 4: await process_frame
    var subject := current_scene.find_child("relationship-subject", true, false) as OptionButton
    if not subject.is_visible_in_tree() or subject.text != expected_name:
        fail("The full dossier did not follow the focused peer."); return
    await key(KEY_ESCAPE)
    for frame in 5: await process_frame
    var restored: Rect2 = chart.call("ConnectionBounds", final_id)
    if not chart.has_focus() or not inspector.is_visible_in_tree() or not is_equal_approx(restored.size.x, zoomed.size.x) or list.get_selected_items()[0] != 23:
        fail("The dossier return lost zoom, page, focus or selected group."); return
    await snap("02-zoom-return")
    await key(KEY_HOME)
    await key(KEY_ENTER)
    found = false
    for label in inspector.find_children("*", "Label", true, false):
        found = found or label.text == "Archive terrace 01"
    if not found:
        fail("Home must restore the first known connection.")
        return
    await snap("03-iceberg-first-connection")
    await type_into(search, "Archive terrace 25")
    if list.item_count != 0:
        fail("Search disclosed a peer with no evidence visible to the observer.")
        return
    if args.has("--iceberg-sheets"):
        print("GODOT ICEBERG SHEETS PASS: page turn, pointer bounds, Home/End, complete names, observer exclusion.")
        root.close_requested.emit()
        return
    print("GODOT LATE NAVIGATION PASS: fifty-year archive, date search, document and return, 24 public peer groups, first and last keyboard selection.")
    quit()
