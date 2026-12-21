extends "phase72_stand_profile.gd"

# Match the 7.3 combined scene via the current four-argument Godot method.
# The opening draw from club_print and these first projections are separate
# from the warmed replay intervals collected by phase72.
func profile_stand(stage: Control, people: int, extent: float, label: String) -> bool:
    stage.call("PresentAtmosphere",255,8,-1.0,1.0)
    if not need(stage.get_meta("atmosphere_quality",-1)==2, "Full effects required for baseline"): return false
    var ok := await super.profile_stand(stage,people,extent,label)
    if not ok: return false
    if people == 1008 and label == "repeat":
        print("STAND EFFECTS ", stage.get_meta("atmosphere_sources"), " sources, ",
            stage.get_meta("atmosphere_flags"), " flags, ",stage.get_meta("atmosphere_scarves")," scarves")
        if not need(stage.get_meta("atmosphere_sources",0)>0 and stage.get_meta("atmosphere_scarves",0)>0 and
                stage.get_meta("atmosphere_flags",0)>0, "Missing combined atmosphere"): return false
        stage.call("PresentAtmosphere",0,0,-1.0,1.0)
    return true

func measure(stage: Control, people: int, extent: float, label: String, viewport: RID) -> bool:
    if label=="first" and not OS.get_cmdline_user_args().has("--resize-study"):
        var started := Time.get_ticks_usec()
        stage.call("Stage",people,extent,false,mini(7,people))
        await stage.draw
        await RenderingServer.frame_post_draw
        var elapsed := Time.get_ticks_usec()-started
        if not need(stage.get_meta("rendered_people",-1)==people, "Wrong opening projection"): return false
        print("STAND FIRST PROJECTION ",people," us=",elapsed)
    return await super.measure(stage,people,extent,label,viewport)
