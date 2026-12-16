extends "phase73_matchday_route.gd"

# Buy a full programme using the ordinary display journey. Never change the
# fixture or reopen its renderer to apply presentation settings.
func adjust(stage:Control, switches:Array, mask:int, quality:int, apply:=true)->bool:
    if not named("presentation-open").is_visible_in_tree() and not await activate(named("campaign-tools") as Button):return false
    if not await activate(named("presentation-open") as Button):return false
    var panel:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not need(panel!=null and panel.visible,"Missing settings window"):return false
    for key in switches:
        if not await press_review(panel,"presentation-"+key):return false
    if not await press_review(panel,"presentation-apply" if apply else "presentation-cancel"):return false
    for i in 6:await process_frame
    if not need(is_instance_valid(stage) and named("matchday-stand-stage")==stage,"Stadium replaced"):return false
    var obs:=[stage.get_meta("atmosphere_cues"),stage.get_meta("atmosphere_quality")]
    return need(obs==[mask,quality],"Stale live effects after "+str(switches)+" observed "+str(obs))

func before_fixture()->bool:
    if not await super.before_fixture():return false
    var stage:=named("matchday-stand-stage")
    var state:=await snapshot()
    if not need(stage.get_meta("atmosphere_cues")==255,"Full display not visible"):return false
    if not await adjust(stage,["reduced-smoke"],125,1):return false
    if not await adjust(stage,["reduced-lighting"],60,1):return false
    if not await adjust(stage,["reduced-motion"],60,0):return false
    if not await shot("03c-reduced",named("stand-camera-bar"),.02):return false
    if not await adjust(stage,["reduced-lighting","reduced-motion"],60,0,false):return false
    if not await adjust(stage,["reduced-lighting","reduced-motion","disable-flashes"],60,1):return false
    if not await adjust(stage,["reduced-smoke"],190,2):return false
    if not await adjust(stage,["disable-flashes"],255,2):return false
    if not await shot("03d-restored",named("stand-camera-bar"),.02):return false
    if not need(await snapshot()==state,"Live display settings changed the payment or campaign"):return false
    print("GODOT LIVE EFFECTS PASS ",local("EN","RU")," ",root.size," 255 125 60 cancel 190 255")
    return true

func after_fixture(state:Dictionary,loaded:bool)->bool:
    if not await super.after_fixture(state,loaded):return false
    if loaded:
        print("GODOT LIVE REVIEW PASS ",local("EN","RU")," ",root.size," saved and reviewed")
    return true
