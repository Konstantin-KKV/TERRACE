extends "phase72_stand_profile.gd"

# One isolated launch per display mode. See phase9_stand.py for the verifier.
# The shared booking, ledger and replay retain actual turnout and charge.
var level := 2
var particles := true
var size_id := Vector2i.ZERO

func profile_size() -> Vector2i:
    return size_id

func profile_night() -> bool:
    return OS.get_cmdline_user_args().has("--night-projection")

func seed_stand_display() -> bool:
    var flags:=OS.get_cmdline_user_args()
    var qualified:=0
    for key in ["--still-crowd","--reduced-smoke","--all-effects"]:
        if flags.has(key):
            level=["--still-crowd","--reduced-smoke","--all-effects"].find(key)
            qualified+=1
    var sizes:=0
    for target in [Vector2i(1280,720),Vector2i(1920,1080),Vector2i(2560,1440)]:
        if flags.has("--window-size=%dx%d" % [target.x,target.y]):
            size_id=target
            sizes+=1
    particles=not flags.has("--no-cues")
    if not need(sizes==1 and qualified==1 and not flags.has("--workshop-zoom") and
        flags.has("--keep-cap") and flags.has("--profile-stand") and flags.has("--club-print") and
        flags.has("--expanded-end") and flags.has("--unfurl") and not flags.has("--resize-study"),
        "Expected explicit size and effects, live paid fixture and replay"):return false
    var settings:=ConfigFile.new()
    settings.set_value("presentation","reduced_smoke",int(level<2))
    settings.set_value("presentation","reduced_crowd_motion",int(level==0))
    if not need(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("user://"))==OK and
        not FileAccess.file_exists("user://presentation.cfg") and settings.save("user://presentation.cfg")==OK,
        "Expected a new private presentation profile"):return false
    print("P9 STAND ",JSON.stringify({"width":size_id.x,"height":size_id.y,"quality":level,
        "night":profile_night(),"cues":particles}))
    return true

func profile_stand(stage: Control, people: int, extent: float, label: String) -> bool:
    stage.call("PresentAtmosphere",255 if particles else 0,8 if particles else 0,-1.0,1.0)
    if not need(stage.get_meta("atmosphere_quality",-1)==level and
        (stage.get_meta("atmosphere_cues",0)>0)==particles,"Effects setting not applied"):return false
    if not await super.profile_stand(stage,people,extent,label):return false
    if people==1008 and label=="repeat":stage.call("PresentAtmosphere",0,0,-1.0,1.0)
    return true

func measure(stage: Control, people: int, extent: float, label: String, viewport: RID) -> bool:
    if label=="first":
        var started:=Time.get_ticks_usec()
        stage.call("Stage",people,extent,profile_night(),mini(7,people))
        await stage.draw
        await RenderingServer.frame_post_draw
        print("STAND FIRST PROJECTION ",people," us=",Time.get_ticks_usec()-started)
    if not await super.measure(stage,people,extent,label,viewport):return false
    if not need(stage.get_meta("night") == profile_night() and root.size==size_id and
        stage.get_meta("atmosphere_quality")==level,"Presentation drifted during replay"):return false
    print("P9 DISPLAY ",JSON.stringify({"people":people,"attempt":label,"night":stage.get_meta("night"),
        "quality":stage.get_meta("atmosphere_quality"),"mask":stage.get_meta("atmosphere_cues"),
        "holders":stage.get_meta("positioned_holders"),"lights":stage.get_meta("atmosphere_sources",0)}))
    return true
