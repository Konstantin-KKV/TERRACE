extends "phase8_second_sector_route.gd"

var cycles: Array=[]
var timings: Array=[]
var dimensions: Array=[]
var preset:=2

func seed_stand_display() -> bool:
    var flags:=OS.get_cmdline_user_args()
    if flags.has("--still-crowd"):preset=0
    elif flags.has("--reduced-smoke"):preset=1
    var config:=ConfigFile.new()
    config.set_value("presentation","reduced_smoke",int(preset<2))
    config.set_value("presentation","reduced_crowd_motion",int(preset==0))
    return need(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("user://"))==OK and
        not FileAccess.file_exists("user://presentation.cfg") and config.save("user://presentation.cfg")==OK,
        "Expected a new private presentation profile")

func exercise() -> void:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for i in 4:await process_frame
    await super.exercise()

func open_pair(key: String) -> bool:
    if not await super.open_pair(key):return false
    var bounds:=Rect2i(root.get_visible_rect())
    print("PAIR OPEN ",root.size," ",bounds," ",desk.position," ",desk.size)
    if not bounds.encloses(Rect2i(desk.position,desk.size)):
        await shot("pair-clipped")
        return need(false,"Second sector extends outside visible interface")
    return true

func resize_pair(size: Vector2i) -> bool:
    var t := Time.get_ticks_usec()
    root.size = size
    for i in 45:
        await RenderingServer.frame_post_draw
        if root.size == size: break
    var first := Time.get_ticks_usec()-t
    for i in 6: await RenderingServer.frame_post_draw
    var visible:=Rect2i(root.get_visible_rect())
    var pane:=Rect2i(desk.position,desk.size)
    dimensions.append({"requested":str(size),"texture":str(root.get_texture().get_size()),"us":first})
    print("PAIR RESIZE ",size," first=",first,"us viewport=",visible," desk=",pane)
    if not await shot("resize-%dx%d" % [size.x,size.y]):return false
    return need(root.size==size and visible.encloses(pane),"Paid review extends outside resized viewport")

func check_stage(key: String, revision: String, stored: bool) -> bool:
    if not await super.check_stage(key,revision,stored):return false
    if key!="07-played":return true
    var stamp:=FileAccess.get_sha256("user://campaign-save.json")
    var dest:=folder.path_join("played.json")
    if not need(stamp.length()==64 and not FileAccess.file_exists(dest) and
        DirAccess.copy_absolute(ProjectSettings.globalize_path("user://campaign-save.json"),dest)==OK and
        FileAccess.get_sha256(dest)==stamp,"Could not retain the isolated played campaign"):return false
    if not await replay_pair(0,true):return false
    for lighting in [0,4]:
        if not await replay_pair(lighting,false):return false
    var original:=root.size
    for size in [Vector2i(1280,720),Vector2i(2560,1440),Vector2i(1366,768),original]:
        if not await resize_pair(size):return false
    if not await cycle_pair(revision):return false
    var file:=FileAccess.open(folder.path_join("paired.json"),FileAccess.WRITE)
    if not need(file!=null,"Missing paired log"):return false
    file.store_string(JSON.stringify({"resolution":str(root.size),"preset":preset,
        "scale":root.content_scale_factor,"cycles":cycles,"timings":timings,
        "played":stamp,"resizes":dimensions}))
    file.close()
    # Base journey compares the complete saved state after leaving the modal.
    return true

func replay_pair(lighting:int, warm:bool) -> bool:
    if not await choose("light",lighting):return false
    var sides:=[named("pair-priority"),named("pair-extra")]
    for side in sides:
        if not need(side.get_meta("weather_study")==lighting and side.get_meta("rendered_people")==1,
            "Unexpected lighting or holder count"):return false
    var ticks:=PackedInt64Array()
    var until:=Time.get_ticks_msec()+12000
    var sampling:=func():
        if sides[0].get_meta("playing",false) or sides[1].get_meta("playing",false) or not ticks.is_empty():
            ticks.append(Time.get_ticks_usec())
    RenderingServer.frame_post_draw.connect(sampling)
    var ok:=await command("play")
    while ok and (sides[0].get_meta("playing",false) or sides[1].get_meta("playing",false)):
        if Time.get_ticks_msec()>=until:
            ok=false
            break
        await RenderingServer.frame_post_draw
    RenderingServer.frame_post_draw.disconnect(sampling)
    if not need(ok and ticks.size()>30 and ticks[-1]-ticks[0]>=3200000,"Incomplete paired deployment"):return false
    for side in sides:
        if not need(side.get_meta("deployed_cells")==10 and side.get_meta("positioned_holders")==1 and
            side.get_meta("visible_extent")==1.0 and not side.is_processing(),"Deployment did not settle"):return false
    var fallback:=OS.get_cmdline_user_args().has("--without-local-kit")
    for side in sides:
        if not need((side.get_meta("background_marks",0)>0)!=fallback,"Unexpected public illustration mode"):return false
    var entry:={"warm":warm,"light":lighting,"ticks":Array(ticks),"public":[
        sides[0].get_meta("background_marks",0),sides[1].get_meta("background_marks",0)]}
    print("PAIR PLAY ",lighting," ",ticks.size()," public=",entry.public)
    timings.append(entry)
    return true

func cycle_pair(revision:String) -> bool:
    var count:=24 if OS.get_cmdline_user_args().has("--soak") else 6
    for index in count:
        var stages:=[weakref(desk),weakref(named("pair-priority")),weakref(named("pair-extra"))]
        if index%2==1 and not await command("play"):return false
        if not await command("close"):return false
        for i in 4:await process_frame
        for handle in stages:
            if not need(handle.get_ref()==null,"Stale stage or desk after close"):return false
        var sample:={"nodes":get_node_count(),"orphans":Performance.get_monitor(Performance.OBJECT_ORPHAN_NODE_COUNT),
            "resources":Performance.get_monitor(Performance.OBJECT_RESOURCE_COUNT),
            "static":Performance.get_monitor(Performance.MEMORY_STATIC),
            "textures":Performance.get_monitor(Performance.RENDER_TEXTURE_MEM_USED),
            "buffers":Performance.get_monitor(Performance.RENDER_BUFFER_MEM_USED),
            "frame_connections":process_frame.get_connections().size(),
            "resize_connections":root.size_changed.get_connections().size()}
        var first:=[0]
        var draw:=func():
            var modal:=current_scene.find_child("pair-desk",true,false) as Window
            if first[0]==0 and modal and modal.visible:first[0]=Time.get_ticks_usec()
        RenderingServer.frame_post_draw.connect(draw)
        var started:=Time.get_ticks_usec()
        var shown:=await open_pair("matchday-pair")
        RenderingServer.frame_post_draw.disconnect(draw)
        if not shown or not need(first[0]>started,"No visible draw on reopening"):return false
        sample.open_us=first[0]-started
        cycles.append(sample)
        if not need(named("pair-extra").get_meta("design")==revision and
            named("pair-extra").get_meta("deployed_cells")==10 and named("pair-priority").get_meta("deployed_cells")==10,
            "Reopen lost the recorded pattern"):return false
    print("PAIR CYCLES ",count," first=",cycles.front()," last=",cycles.back())
    return true
