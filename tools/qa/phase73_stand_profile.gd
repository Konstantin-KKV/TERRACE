extends "phase72_stand_profile.gd"

# Keep the real four-layer design route, paid receipt and all 7.2 counters.
# The additional projection exists only on the current stand control.
func profile_stand(stage: Control, people: int, extent: float, label: String) -> bool:
    var quality := 1 if OS.get_cmdline_user_args().has("--low-atmosphere") else 2
    stage.call("PresentAtmosphere",255,8,-1.0,quality,1.0)
    var ok := await super.profile_stand(stage,people,extent,label)
    if not ok: return false
    if people == 1008 and label == "repeat":
        print("STAND EFFECTS ", stage.get_meta("atmosphere_sources"), " sources, ",
            stage.get_meta("atmosphere_flags"), " flags, ",stage.get_meta("atmosphere_scarves")," scarves")
        if not need(stage.get_meta("atmosphere_sources",0)>0 and stage.get_meta("atmosphere_scarves",0)>0 and
                stage.get_meta("atmosphere_flags",0)>0, "Missing combined atmosphere"): return false
        stage.call("PresentAtmosphere",0,0,-1.0,2,1.0)
    return true
