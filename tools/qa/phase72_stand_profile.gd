extends "phase71_stand_profile.gd"

# Keep the existing paid fixture, capture isolation, historical replay and
# ledger checks. Record additional timings on the same live frames.
var render_thread := -1

func measure(stage: Control, people: int, extent: float, label: String, viewport: RID) -> bool:
    if not need(stage.has_meta("trace72") and not folder.is_empty() and
            not OS.get_cmdline_args().has("--fixed-fps"), "Phase 7.2 requires live traced frames and a capture directory"): return false
    if OS.get_cmdline_user_args().has("--resize-study"):
        if people == 1008 and label == "repeat":
            return await resize_study(stage,people,extent)
        return true
    if render_thread < 0:
        RenderingServer.call_on_render_thread(func(): render_thread = OS.get_thread_caller_id())
    # Warm the exact size and occupancy before the first timed replay.
    if label == "first":
        stage.call("Stage", people, extent, profile_night(), mini(7, people))
        await RenderingServer.frame_post_draw
        stage.call("ReplayDeployment")
        var until := Time.get_ticks_msec() + 12000
        while stage.get_meta("playing",false) and Time.get_ticks_msec() < until:
            await RenderingServer.frame_post_draw
        if not need(not stage.get_meta("playing",false), "Warm replay failed"): return false
    var ticks := [0,0,0]
    var frames := []
    var current := [int(stage.get_meta("trace72")[0])]
    var begin := func(): ticks[0] = Time.get_ticks_usec()
    var render := func(): ticks[1] = Time.get_ticks_usec()
    var present := func():
        var now := Time.get_ticks_usec()
        var probe: PackedInt64Array = stage.get_meta("trace72")
        var redraw: bool = probe[0] != current[0]
        if stage.get_meta("playing",false) or ticks[2] > 0:
            frames.append([now, ticks[0], ticks[1], int(redraw), RenderingServer.get_frame_setup_time_cpu(),
                Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME),
                Performance.get_monitor(Performance.RENDER_TEXTURE_MEM_USED),
                Performance.get_monitor(Performance.RENDER_BUFFER_MEM_USED), probe])
            ticks[2] = now if stage.get_meta("playing",false) else -1
        current[0] = probe[0]
    process_frame.connect(begin)
    RenderingServer.frame_pre_draw.connect(render)
    RenderingServer.frame_post_draw.connect(present)
    var ok := await super.measure(stage,people,extent,label,viewport)
    process_frame.disconnect(begin)
    RenderingServer.frame_pre_draw.disconnect(render)
    RenderingServer.frame_post_draw.disconnect(present)
    if not ok: return false
    var record := {"main_tid": OS.get_main_thread_id(), "render_tid": render_thread, "frames": frames,
        "public": stage.get_meta("background_marks"), "poses": stage.get_meta("visible_poses"),
        "holders":stage.get_meta("positioned_holders"), "count": stage.get_meta("rendered_people"),
        "cells":stage.get_meta("deployed_cells"), "texture":str(root.get_texture().get_size())}
    var file := FileAccess.open(folder.path_join("trace-%04d-%s.json" % [people,label]),FileAccess.WRITE)
    if not need(file!=null, "Cannot write timing details"):return false
    file.store_string(JSON.stringify(record))
    file.close()
    return true

# Resizing reallocates the backing texture. Keep this stimulus outside the
# uninterrupted replay samples and wait for a real swap at each size.
func resize_study(stage: Control, people: int, extent: float) -> bool:
    stage.call("Stage", people, extent, false, 7)
    for i in 4: await RenderingServer.frame_post_draw
    var booked := int(stage.get_meta("deployed_cells"))
    var sizes := [Vector2i(1280,720),Vector2i(1600,900),Vector2i(1920,1080)]
    if OS.get_cmdline_user_args().has("--resize-1440"):
        sizes.append_array([Vector2i(2560,1440),Vector2i(1920,1080)])
    for next in sizes:
        await process_frame
        var started := Time.get_ticks_usec()
        root.size = next
        for i in 40:
            await RenderingServer.frame_post_draw
            if root.size == next: break
        var first_draw := Time.get_ticks_usec() - started
        for i in 4: await RenderingServer.frame_post_draw
        var pixels := root.get_texture().get_image()
        print("STAND RESIZE ",next," us=",first_draw," window=",root.size,
            " image=",pixels.get_size()," count=",stage.get_meta("rendered_people"),
            " cells=",stage.get_meta("deployed_cells"))
        if not need(root.size == next and pixels.get_size() == next
                and pixels.save_png(folder.path_join("resize-%d.png" % next.x)) == OK
                and stage.get_meta("rendered_people") == people
                and stage.get_meta("deployed_cells") == booked, "Resize invalidated the displayed record"):return false
    return true
