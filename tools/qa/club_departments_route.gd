extends SceneTree

var failed := false

func _initialize() -> void:
    run.call_deferred()

func expect(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func settle() -> void:
    for frame in 5:
        await process_frame

func click(id: String) -> bool:
    var button := named(id) as Button
    if not expect(button != null and button.is_visible_in_tree() and not button.disabled, "No button " + id):
        return false
    var centre := button.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = centre
    motion.global_position = centre
    root.push_input(motion, true)
    await process_frame
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = centre
        event.global_position = centre
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)
    await settle()
    return true

func capture(id: String) -> void:
    var directory := OS.get_environment("TERRACE_CAPTURE_DIR")
    if directory.is_empty() or DisplayServer.get_name() == "headless":
        return
    RenderingServer.force_draw(false)
    expect(root.get_texture().get_image().save_png(directory.path_join(id + ".png")) == OK, "Capture failed")

func run() -> void:
    var isolated := "terrace-front-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
    await settle()
    for chapter in ["group", "relationships", "world", "museum"]:
        if not await click("nav-" + chapter):
            break
        expect((named("nav-" + chapter) as Button).button_pressed, "Unselected " + chapter)
        capture(chapter)
        if chapter == "group":
            var people := named("assembly-front-people")
            var first := people.get_child(0) as Control
            var second := people.get_child(1) as Control
            expect(abs(first.get_global_rect().get_center().y - second.get_global_rect().get_center().y) < 2, "Pilot members split across rows")
            expect(not first.get_global_rect().intersects(second.get_global_rect()), "Overlapping pilot seats")
        elif chapter == "relationships":
            var tiers := named("relationship-network-tier") as OptionButton
            var active := named("iceberg-tier-C") as Button
            if not await click(active.name): break
            expect(tiers.selected > 0, "Tier rail did not filter")
            if not await click(active.name): break
            expect(tiers.selected == 0, "Tier rail did not reset")
        elif chapter == "world":
            var desk := named("season-desk")
            var atlas := named("world-atlas-map")
            var clip := named("campaign-scroll").get_global_rect()
            expect(clip.has_point(atlas.get_global_rect().get_center()), "Map is below the fold")
            expect(not atlas.get_global_rect().intersects(desk.get_global_rect()), "Map overlaps season")
            for action in ["season-open-next", "season-away-action"]:
                expect(clip.encloses(named(action).get_global_rect()), "Clipped action " + action)
            var stations := atlas.find_children("world-atlas-city-*", "Button", true, false)
            if not expect(stations.size() >= 2, "No pilot station buttons"): break
            if not await click(stations[0].name): break
            expect(desk.get_index() > 0, "City did not open")
            capture("city")
            if not await click("atlas-club-fixtures"): break
            expect(desk.get_index() == 0, "Club calendar did not return")
        elif chapter == "museum":
            if not await click("museum-open-register"): break
            expect((named("museum-tab-register") as Button).button_pressed, "Register did not open")
            if not await click("collection-back"): break
            if not await click("museum-open-visits"): break
            expect((named("read-visits") as Button).button_pressed and named("album-away").is_visible_in_tree(), "Match album did not open")
            if not await click("collection-back"): break
            if not await click("museum-empty-intake"): break
            var frame := named("campaign-scroll").get_global_rect()
            if not expect(frame.encloses(named("museum-first-banner").get_global_rect()), "Intake link left cutting table outside viewport"): break
            if not await click("museum-first-banner"): break
            expect(named("banner-name-input").has_focus(), "Cutting table did not open")
    if not failed:
        print("GODOT CLUB DEPARTMENTS PASS")
    quit(1 if failed else 0)
