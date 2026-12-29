extends "terrace_display_chain_route.gd"

# Use this route in a visible window, without --qa-draw. The parent books a
# real design, reloads it and checks the ledger after the synthetic projections.
func percentile(samples: Array, fraction: float) -> float:
    return float(samples[maxi(0, ceili(samples.size() * fraction) - 1)]) if samples else 0.0

func profile_size() -> Vector2i:
    return Vector2i(1920,1080)

func profile_night() -> bool:
    return false

func profile_stand(stage: Control, people: int, extent: float, label: String) -> bool:
    if not need(OS.get_environment("TERRACE_TRACE_BENCH") == "1" and stage.has_meta("bench_bank_us")
            and stage.has_meta("bench_material_us"), "Build the instrumented client and set TERRACE_TRACE_BENCH=1"): return false
    if not need(root.size == profile_size() and DisplayServer.get_name() != "headless"
            and not OS.get_cmdline_user_args().has("--qa-draw"), "Require a visible viewport of size "+str(profile_size())): return false
    var previous_limit := Engine.max_fps
    if not OS.get_cmdline_user_args().has("--keep-cap"): Engine.max_fps = 0
    var viewport := root.get_viewport_rid()
    RenderingServer.viewport_set_measure_render_time(viewport,true)
    var counts := [people]
    if people == 1008 and label == "first": counts = [200, 600, 1008]
    for count in counts:
        if not await measure(stage, count, extent, label, viewport): return false
    RenderingServer.viewport_set_measure_render_time(viewport,false)
    Engine.max_fps = previous_limit
    return true

func measure(stage: Control, people: int, extent: float, label: String, viewport: RID) -> bool:
    var start := Time.get_ticks_usec()
    stage.call("Stage", people, extent, profile_night(), mini(7, people))
    await process_frame
    await RenderingServer.frame_post_draw
    var init_us := Time.get_ticks_usec() - start
    if not need(stage.get_meta("rendered_people",0) == people and stage.get_meta("positioned_holders",0) == mini(7, people),
        "Projection changed turnout or grips"): return false
    var feet: PackedVector2Array = stage.get_meta("holder_feet", PackedVector2Array())
    var paid_cells := int(stage.get_meta("deployed_cells"))
    var poses := int(stage.get_meta("visible_poses"))
    var times: Array = []
    var calls: Array = []
    var cpu: Array = []
    var gpu: Array = []
    var bank: Array = []
    var fabric: Array = []
    var redrawn := func():
        bank.append(float(stage.get_meta("bench_bank_us",0))/1000)
        fabric.append(float(stage.get_meta("bench_material_us",0))/1000)
    stage.draw.connect(redrawn)
    var begin := Time.get_ticks_usec()
    var previous := begin
    stage.call("ReplayDeployment")
    while stage.get_meta("playing", false) and Time.get_ticks_usec() - begin < 12000000:
        await RenderingServer.frame_post_draw
        var tick := Time.get_ticks_usec()
        times.append((tick - previous)/1000.0)
        previous = tick
        calls.append(int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)))
        cpu.append(RenderingServer.viewport_get_measured_render_time_cpu(viewport))
        gpu.append(RenderingServer.viewport_get_measured_render_time_gpu(viewport))
    stage.draw.disconnect(redrawn)
    if not need(not stage.get_meta("playing",false) and times.size()>8 and bank.size()>0
            and stage.get_meta("holder_feet")==feet and stage.get_meta("rendered_people")==people
            and stage.get_meta("deployed_cells")==paid_cells and stage.get_meta("visible_poses")==poses
            and is_equal_approx(stage.get_meta("visible_extent"),extent), "Replay incomplete or changed grips"): return false
    var stats := {
        "people": people, "label": label, "window":str(root.size), "stage":str(stage.size),
        "gpu":RenderingServer.get_video_adapter_name(), "limit":Engine.max_fps, "vsync":DisplayServer.window_get_vsync_mode(),
        "frames":times.size(), "stage_draws":bank.size(), "init_ms":init_us/1000.0, "extent":extent,
        "poses":stage.get_meta("visible_poses"), "public":stage.get_meta("background_marks",-1),
        "nodes":get_node_count(), "texture_bytes":int(Performance.get_monitor(Performance.RENDER_TEXTURE_MEM_USED)),
        "avg_fps":times.size()*1000000.0/(previous-begin),
        "redraw_hz":bank.size()*1000000.0/(previous-begin),
        "over_budget":times.filter(func(t): return t>1000.0/60).size()
    }
    var raw := {"frame_ms":times,"calls":calls,"cpu_ms":cpu,"gpu_ms":gpu,"crowd_ms":bank,"materials_ms":fabric}
    if not folder.is_empty():
        var file := FileAccess.open(folder.path_join("profile-%04d-%s.json" % [people,label]),FileAccess.WRITE)
        if not need(file!=null, "Cannot store sample series"):return false
        file.store_string(JSON.stringify(raw))
        file.close()
    for key in raw:
        var arr: Array = raw[key]
        arr.sort()
        stats[key] = [percentile(arr,.5),percentile(arr,.95),percentile(arr,.99),arr.max()]
    print("STAND BENCH ",JSON.stringify(stats))
    if people == 1008 and label == "repeat":
        # Label the synthetic projection only after the timed run. The receipt
        # beside it always retains the real historical figure.
        var study := Label.new()
        study.text = local("Render test · 1,008 people · 7 holders · 100%", "Проверка отрисовки · 1 008 человек · 7 держателей · 100%")
        study.mouse_filter = Control.MOUSE_FILTER_IGNORE
        study.add_theme_font_size_override("font_size",19)
        study.add_theme_color_override("font_color",Color("f7dfb0"))
        var paper := StyleBoxFlat.new()
        paper.bg_color = Color("10151b")
        paper.set_content_margin_all(7)
        study.add_theme_stylebox_override("normal",paper)
        stage.add_child(study)
        study.position = Vector2(12,12)
        if not await shot("dense-full"):return false
        study.queue_free()
    return true
