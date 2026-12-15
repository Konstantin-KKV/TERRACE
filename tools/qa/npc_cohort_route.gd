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
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == caption:
            button.pressed.emit()
            return true
    fail("NPC cohort route button unavailable: " + caption)
    return false

func select_railway() -> bool:
    for picker in scene.find_children("*", "OptionButton", true, false):
        if not picker.is_visible_in_tree() or picker.item_count != 2 or picker.get_item_text(0) != "North Stand Collective":
            continue
        if picker.get_item_text(1) == "Railway Terrace Group":
            picker.select(1)
            picker.item_selected.emit(1)
            return true
    fail("Railway Terrace was missing from the group selector.")
    return false

func shows_role_profile(name: String) -> bool:
    var roster_name := name + (" - Организатор" if russian else " - Organizer")
    var register := scene.find_child("assembly-administration", true, false) as FoldableContainer
    if register == null or not register.is_visible_in_tree():
        fail("Missing assembly membership register.")
        return false
    register.folded = false
    await process_frame
    var roster := register.find_child("assembly-member-list", true, false) as ItemList
    var profile := register.find_child("assembly-member-profile", true, false) as Label
    if roster == null or not roster.is_visible_in_tree() or profile == null:
        fail("Opening membership did not reveal the roster and its profile.")
        return false
    for index in roster.item_count:
        if roster.get_item_text(index) != roster_name:
            continue
        roster.select(index)
        roster.item_selected.emit(index)
        if profile.is_visible_in_tree() and profile.text.contains("за работу на матчах" if russian else "Last matchday role earned"):
            return true
    fail("The generated organizer's profile lacks its matchday role record.")
    return false

func first_generated_organizer(state: Dictionary) -> String:
    var members: Dictionary = {}
    for group in state["Organizations"]:
        if group["Name"] == "Railway Terrace Group":
            members = group["Members"]
    var roles: Dictionary = {}
    var arrivals: Dictionary = {}
    for record in state["History"]:
        var ids: Array = record["RelatedEntityIds"]
        if record["Type"] == "SupporterCameOfAge":
            arrivals[ids[0]] = true
        elif record["Type"] == "NpcSupporterRoleEarned":
            roles[ids[0]] = roles.get(ids[0], 0) + 1
    for character in state["Characters"]:
        var id: String = character["Id"]
        if arrivals.has(id) and roles.get(id, 0) == 2 and members.get(id, -1) == 4:
            return character["Name"]
    return ""

func run() -> void:
    # Prior runs keep their saves. A recycled PID must never select an old slot.
    var nonce := Crypto.new().generate_random_bytes(12)
    if nonce.size() != 12:
        fail("The NPC cohort route could not allocate a private save name.")
        return
    var isolated := "terrace-codex-npc-cohort-" + nonce.hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("The NPC cohort route could not isolate its save.")
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    for fixture_index in range(24):
        if not press("To next fixture", "К матчу"):
            return
    if not press("Save", "Сохранить") or not press("Load", "Загрузить"):
        return
    var state: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    if not state is Dictionary:
        fail("The NPC cohort route did not save a campaign.")
        return
    var name := first_generated_organizer(state)
    if name.is_empty():
        fail("No generated supporter earned the organizer role through actual group matches.")
        return
    if not select_railway() or not press("Assembly", "Собрание") or not await shows_role_profile(name):
        return

    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        if not destination.is_absolute_path() or not DirAccess.dir_exists_absolute(destination):
            fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
            return
        await process_frame
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(destination.path_join("npc-cohort-organizer.png")) != OK:
            fail("Could not save the selected organizer profile.")
            return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT NPC COHORT PASS: a generated supporter earned the organizer role and kept it after reload.")
    quit()
