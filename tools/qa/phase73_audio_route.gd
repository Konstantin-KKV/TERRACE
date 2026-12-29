extends "matchday_pointer_route.gd"

# Native journey 14. Private scene, real pointer events, keyboard input within the embedded settings window.
const SETTINGS := "user://presentation.cfg"
const TOGGLES := ["disable-flashes", "reduced-lighting", "reduced-smoke", "reduced-crowd-motion", "disable-camera-shake"]
const LAYERS := {"Home":"Stadium","Visitors":"Stadium","Drums":"Percussion","Pulse":"Chants"}
var dialog: ConfirmationDialog
var destination: String
var recorder: AudioEffectRecord

func pref(key: String) -> Control:
    return dialog.find_child("presentation-" + key, true, false) as Control

func open_prefs() -> bool:
    if not await click("presentation-open", true): return false
    dialog = current_scene.find_child("presentation-settings", true, false) as ConfirmationDialog
    if not check(dialog != null and dialog.visible, "Missing presentation settings"): return false
    await process_frame
    var bounds := Rect2i(Vector2i.ZERO, dialog.size)
    for node in dialog.find_children("presentation-*", "Control", true, false):
        var control := node as Control
        if not control.is_visible_in_tree(): continue
        if not check(bounds.encloses(Rect2i(control.get_global_rect())), "Clipped control " + str(control.name)): return false
        if control is HSlider and not check(control.size.x > 160, "Fader collapsed " + str(control.name)): return false
    return check(dialog.size.x < root.get_visible_rect().size.x and dialog.size.y < root.get_visible_rect().size.y, "Oversized settings")

func keypress(control: Control, key: Key) -> bool:
    control.grab_focus()
    await process_frame
    if not check(dialog.gui_get_focus_owner() == control, "Cannot focus " + str(control.name)): return false
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = key
        event.pressed = down
        if is_instance_valid(dialog): dialog.push_input(event)
        await process_frame
    await process_frame
    return true

func switch(key: String) -> bool:
    var button := pref(key) as CheckButton
    if not check(button != null and not button.disabled, "Cannot adjust " + key): return false
    var previous := button.button_pressed
    if not await keypress(button, KEY_SPACE): return false
    return check(button.button_pressed != previous, "Keyboard switch failed " + key)

func apply_prefs() -> bool:
    if not await keypress(dialog.get_ok_button(), KEY_SPACE): return false
    await process_frame
    return check(not is_instance_valid(dialog) or not dialog.visible, "Settings did not close")

func host() -> Node:
    return root.get_node("presentation-audio")

func wait_for(context: String, layers: Dictionary = {}) -> bool:
    var deadline := Time.get_ticks_msec() + 12000
    while Time.get_ticks_msec() < deadline:
        for node in host().find_children("PresentationAmbience*", "AudioStreamPlayer", true, false):
            var bed := node as AudioStreamPlayer
            if not bed.playing or bed.stream == null or bed.stream.get_meta("context") != context or bed.volume_db < -50: continue
            var ready := true
            for key in layers:
                var player := host().get_node("StandSound" + key) as AudioStreamPlayer
                if not player.playing or player.volume_db < -60:
                    ready = false
                    break
                var stream := player.stream as AudioStreamWAV
                if not check(player.bus == layers[key] and stream.stereo and stream.loop_end > stream.mix_rate, "Routing error " + key): return false
            if not ready: continue
            print("AUDIO ",context," ", bed.stream.get_meta("source")," ",layers)
            return true
        await process_frame
    return check(false, "Missing live " + context + " " + str(layers))

func original_fixture() -> bool:
    if not await click("nav-matchday", true): return false
    var rail := current_scene.find_child("fixture-binding", true, false)
    for node in rail.find_children("*","Button",true,false):
        var post := node as Button
        if post.has_meta("fixture_id"):
            if not post.button_pressed and not await click_button(post): return false
            return true
    return check(false,"No fixture on matchday")

func begin_capture() -> void:
    if destination.is_empty(): return
    recorder = AudioEffectRecord.new()
    recorder.format = AudioStreamWAV.FORMAT_16_BITS
    AudioServer.add_bus_effect(0, recorder)
    recorder.set_recording_active(true)

func finish_capture() -> bool:
    if recorder == null: return true
    recorder.set_recording_active(false)
    var recording := recorder.get_recording()
    AudioServer.remove_bus_effect(0, AudioServer.get_bus_effect_count(0) - 1)
    if not check(recording != null and recording.stereo and recording.get_length() > .5, "No native capture"): return false
    print("AUDIO MIX ",recording.get_length(),"s ",recording.mix_rate,"Hz")
    return check(recording.save_to_wav(destination.path_join("native.wav")) == OK, "Cannot write WAV")

# Optional mixer-only test at the replay input boundary. The positions are synthetic, never game events.
# The separate native fixture route still owns the actual chant, result and save.
func reaction_probe() -> bool:
    if not check(current_scene.has_method("SoundTerrace") and current_scene.has_method("EndTerraceSound"),
        "Missing terrace timeline bridge"): return false
    var chanting := host().get_node("StandSoundPulse") as AudioStreamPlayer
    var home := host().get_node("StandSoundHome") as AudioStreamPlayer
    var visitors := host().get_node("StandSoundVisitors") as AudioStreamPlayer
    var whistle := host().get_node("StandSoundWhistle") as AudioStreamPlayer
    current_scene.call("SoundTerrace",255,2,.75,1,false,80)
    if not await wait_for("Stadium",{"Air":"Atmosphere","Paper":"Atmosphere","Cloth":"Atmosphere","Applause":"Reactions"}): return false
    await create_timer(.65).timeout
    if not check(home.volume_db > visitors.volume_db and chanting.playing,"Expected a louder home stand"): return false
    var playing := home.get_stream_playback()
    var before := home.get_playback_position()
    current_scene.call("SoundTerrace",0,6,.5,.81,false,80)
    await create_timer(.7).timeout
    # The 7-second home loop can wrap during the reaction. Compare the
    # actual playback handle and elapsed samples across that boundary.
    var after := home.get_playback_position()
    var elapsed := fposmod(after-before,home.stream.get_length())
    print("MIX CONTINUITY ",before," -> ",after," elapsed=",elapsed," same=",home.get_stream_playback()==playing,
        " home=",home.volume_db," visitors=",visitors.volume_db," whistle=",whistle.playing)
    if not check(visitors.volume_db > home.volume_db and not whistle.playing and playing!=null and
        home.get_stream_playback()==playing and elapsed>.33 and elapsed<1.6,
        "Expected opposite-end reaction without a restarted stadium"): return false
    current_scene.call("SoundTerrace",0,7,.5,.2,false,80)
    await create_timer(1.6).timeout
    if not check(not chanting.playing and home.playing and not host().get_node("StandSoundPaper").playing,
        "Quiet phase did not release transient layers"): return false
    current_scene.call("SoundTerrace",0,8,.6,1,true,80)
    await create_timer(.75).timeout
    if not check(visitors.volume_db > home.volume_db and chanting.playing,"Missing visiting supporters"): return false
    current_scene.call("SoundTerrace",0,9,.2,.6,true,80)
    await create_timer(.42).timeout
    if not check(whistle.playing and whistle.bus == "Reactions", "No final whistle"): return false
    await create_timer(1.15).timeout
    if not check(not whistle.playing,"Final whistle repeated"): return false
    current_scene.call("EndTerraceSound")
    print("GODOT PHASE73 REACTION PROBE PASS")
    return await wait_for("Stadium",LAYERS)

func music_probe(manual: AudioStreamPlayer) -> bool:
    if not await open_prefs(): return false
    var initial := pref("volume-music") as HSlider
    if not check(initial != null and initial.value == 100,"Legacy music gain changed"): return false
    if not await keypress(initial, KEY_HOME) or not await keypress(dialog.get_cancel_button(), KEY_SPACE): return false
    if not await wait_for("Stadium",LAYERS) or not await open_prefs(): return false
    if not check(pref("volume-music").value == 100, "Cancel changed music"): return false
    if not await keypress(pref("volume-music"),KEY_HOME) or not await apply_prefs(): return false
    await create_timer(.25).timeout
    if not await wait_for("Stadium", {"Home":"Stadium","Visitors":"Stadium"}): return false
    var stored := ConfigFile.new()
    if not check(stored.load(SETTINGS) == OK and stored.get_value("presentation","music_volume",-1)==0 and
        not manual.playing and manual.volume_db <= -79 and
        current_scene.find_child("stand-recorded-chant",true,false) != null,"Silent record or music setting lost"): return false
    for stem in ["Pulse","Echo","Drums"]:
        if not check(not host().get_node("StandSound"+stem).playing,"Muted music stem "+stem): return false
    for key in ["Chants","Percussion"]:
        if not check(not AudioServer.is_bus_mute(AudioServer.get_bus_index(key)),"Bus overwritten: "+key): return false
    if not await open_prefs() or not await keypress(pref("volume-music"),KEY_END) or not await apply_prefs(): return false
    if not await wait_for("Stadium",LAYERS): return false
    print("GODOT MUSIC MIX PASS ",choose("EN","RU")," ",root.size)
    return true

func run() -> void:
    var isolated := "terrace-p73-audio-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK, "Private directory unavailable"): return
    destination = OS.get_environment("TERRACE_CAPTURE_DIR")
    var cfg := ConfigFile.new()
    cfg.set_value("presentation","version",2)
    cfg.set_value("presentation","stadium_volume",0)
    if not check(cfg.save(SETTINGS) == OK,"Cannot stage old preferences"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Cannot start"): return
    await scene_changed
    await process_frame
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--window-size="):
            var geometry := arg.trim_prefix("--window-size=").split("x")
            var target := Vector2i(int(geometry[0]),int(geometry[1]))
            if root.size != target:
                root.size = target
                await process_frame
                await process_frame
            if not check(root.size == target, "Requested %s but got %s" % [target,root.size]): return
    for name in ["Stadium","Chants","Percussion","Atmosphere","Reactions"]:
        var bus := AudioServer.get_bus_index(name)
        if not check(bus > 0 and AudioServer.is_bus_mute(bus), "Legacy mute lost for " + name): return
    if not await open_prefs(): return
    for key in ["stadium","chants","percussion","atmosphere","reactions"]:
        var slider := pref("volume-" + key) as HSlider
        if not await keypress(slider,KEY_END): return
        if not check(slider.value == 100,"Fader keyboard adjustment failed " + key): return
    if not await switch("disable-flashes") or not await switch("reduced-motion"): return
    if not check(pref("reduced-crowd-motion").disabled and pref("disable-camera-shake").button_pressed, "Reduced motion override missing"): return
    if not await switch("reduced-motion"): return
    if not check(pref("disable-flashes").button_pressed and not pref("reduced-crowd-motion").button_pressed, "Independent settings lost"): return
    if not await apply_prefs(): return
    if not await click("start-new", true): return
    if not await wait_for("Headquarters"): return
    if not await click("nav-group", true) or not await wait_for("Council"): return
    if not await click("nav-museum", true) or not await wait_for("Archive"): return
    if not await click("museum-empty-editions", true) or not await wait_for("Publications"): return
    if not await original_fixture(): return
    if not await wait_for("Stadium", {"Home":"Stadium","Visitors":"Stadium"}): return
    if not await click("matchday-book-on-ticket-home-banner", true) or not await click("nav-culture", true): return
    var tabs := current_scene.find_child("workshop-tabs", true, false) as TabContainer
    var prepare := current_scene.find_child("chant-prepare", true, false) as Button
    tabs.current_tab = tabs.get_tab_idx_from_control(prepare.get_parent())
    if not await wait_for("Workshop"): return
    if not await click("chant-prepare", true): return
    begin_capture()
    if not await click("campaign-advance-fixture", true) or not await original_fixture(): return
    if not await wait_for("Stadium", LAYERS): return
    var manual := current_scene.find_child("ChantAtmospherePlayback", true, false) as AudioStreamPlayer
    if not check(manual.bus == "Chants" and manual.stream is AudioStreamWAV and manual.stream.stereo, "Chant replay missing"): return
    await create_timer(2.2).timeout
    if OS.get_cmdline_user_args().has("--music-probe") and not await music_probe(manual): return
    if OS.get_cmdline_user_args().has("--layer-probe") and not await reaction_probe(): return
    if not await capture("01-performance.png"): return
    var saved := await read_pointer_save()
    if not check(saved.get("ChantPlans",[]).size() == 1 and saved.ChantPlans[0].Outcome.CrowdIntensity > 0,"No saved chant"): return
    if not await open_prefs(): return
    var drums := pref("volume-percussion") as HSlider
    if not await keypress(drums, KEY_HOME) or not await apply_prefs(): return
    if not await wait_for("Stadium",{"Pulse":"Chants","Visitors":"Stadium"}): return
    if not check(not host().get_node("StandSoundDrums").playing and AudioServer.is_bus_mute(AudioServer.get_bus_index("Percussion")),
        "Isolated percussion mute failed"): return
    if not await finish_capture(): return
    if not await open_prefs(): return
    for key in TOGGLES:
        if not pref(key).button_pressed and not await switch(key): return
    if not await switch("reduced-motion") or not await switch("mute-ambience"): return
    if not await capture("02-accessibility.png") or not await apply_prefs(): return
    if not check(cfg.load(SETTINGS) == OK and cfg.get_value("presentation","version") == 3, "Missing v3 settings"): return
    for key in TOGGLES + ["mute-ambience", "reduced-motion"]:
        if not check(cfg.get_value("presentation",key.replace("-","_")) == 1, "Missing preference " + key): return
    if not await click(choose("Load","Загрузить")) or not await original_fixture(): return
    await create_timer(.5).timeout
    var replay := find_button("matchday-replay",true)
    if not check(replay != null and replay.disabled and current_scene.find_child("stand-recorded-chant", true, false) != null,
        "Expected muted, readable performance and disabled replay"): return
    for node in host().find_children("*","AudioStreamPlayer",true,false):
        if not check(not node.playing or node.bus == "Interface", "Unexpected ambience " + str(node.name)): return
    if not await capture("03-reduced.png"): return
    if not await open_prefs(): return
    if not check(pref("reduced-motion").button_pressed and pref("mute-ambience").button_pressed and
        pref("volume-percussion").value == 0, "Settings lost after reload"): return
    if not await keypress(dialog.get_cancel_button(), KEY_SPACE): return
    var reloaded := await read_pointer_save()
    for key in ["CurrentDate","ChantPlans","MatchdayPlans","Fixtures","Transactions"]:
        if not check(saved.has(key) and saved[key] == reloaded.get(key), "Settings changed campaign " + key): return
    if not destination.is_empty():
        if not check(DirAccess.copy_absolute(save_path,destination.path_join("campaign-save.json")) == OK, "Cannot copy QA save"): return
    print("GODOT PHASE73 AUDIO PASS ",choose("EN","RU")," ",root.size," isolated controls, migration, reduced replay, unchanged outcomes")
    root.close_requested.emit()
