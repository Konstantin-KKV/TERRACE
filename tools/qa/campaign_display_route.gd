extends SceneTree
# Opens an isolated campaign and exercises the live Group Room, Matchday and archive.
# Optional: TERRACE_CAPTURE_DIR points to an existing absolute output directory.


var scene: Node
var snapshot_path: String
var destination: String

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func press(label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and (button.text == label or (label.ends_with("(") and button.text.begins_with(label))):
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
    if not press("Save"):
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
    if not press("Ledger & archive"):
        return
    var description: LineEdit
    for field in scene.find_children("*", "LineEdit", true, false):
        if field.is_visible_in_tree() and field.placeholder_text == "Spending purpose":
            description = field
            break
    if description == null:
        fail("Spending controls unavailable.")
        return
    var inputs := description.get_parent().find_children("*", "SpinBox", false, false)
    inputs[0].value = 790
    description.text = "Workshop rent and materials already paid (design playtest)"
    if not press("Spend") or not press("Group Room"):
        return
    if not text_visible("209") or not text_visible("Coordinated flags") or not text_visible("Card stripes") or not text_visible("21 short"):
        fail("The open room does not show both real alternatives and their cash consequences.")
        return
    if not choose_room_option("Coordinated flags" if flags else "Card stripes"):
        return
    await capture("01-open-room")
    if not press("Pay 60 and confirm Coordinated flags" if flags else "Pay 140 and confirm Card stripes"):
        return
    if not text_visible("149" if flags else "69"):
        fail("The room did not refresh its balance.")
        return
    await capture("02-committed-room")
    if not press("Matchday"):
        return
    if not text_visible("1 July 2026"):
        fail("Expected the real payment date on the stadium plan.")
        return
    await capture("03-committed-ground")
    if heading_visible("Bookings, partners and designs") or not press("Bookings, partners and designs for any fixture  →"):
        fail("Detailed booking controls should open on request.")
        return
    if not heading_visible("Bookings, partners and designs") or not press("Back to the plan  →"):
        fail("The player should be able to return from detailed booking controls.")
        return
    if not press("Save") or not press("Load") or not press("To next fixture"):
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
    if not press("Group Room"):
        return
    if not text_visible("incomplete display" if not flags else "complete display"):
        fail("The room did not carry the match outcome forwards.")
        return
    await capture("05-next-decision-room")
    if flags:
        if not choose_room_option("Group rail tickets") or not press("Pay 90 and book Group rail tickets"):
            return
        var boarded := snapshot()
        if boarded.get("Organizations", []).is_empty() or boarded["Organizations"][0]["Cash"] != 59:
            fail("Rail booking should leave 59 units.")
            return
    elif not text_visible("21 short"):
        fail("The rail shortfall is missing.")
        return
    if not press("Ledger & archive") or not filter_archive(flags):
        return
    await capture("06-filtered-archive")
    if not verify_archive(flags):
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("NATIVE DESIGN PASS: open choice, actual payment date, save and reload, recorded attendance, and the next away decision. Flags route: ", flags)
    quit()

func filter_archive(flags: bool) -> bool:
    for field in scene.find_children("*", "LineEdit", true, false):
        if not field.is_visible_in_tree() or field.placeholder_text != "Search these records":
            continue
        field.text = "record-does-not-exist"
        field.text_changed.emit(field.text)
        if text_visible("Open the fixture record"):
            fail("An empty archive search kept a stale fixture link.")
            return false
        field.text = "confirmed the choreography " + ("Coordinated flags" if flags else "Card stripes")
        field.text_changed.emit(field.text)
        if text_visible("Showing 1 of ") and text_visible("Open the fixture record"):
            return true
        fail("The archive filter did not isolate the paid display.")
        return false
    fail("The archive search field was missing.")
    return false

func verify_archive(flags: bool) -> bool:
    var layout := "Coordinated flags" if flags else "Card stripes"
    for list in scene.find_children("*", "ItemList", true, false):
        if not list.is_visible_in_tree():
            continue
        for index in list.item_count:
            if list.get_item_text(index).contains("confirmed the choreography " + layout):
                list.select(index)
                list.item_selected.emit(index)
                if not press("Open the fixture record  →"):
                    return false
                if text_visible("2 of 2 took part" if flags else "2 of 4 took part"):
                    return true
                fail("The archive opened the wrong fixture outcome.")
                return false
    fail("The confirmed display was missing from the archive.")
    return false
