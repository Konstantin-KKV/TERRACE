extends "phase73_audio_route.gd"

# Compare the real Godot mixer feeds before and after the bus split.
# The historical game and linked payment are checked by the parent route.
func digest(stream:AudioStreamWAV)->String:
    var sha:=HashingContext.new()
    sha.start(HashingContext.HASH_SHA256)
    sha.update(stream.data)
    return sha.finish().hex_encode()

func reaction_probe()->bool:
    if not await super.reaction_probe():return false
    for key in ["Home","Visitors","Pulse","Drums","Applause","Air","Paper","Cloth","Whistle"]:
        var player:=host().get_node("StandSound"+key) as AudioStreamPlayer
        var sound:=player.stream as AudioStreamWAV
        if not check(sound!=null,"Missing PCM "+key):return false
        print("FEED ",key," ",sound.mix_rate," ",sound.data.size()," ",digest(sound)," ",player.bus)
    var manual:=current_scene.find_child("ChantAtmospherePlayback",true,false) as AudioStreamPlayer
    print("FEED Manual ",manual.stream.mix_rate," ",manual.stream.data.size()," ",digest(manual.stream)," ",manual.bus)
    return await independence() if OS.get_cmdline_user_args().has("--independent") else true

func set_gain(key:String,amount:int)->bool:
    if not await open_prefs():return false
    var slider:=pref("volume-"+key) as HSlider
    if not check(slider!=null,"Missing "+key):return false
    if not await keypress(slider,KEY_END if amount==100 else KEY_HOME):return false
    if amount>0 and amount<100:
        for i in amount/5:
            if not await keypress(slider,KEY_RIGHT):return false
    if not check(slider.value==amount,"Bad slider "+key):return false
    if not await apply_prefs():return false
    var cfg:=ConfigFile.new()
    var bus:=AudioServer.get_bus_index(key.capitalize())
    if not check(bus>0,"No bus "+key):return false
    var live:=0 if AudioServer.is_bus_mute(bus) else roundi(100*db_to_linear(AudioServer.get_bus_volume_db(bus)))
    if not check(live==amount and cfg.load(SETTINGS)==OK and cfg.get_value("presentation",key+"_volume")==amount,
        "Gain not persisted "+key):return false
    await create_timer(.32).timeout
    return true

func independence()->bool:
    var drums:=host().get_node("StandSoundDrums") as AudioStreamPlayer
    var applause:=host().get_node("StandSoundApplause") as AudioStreamPlayer
    var air:=host().get_node("StandSoundAir") as AudioStreamPlayer
    var whistle:=host().get_node("StandSoundWhistle") as AudioStreamPlayer
    var singing:=host().get_node("StandSoundPulse") as AudioStreamPlayer
    current_scene.call("SoundTerrace",255,2,.75,1,false,80)
    if not await wait_for("Stadium",{"Air":"Atmosphere","Pulse":"Chants","Drums":"Percussion","Applause":"Reactions"}):return false
    await create_timer(.5).timeout
    var initial:=singing.volume_db
    if not await set_gain("music",50):return false
    if not check(absf(singing.volume_db-initial)<.5 and singing.playing and drums.playing and applause.playing,
        "Group gain applied twice or stopped a feed"):return false
    if not await set_gain("music",0):return false
    if not check(not singing.playing and not drums.playing and applause.playing and air.playing,
        "Music mute leaked across reactions"):return false
    if not await set_gain("music",100) or not await set_gain("reactions",0):return false
    if not check(singing.playing and drums.playing and not applause.playing and air.playing,
        "Applause could not be muted independently"):return false
    current_scene.call("SoundTerrace",0,9,.2,.6,true,80)
    await create_timer(.4).timeout
    if not check(not whistle.playing,"Muted whistle started"):return false
    if not await set_gain("reactions",100):return false
    if not check(not whistle.playing,"Unmuting repeated the final whistle"):return false
    current_scene.call("SoundTerrace",255,2,.75,1,false,80)
    if not await wait_for("Stadium",{"Air":"Atmosphere","Drums":"Percussion","Applause":"Reactions"}):return false
    if not await set_gain("atmosphere",0) or not await set_gain("percussion",0):return false
    if not check(not air.playing and not drums.playing and applause.playing and singing.playing,
        "Missing independent match reaction"):return false
    current_scene.call("SoundTerrace",0,9,.2,.6,true,80)
    await create_timer(.42).timeout
    if not check(whistle.playing,"Muting effects took away the whistle"):return false
    current_scene.call("EndTerraceSound")
    if not await set_gain("atmosphere",100) or not await set_gain("percussion",100):return false
    print("GODOT REACTIONS PASS ",root.size," music half, mute, unmute, claps and one whistle")
    return await wait_for("Stadium",LAYERS)
