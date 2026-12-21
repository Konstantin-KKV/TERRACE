extends SceneTree

# Exercise successive native resizes in the same live scene. A command-line
# render at a requested size alone cannot prove focus or notebook continuity.
const NAV := ["overview","group","matchday","relationships","culture","museum","world","records"]
const SIZES := [Vector2i(1280,720),Vector2i(1600,900),Vector2i(1920,1080),Vector2i(2560,1440),Vector2i(1366,768),Vector2i(1280,720)]
var folder := ""
var failed := false

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, why: String) -> bool:
    if not ok:
        push_error(why)
        failed = true
    return ok

func control(id: String) -> Control:
    return current_scene.find_child(id,true,false) as Control

func visible(id: String) -> bool:
    var node := control(id)
    var ok := node != null and node.is_visible_in_tree() and root.get_visible_rect().grow(1).encloses(node.get_global_rect())
    return check(ok, "Outside viewport at %s: %s %s" % [root.size,id,node.get_global_rect() if node else "missing"])

func pointer(id: String) -> bool:
    if not visible(id): return false
    var where := control(id).get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = where
    motion.global_position = where
    root.push_input(motion,true)
    for pressed in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = where
        event.global_position = where
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = pressed
        root.push_input(event,true)
    for frame in 3: await process_frame
    return true

func shortcut(index: int) -> void:
    for pressed in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_1 + index
        event.alt_pressed = true
        event.pressed = pressed
        root.push_input(event,true)
    for frame in 3: await process_frame

func run() -> void:
    var dir := "terrace-native-window-"+str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    if not check(DisplayServer.get_name()!="headless" and ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file()==dir,
        "Expected an isolated native window"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    var factor := 1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0
    root.content_scale_factor = factor
    var checked := 0
    var visited := 0
    for target in SIZES:
        var active := ""
        for chapter in NAV:
            if (control("nav-"+chapter) as Button).button_pressed: active = chapter
        var anchor: Control = control("nav-"+active) if not active.is_empty() else null
        if anchor:
            anchor.grab_focus()
            await process_frame
            check(root.gui_get_focus_owner()==anchor,"Cannot focus "+active+" before resizing")
        DisplayServer.window_set_size(target)
        for frame in 10: await process_frame
        var actual := DisplayServer.window_get_size()
        print("GODOT RESIZE target=",target," actual=",actual," viewport=",root.get_visible_rect().size," factor=",root.content_scale_factor)
        if not check(actual==target,"Native size constrained by the host at "+str(target)):continue
        checked += 1
        check(is_equal_approx(root.content_scale_factor,factor),"Text scale reset on resize")
        if anchor:
            check(root.gui_get_focus_owner()==anchor,"Focus lost on resize to "+str(target))
        if not active.is_empty():check((control("nav-"+active) as Button).button_pressed,"Lost current chapter")
        for id in ["campaign-advance-day","campaign-advance-week","campaign-advance-fixture","campaign-load-command","campaign-save-command","campaign-main-menu","campaign-group"]:
            visible(id)
        for i in NAV.size():
            var id: String = "nav-"+NAV[i]
            if not visible(id):continue
            if (i+checked)%2==1:
                if not await pointer(id):continue
            else:
                await shortcut(i)
            if not check((control(id) as Button).button_pressed,"Chapter did not open: "+id+" at "+str(target)):continue
            var scroll := control("campaign-scroll") as ScrollContainer
            check(scroll.size.y > root.get_visible_rect().size.y*0.55,"Global shell consumed too much space at "+str(target))
            if not folder.is_empty() and checked in [1,3,4]:
                await RenderingServer.frame_post_draw
                var image := root.get_texture().get_image()
                check(image.get_size()==target and image.save_png(folder.path_join("%04d-%s.png" % [target.x,NAV[i]]))==OK,"Cannot save native capture")
            visited += 1
    if not failed:print("GODOT LIVE WINDOW PASS ", checked, " resizes, ", visited, " routes")
    quit(1 if failed else 0)
