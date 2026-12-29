extends "phase9_pair_study.gd"

# Only for diagnostic runs. Keep CPU probes outside the baseline timings.
func replay_pair(lighting:int,warm:bool)->bool:
    if warm:return await super.replay_pair(lighting,true)
    var sides:=[named("pair-priority"),named("pair-extra")]
    if not need(sides[0].has_meta("trace72") and sides[1].has_meta("trace72"),
        "Expected TERRACE_TRACE_BENCH=1"):return false
    var samples:=[]
    var clocks:=[0,0]
    var start:=func():clocks[0]=Time.get_ticks_usec()
    var setup:=func():clocks[1]=Time.get_ticks_usec()
    var sample:=func():
        if sides[0].get_meta("playing",false) or sides[1].get_meta("playing",false):
            samples.append([Time.get_ticks_usec(),clocks[0],clocks[1],
                sides[0].get_meta("trace72"),sides[1].get_meta("trace72"),
                Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
                Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)])
    process_frame.connect(start)
    RenderingServer.frame_pre_draw.connect(setup)
    RenderingServer.frame_post_draw.connect(sample)
    var finished:=await super.replay_pair(lighting,false)
    process_frame.disconnect(start)
    RenderingServer.frame_pre_draw.disconnect(setup)
    RenderingServer.frame_post_draw.disconnect(sample)
    if not finished:return false
    var file:=FileAccess.open(folder.path_join("profile-%d.json"%lighting),FileAccess.WRITE)
    if not need(file!=null and samples.size()>30,"No paired profile"):return false
    file.store_string(JSON.stringify(samples))
    file.close()
    print("PAIR PROFILE ",lighting," ",samples.size()," engine limit ",Engine.max_fps)
    return true
