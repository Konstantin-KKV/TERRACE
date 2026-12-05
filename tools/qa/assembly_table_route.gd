extends SceneTree

var ru := false
var failed := false

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

func activate(id: String) -> bool:
    var button := named(id) as Button
    if not check(button != null and button.is_visible_in_tree() and not button.disabled, "Unavailable action " + id):
        return false
    button.grab_focus()
    await key(KEY_SPACE)
    await process_frame
    return true

func shot(name: String) -> void:
    await process_frame
    await process_frame
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if folder != "" and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        check(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "Could not capture assembly")

func first_view(id: String) -> bool:
    var target := named(id)
    return check(target != null and target.is_visible_in_tree() and root.get_visible_rect().has_point(target.get_global_rect().get_center()), "Outside first viewport: " + id)

func declared_undecided() -> void:
    change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene")))
    await scene_changed
    var format := named("start-format") as OptionButton
    format.select(format.get_item_index(2))
    (named("start-new") as Button).pressed.emit()
    await scene_changed
    var picker := named("campaign-group") as OptionButton
    var selected := false
    for index in picker.item_count:
        if picker.get_item_text(index) == "Brow End":
            picker.select(index)
            picker.item_selected.emit(index)
            selected = true
            break
    if not check(selected, "Missing Veyland group"):
        return
    await activate("nav-group")
    if not await activate("assembly-raise-club-funded-materials") or not await activate("assembly-consult-action"):
        return
    var declared := named("council-position-uncommitted")
    if not check(declared != null and declared.find_children("council-seat-*", "PanelContainer", true, false).size() > 0,
        "Consultation did not record an undecided position"):
        return
    check((named("council-declared-count") as Label).text.contains("3"), "Voting member projection changed")
    await shot("07-declared-undecided")
    print("GODOT ASSEMBLY TABLE PASS ", "RU" if ru else "EN", " declared undecided")

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var nonvoter := OS.get_cmdline_user_args().has("--nonvoter")
    var dir := "terrace-council-table-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    if not check(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == dir, "Unsafe save directory"):
        quit(1)
        return
    if OS.get_cmdline_user_args().has("--undecided"):
        await declared_undecided()
        quit(1 if failed else 0)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await activate("nav-group")
    if nonvoter:
        var admin := named("assembly-administration") as FoldableContainer
        admin.grab_focus()
        await key(KEY_ENTER)
        if not check(not admin.folded, "Unable to open the recruitment register") or not await activate("assembly-nominate-candidate"):
            quit(1)
            return
        admin.grab_focus()
        await key(KEY_ENTER)
        await activate("nav-group")
    var photo := named("council-meeting-photo") as TextureRect
    var without_kit := OS.get_cmdline_user_args().has("--without-local-kit")
    if not check(photo != null and photo.texture != null and (without_kit or (photo.texture is AtlasTexture and (photo.texture as AtlasTexture).region == Rect2(209,154,1034,277))), "Meeting room source or crop wrong"):
        quit(1)
        return
    first_view("council-meeting-photo")
    first_view("council-decision-rule")
    first_view("assembly-raise-club-funded-materials")
    var people := named("assembly-front-people")
    check(people.get_child_count() == (3 if nonvoter else 2), "Wrong group roster size")
    var readers := named("assembly-participants") as FoldableContainer
    check(readers.folded, "Detailed participants sheet began open")
    await shot("03-candidate" if nonvoter else "01-no-question")
    await activate("assembly-raise-club-funded-materials")
    first_view("council-question")
    first_view("council-next-actions")
    check(root.gui_get_focus_owner() == named("assembly-consult-action"), "The action replacing the raised question did not receive focus")
    if not nonvoter:
        check(named("council-position-silent").find_children("council-seat-*", "PanelContainer", true, false).size() == 1, "The undeclared pilot member was lost")
        check(named("council-position-against").find_children("council-seat-*", "PanelContainer", true, false).size() == 1, "The declared pilot opponent was lost")
    else:
        check(named("council-without-vote") != null and named("council-without-vote").get_child_count() == 2, "New member missing from nonvoting record")
    await shot("04-candidate-question" if nonvoter else "02-open-question")
    readers.grab_focus()
    await key(KEY_ENTER)
    if not check(not readers.folded, "Enter did not disclose the participant record"):
        quit(1)
        return
    var scroll := named("campaign-scroll") as ScrollContainer
    var record := named("council-without-vote") if nonvoter else named("council-position-silent")
    if not check(record != null, "Missing authoritative participant register"):
        quit(1)
        return
    scroll.ensure_control_visible(record)
    await shot("06-nonvoting-record" if nonvoter else "05-silence-record")
    if not failed: print("GODOT ASSEMBLY TABLE PASS ", "RU" if ru else "EN", " nonvoter=" ,nonvoter," privateKit=",not without_kit)
    quit(1 if failed else 0)
