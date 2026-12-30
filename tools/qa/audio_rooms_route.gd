extends SceneTree

# The isolated menu installs the real mixer. This route can use the Dummy
# audio driver: it verifies PCM, bus routing and playback without speakers.
func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, why: String) -> bool:
    if not ok:
        push_error(why)
        quit(1)
    return ok

func press(id: String) -> bool:
    var button := current_scene.find_child(id,true,false) as Button
    if not check(button!=null and button.is_visible_in_tree() and not button.disabled,"Unavailable button: "+id): return false
    button.pressed.emit()
    return true

func bed(context: String) -> AudioStreamWAV:
    var host := root.get_node_or_null("presentation-audio")
    if not check(host != null,"No presentation audio host"): return null
    var deadline := Time.get_ticks_msec()+9000
    while Time.get_ticks_msec() < deadline:
        for player in host.find_children("PresentationAmbience*","AudioStreamPlayer",true,false):
            if not player.playing or player.volume_db <= -60 or player.stream == null: continue
            if player.stream.get_meta("context","") != context: continue
            if not check(player.bus == "Environment", "Unexpected room volume bus"): return null
            var loop := player.stream as AudioStreamWAV
            if not check(loop != null and loop.loop_mode==AudioStreamWAV.LOOP_FORWARD and loop.loop_end>loop.mix_rate,
                "Invalid room loop"): return null
            var data := loop.data
            var peak := 0
            for i in range(0,data.size()-1,32):
                peak = maxi(peak,absi(data.decode_s16(i)))
            if not check(peak>50 and peak<32767,"Silent or clipped bed: "+context): return null
            print("GODOT ROOM ",context," source=",loop.get_meta("source")," peak=",peak)
            return loop
        await process_frame
    check(false,"Room context never became audible: "+context)
    return null

func run() -> void:
    var dir := "terrace-rooms-"+str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    var config := "user://presentation.cfg"
    if not check(ProjectSettings.globalize_path(config).get_base_dir().get_file()==dir and not FileAccess.file_exists(config),"Settings not isolated"):return
    change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene")))
    await scene_changed
    await process_frame
    if not press("presentation-open"):return
    await process_frame
    var dialog := current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    var mode := dialog.find_child("presentation-mode",true,false) as OptionButton
    var size := dialog.find_child("presentation-window-size",true,false) as OptionButton
    mode.select(1)
    mode.item_selected.emit(1)
    if not check(size.disabled,"Window resolution should be disabled in full screen"):return
    var flip := OS.get_cmdline_user_args().has("--switch-window")
    if flip:
        dialog.get_ok_button().pressed.emit()
        var deadline := Time.get_ticks_msec()+6000
        while root.mode==Window.MODE_WINDOWED and Time.get_ticks_msec()<deadline:await process_frame
        await create_timer(1.0).timeout
        var live := ConfigFile.new()
        if not check(root.mode in [Window.MODE_FULLSCREEN,Window.MODE_EXCLUSIVE_FULLSCREEN] and live.load(config)==OK
            and live.get_value("presentation","mode")=="fullscreen","Fullscreen did not persist"):return
        print("GODOT FULLSCREEN ",root.size)
        if not press("presentation-open"):return
        await process_frame
        dialog = current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
        mode = dialog.find_child("presentation-mode",true,false) as OptionButton
        size = dialog.find_child("presentation-window-size",true,false) as OptionButton
        if not check(mode.selected==1 and size.disabled,"Settings lost fullscreen mode on reopen"):return
    mode.select(0)
    mode.item_selected.emit(0)
    if not check(not size.disabled,"Missing resolution control in windowed mode"):return
    var fits := not size.is_item_disabled(1)
    if fits:
        size.select(1)
        size.item_selected.emit(1)
    dialog.get_ok_button().pressed.emit()
    for i in 5: await process_frame
    if flip:
        await create_timer(1.0).timeout
        if not check(root.mode==Window.MODE_WINDOWED,"Could not return from full screen"):return
    var settings := ConfigFile.new()
    if not check(settings.load(config)==OK and settings.get_value("presentation","mode")=="windowed","Display mode did not persist"):return
    print("GODOT RETURN mode=",root.mode," root=",root.size," visible=",DisplayServer.window_get_size(),
        " fits=",fits," saved=",Vector2i(settings.get_value("presentation","window_width"),settings.get_value("presentation","window_height")))
    if fits and not check(settings.get_value("presentation","window_width")==1280 and settings.get_value("presentation","window_height")==720 and
        root.size==Vector2i(1280,720) and DisplayServer.window_get_size()==root.size,"Windowed resolution did not persist"):return
    if not press("start-new"):return
    await scene_changed
    var room := await bed("Headquarters")
    if room==null or not press("nav-culture"):return
    var pressroom := await bed("Workshop")
    if pressroom==null or not press("nav-museum"):return
    var stacks := await bed("Archive")
    if stacks==null or not press("nav-records"):return
    for i in 4: await process_frame
    if not check(await bed("Archive")==stacks and stacks.data!=pressroom.data and room.data!=pressroom.data and room.data!=stacks.data,
        "Expected distinct room sounds and continuous museum-to-archive playback"):return
    print("GODOT ROOMS PASS ",root.size," windowed, fullscreen selector, headquarters/workshop/museum/archive")
    root.close_requested.emit()
