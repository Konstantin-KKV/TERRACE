extends "phase9_road_audio.gd"

# A post-mix recording of a private native run. Skip every staged loop.
var recorder:AudioEffectRecord
var exercised:=false

func tap(dialog:Window,control:Control,key:Key)->bool:
    control.grab_focus()
    await process_frame
    if not check(dialog.gui_get_focus_owner()==control,"No focus for "+str(control.name)):return false
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=key
        event.pressed=down
        if is_instance_valid(dialog):dialog.push_input(event)
        await process_frame
    return true

func travel_setting(mute:bool)->bool:
    if not await click("presentation-open",true):return false
    var prefs:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not check(prefs!=null and prefs.visible,"No options"):return false
    var fader:=prefs.find_child("presentation-volume-travel",true,false) as HSlider
    if not check(fader!=null and fader.value==(80 if mute else 0),"Lost travel volume"):return false
    if not await tap(prefs,fader,KEY_HOME if mute else KEY_END):return false
    if not await tap(prefs,prefs.get_ok_button(),KEY_SPACE):return false
    for i in 6:await process_frame
    var cfg:=ConfigFile.new()
    var bus:=AudioServer.get_bus_index("Travel")
    if not check(bus>0 and AudioServer.is_bus_mute(bus)==mute and
        cfg.load("user://presentation.cfg")==OK and cfg.get_value("presentation","travel_volume")==int(not mute)*100,
        "Lost applied travel setting"):return false
    for key in ["Environment","Interface","Stadium","Master"]:
        if not check(not AudioServer.is_bus_mute(AudioServer.get_bus_index(key)),"Also muted "+key):return false
    return true

func settled(expected:String,export_name:String="")->bool:
    if not await super.settled(expected,export_name):return false
    if not exercised and expected in ["Road","Travel"]:
        await create_timer(2.0).timeout
        if not await travel_setting(true) or not await super.settled("Silence"):return false
        if not await travel_setting(false) or not await super.settled(expected):return false
        await create_timer(2.2).timeout
        exercised=true
        print("GODOT TRAVEL FADER PASS ",expected," 80 -> mute -> 100")
    return true

func capacity(before:Dictionary)->bool:
    var folder:=OS.get_environment("TERRACE_CAPTURE_DIR")
    var path:=folder.path_join("trip.wav")
    if not check(folder.is_absolute_path() and not FileAccess.file_exists(path) and
        OS.get_cmdline_user_args().has("--procedural-audio"),"Need fresh, procedural recording"):return false
    recorder=AudioEffectRecord.new()
    recorder.format=AudioStreamWAV.FORMAT_16_BITS
    var index:=AudioServer.get_bus_effect_count(0)
    AudioServer.add_bus_effect(0,recorder)
    recorder.set_recording_active(true)
    var ok:=await super.capacity(before)
    recorder.set_recording_active(false)
    var recording:=recorder.get_recording()
    AudioServer.remove_bus_effect(0,index)
    if not ok:return false
    if not check(exercised and recording!=null and recording.stereo and recording.get_length()>5 and
        recording.save_to_wav(path)==OK,"Native route recording failed"):return false
    print("GODOT TRANSPORT MIX PASS ",recording.get_length(),"s ",recording.mix_rate,"Hz")
    return true
