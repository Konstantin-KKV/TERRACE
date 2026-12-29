extends "phase73_matchday_route.gd"

# Observe post-draw on the live clock. Never step simulation or force rendered frames.
var tape: FileAccess
var monitor: Window
var light: OptionButton
var bank: Control
var start_us := 0
var last_us := -1
var frames := 0
var moments := {}

func record() -> void:
    if failed: return
    var tick := Time.get_ticks_usec() - start_us
    if last_us >= 0 and tick-last_us < 30500: return
    var frame := root.get_texture().get_image()
    var path := folder.path_join("frames/%05d.jpg" % frames)
    if not need(frame != null and frame.get_size()==root.size and frame.save_jpg(path,.95)==OK,"Native frame capture failed"):return
    var beat := str(monitor.get_meta("moment"))
    var mood := int(bank.get_meta("crowd_mood"))
    if monitor.get_meta("playing"): moments[beat]=mood
    tape.store_line("%d,%d,%d,%s,%d,%d,%d" % [frames,tick,light.selected,beat,mood,int(monitor.get_meta("playing")),bank.get_meta("weather_study")])
    frames+=1
    last_us=tick

func performances() -> bool:
    for study in [0,4]:
        moments.clear()
        if study==4:
            if not await set_choice(light,4) or not await press_review(monitor,"review-play"):return false
        if not need(monitor.get_meta("playing") and monitor.get_meta("moment")=="Arrival","Expected a fresh playback"):return false
        while monitor.get_meta("playing") and not failed and Time.get_ticks_usec()-start_us<90000000:
            await process_frame
        print("TAKE ",study," ",moments," frames=",frames)
        if not need(not failed and moments.has("Display") and moments.get("OurGoals")==8 and
            moments.get("Whistle")==9 and moments.has("Response"),"Missing continuous display and crowd reaction"):return false
    while not failed and last_us < 61200000 and Time.get_ticks_usec()-start_us<90000000:
        await process_frame
    return need(not failed and last_us>=60000000,"Short take")

func after_fixture(state: Dictionary, loaded: bool) -> bool:
    if loaded: return await super.after_fixture(state,true)
    var order: Dictionary = state.Choreographies[0]
    bank=named("matchday-stand-stage")
    if not need(shortfall and int(order.Outcome.Result)==1 and bank.get_meta("edition_result")=="ClothOnly"
        and bank.get_meta("art_revision")==int(order.Design.Revision) and bank.get_meta("coverage")>0.0
        and bank.get_meta("coverage")<1.0,"Expected a paid, partially raised design"):return false
    if not need(root.gui_embed_subwindows and DisplayServer.get_name()!="headless" and
        not folder.is_empty() and DirAccess.make_dir_absolute(folder.path_join("frames"))==OK,"Need a native viewport and a new take"):return false
    if not await activate(named("stand-open-review") as Button):return false
    for i in 4:await process_frame
    monitor=current_scene.find_child("stand-review",true,false) as Window
    light=named("review-light") as OptionButton
    if not need(monitor!=null and monitor.visible and monitor.size==Vector2i(root.get_visible_rect().size),"Review bounds mismatch "+str(root.size)+" vs "+str(monitor.size if monitor!=null else Vector2i.ZERO)):return false
    if not await set_choice(light,0):return false
    tape=FileAccess.open(folder.path_join("frames.csv"),FileAccess.WRITE)
    if not need(tape!=null,"Missing timing log"):return false
    tape.store_line("frame,us,light,moment,mood,playing,study")
    start_us=Time.get_ticks_usec()
    RenderingServer.frame_post_draw.connect(record)
    var ok:=await performances()
    RenderingServer.frame_post_draw.disconnect(record)
    tape.close()
    if not ok or not await press_review(monitor,"review-close"):return false
    for i in 3: await process_frame
    if not need(bank.is_visible_in_tree() and state==await snapshot(),"Playback altered campaign state"):return false
    print("LIVE TAKE PASS ",frames," frames, ",last_us," us. Coverage ",bank.get_meta("coverage"))
    return true
