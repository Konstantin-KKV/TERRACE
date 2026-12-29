extends "phase73_audio_route.gd"

# Version 2 only had Stadium. Version 3 may have the old split controls
# and no Reactions key, or a separately chosen Reactions value.
func run()->void:
    var dir:="terrace-audio-profile-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    var path:=ProjectSettings.globalize_path(SETTINGS)
    if not check(path.get_base_dir().get_file()==dir and not FileAccess.file_exists(path) and
        DirAccess.make_dir_recursive_absolute(path.get_base_dir())==OK,"Settings not isolated"):return
    var args:=OS.get_cmdline_user_args()
    var cfg:=ConfigFile.new()
    var expected:={"Master":100,"Music":100,"Stadium":100,"Interface":60,"Chants":85,"Atmosphere":65,
        "Environment":80,"Travel":80,"Reactions":65,"Percussion":75}
    if not args.has("--defaults"):
        var gains:={"version":3,"percussion_volume":70,"atmosphere_volume":50,"music_volume":40}
        if args.has("--no-drums"):gains.percussion_volume=0
        if args.has("--no-air"):gains.atmosphere_volume=0
        if args.has("--chosen"):gains.reactions_volume=95
        if args.has("--master-off"):gains.master_volume=0
        expected.Percussion=gains.percussion_volume
        expected.Atmosphere=gains.atmosphere_volume
        expected.Music=40
        expected.Master=gains.get("master_volume",100)
        expected.Reactions=gains.get("reactions_volume",mini(expected.Percussion,expected.Atmosphere))
        if args.has("--legacy"):
            gains={"version":2,"stadium_volume":0}
            for key in ["Stadium","Percussion","Chants","Atmosphere","Reactions"]:expected[key]=0
            expected.Music=100
        for key in gains:cfg.set_value("presentation",key,gains[key])
        if not check(cfg.save(SETTINGS)==OK,"Cannot seed profile"):return
    russian=args.has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"No menu"):return
    await scene_changed
    for i in 12:await process_frame
    if not await open_prefs():return
    for key in expected:
        var bus:=AudioServer.get_bus_index(key)
        if not check(bus>=0,"No bus "+key):return
        var gain:=0 if AudioServer.is_bus_mute(bus) else roundi(100*db_to_linear(AudioServer.get_bus_volume_db(bus)))
        if not check(gain==expected[key],str(key," expected ",expected[key]," got ",gain)):return
        if key=="Master":continue
        var send:="Music" if key in ["Chants","Percussion"] else "Master"
        if not check(str(AudioServer.get_bus_send(bus))==send and AudioServer.get_bus_index(send)<bus and
            pref("volume-"+str(key).to_lower()).value==expected[key],"Wrong send or setting "+key):return
    if not await apply_prefs():return
    if not check(cfg.load(SETTINGS)==OK,"No settings"):return
    for key in expected:
        if not check(cfg.get_value("presentation",str(key).to_lower()+"_volume",-1)==expected[key],"Save lost "+key):return
    print("GODOT GROUPS PASS ",root.size," ",expected)
    root.close_requested.emit()
