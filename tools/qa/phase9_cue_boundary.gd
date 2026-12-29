extends "phase8_live_effects_route.gd"

# A fixed-time sample uses the programme already paid for on the home sheet.
# It cannot grant an edition or alter its terms. The fixture and archive below
# use the real review controls with no injected layers or timing.
func exposure(stage:Control, point:float)->int:
    stage.call("PresentAtmosphere",255,4,point,1.0)
    for i in 3:await process_frame
    await present_frame()
    return stage.get_meta("atmosphere_sources",-1)

func before_fixture()->bool:
    if not await super.before_fixture():return false
    var stage:=named("matchday-stand-stage")
    var record:=await snapshot()
    if not await adjust(stage,["reduced-crowd-motion"],255,0):return false
    var prior:=OS.get_cmdline_user_args().has("--prior")
    var sources:=[]
    for time in [0.0,0.48,1.0]:
        sources.append(await exposure(stage,time))
        if not await shot("03d-calm-"+str(sources.size()),stage,0.08):return false
    print("CUE BOUNDARIES ",sources)
    if not need(sources[1]>0 and (sources[0]>0)==prior and (sources[2]>0)==prior,
        "Expected static still between two clean endpoints"):return false
    if not await adjust(stage,["reduced-crowd-motion"],255,2):return false
    if not prior:
        if not need(stage.get_meta("light_motes")==0,"Calm crowd retained animated light"):return false
        if not await adjust(stage,["disable-flashes"],190,2):return false
        if await exposure(stage,.48)<=0:return need(false,"Paper vanished with light")
        if not need(stage.get_meta("light_motes")==0,"No-flash mode left bright marks"):return false
        if not await adjust(stage,["disable-flashes","reduced-smoke"],125,1):return false
        if await exposure(stage,.48)<=0:return need(false,"Lower budget dropped the full cue")
        if not need(stage.get_meta("light_motes")==0,"Low budget emitted extra marks"):return false
        if not await adjust(stage,["reduced-smoke"],255,2):return false
        var sources_full:=await exposure(stage,.48)
        var peak:int=stage.get_meta("light_motes",0)
        if not need(sources_full==sources[1] and peak>0 and peak<=4*sources_full,"Bright marks not bounded"):return false
        for i in 12:await process_frame
        if not need(stage.get_meta("light_motes")==peak,"Still sample advanced on its own"):return false
        if not await shot("03e-light",stage,.08):return false
        for at in [0.0,1.0]:
            if not need(await exposure(stage,at)==0 and stage.get_meta("light_motes")==0,"Light outlived cue"):return false
        print("CUE DRAW ",sources_full," occupied · ",peak," motes")
    if not await need_same(stage,record):return false
    print("GODOT CUE BOUNDARY PASS ",root.size," prior=",prior)
    return true

func need_same(stage:Control,record:Dictionary)->bool:
    stage.call("PresentAtmosphere",255,4,-1.0,1.0)
    for i in 5:await process_frame
    return need(record==await snapshot(),"Effects wrote to the order")

func after_fixture(state:Dictionary,loaded:bool)->bool:
    if not await super.after_fixture(state,loaded):return false
    var stage:=named("matchday-stand-stage")
    var prior:=OS.get_cmdline_user_args().has("--prior")
    var hi:=0
    var lit:=0
    var frames:=0
    var report:Dictionary=state.Choreographies.front()
    var mask:=16 if shortfall else 255
    var payment:String=report.Edition.Payment
    var people:=int(stage.get_meta("rendered_people"))
    if not await activate(named("matchday-replay") as Button):return false
    var deadline:=Time.get_ticks_msec()+20000
    while stage.get_meta("playing",false) and Time.get_ticks_msec()<deadline:
        await process_frame
        var sources:int=stage.get_meta("atmosphere_sources",0)
        var lights:int=stage.get_meta("light_motes",0)
        frames+=1
        if not need(stage.get_meta("atmosphere_cues")==mask and sources<=mini(people,10) and
            lights>=0 and lights<=4*sources,"Wrong replay or budget"):return false
        if sources>0:lit+=1
        hi=maxi(hi,lights)
    for i in 12:await process_frame
    var resting:int=stage.get_meta("atmosphere_sources",0)
    print("CUE END ",resting," lit=",lit," high=",hi," frames=",frames," loaded=",loaded," result=",report.Edition.Result)
    if not need(frames>12 and not stage.get_meta("playing") and (lit>0)!=shortfall and
        resting==int(prior and not shortfall) and stage.get_meta("light_motes",0)==0 and
        (hi>0)==(not prior and not shortfall),"Light persisted or never appeared"):return false
    if not await shot("12-at-rest" if loaded else "06-at-rest",stage,.08):return false
    if not prior:
        if not await activate(named("stand-open-review") as Button):return false
        var window:=current_scene.find_child("stand-review",true,false) as Window
        var index:=named("review-moment") as OptionButton
        for pos in [2,3,2]:
            if not await set_choice(index,pos):return false
            for i in 8:await process_frame
            var shown:bool=pos==2 and not shortfall
            var glow:int=stage.get_meta("light_motes")
            if not need(not window.get_meta("playing") and (glow>0)==shown and
                (stage.get_meta("atmosphere_sources")>0)==shown,"Wrong light after seeking"):return false
            for i in 12:await process_frame
            if not need(stage.get_meta("light_motes")==glow,"Paused cue drifted"):return false
        if not await press_review(window,"review-close"):return false
        for i in 6:await process_frame
        if not need(stage.get_meta("atmosphere_sources")==0 and stage.get_meta("light_motes")==0,
            "Closing the review restarted a finished display"):return false
    var after:=await snapshot()
    if not need(after==state and after.Transactions.filter(func(t):return t.Id==payment).size()==1,
        "Replay changed match or edition payment"):return false
    print("GODOT CUE END PASS ",root.size," shortfall=",shortfall," loaded=",loaded)
    return true
