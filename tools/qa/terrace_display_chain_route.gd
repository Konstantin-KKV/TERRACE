extends SceneTree

var ru: bool
var folder: String
var failed := false
var wave := false
var shortfall := false
var film := false
var use_mouse := false

# Some desktop compositors stop presenting a window hidden by another QA instance.
# Draw into the real viewport in that case, without waiting for a window swap.
func present_frame() -> void:
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw

func _initialize() -> void:
    run.call_deferred()

func need(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func local(en: String, russian: String) -> String:
    return russian if ru else en

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func button(en: String, russian: String) -> Button:
    for node in current_scene.find_children("*", "Button", true, false):
        if node.is_visible_in_tree() and node.text == local(en, russian):
            return node
    return null

func activate(target: Button) -> bool:
    if not need(target != null and target.is_visible_in_tree() and not target.disabled, "Unavailable action: " + str(target)):
        return false
    target.grab_focus()
    await process_frame
    var sight := named("campaign-scroll") as ScrollContainer
    if sight and sight.is_ancestor_of(target):
        sight.ensure_control_visible(target)
    await process_frame
    var called := [false]
    target.pressed.connect(func(): called[0] = true, CONNECT_ONE_SHOT)
    for is_down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = is_down
        root.push_input(event)
        await process_frame
    return need(called[0], "Keyboard failed to activate " + str(target))

func shot(key: String, anchor: Control = null, offset := 0.1) -> bool:
    for i in 3: await process_frame
    if anchor != null:
        if not need(anchor.is_visible_in_tree(), "Missing visible frame " + key): return false
        var area := named("campaign-scroll") as ScrollContainer
        if area != null and area.is_ancestor_of(anchor):
            # Records refreshes its paper and possibly changes column height after the initial focus handoff.
            for i in 3:
                area.scroll_vertical += roundi(anchor.global_position.y-area.global_position.y-area.size.y*offset)
                await process_frame
            var clip := area.get_global_rect()
            if not need(anchor.get_global_rect().intersects(clip), "Stage outside the campaign page: "+key): return false
    if not folder.is_empty() and DisplayServer.get_name() != "headless":
        await present_frame()
        if not need(root.get_texture().get_image().save_png(folder.path_join(key + ".png")) == OK, "Could not capture " + key): return false
    if film:
        for i in 30: await process_frame
    return true

func pointer_action(target: Button) -> bool:
    var area := named("campaign-scroll") as ScrollContainer
    area.ensure_control_visible(target)
    for i in 5: await process_frame
    var centre := target.get_global_rect().get_center()
    var strip:=named("design-job-strip")
    if strip and strip.is_visible_in_tree() and not strip.is_ancestor_of(target) and strip.get_global_rect().has_point(centre):
        area.scroll_vertical-=ceili(strip.get_global_rect().end.y-target.get_global_rect().position.y+4)
        for i in 4:await process_frame
        centre=target.get_global_rect().get_center()
    var called := [false]
    target.pressed.connect(func(): called[0] = true, CONNECT_ONE_SHOT)
    var motion := InputEventMouseMotion.new()
    motion.position = centre
    motion.global_position = centre
    root.push_input(motion, true)
    # Read the native hit before the next OS mouse event can replace our injected motion.
    # The button must still receive both events and emit pressed.
    var hit:=root.gui_get_hovered_control()
    print("ORDER POINTER ",target.name," ",centre," hit=",hit.name if hit else "<none>"," bounds=",target.get_global_rect())
    if not need(hit==target and target.get_global_rect().has_point(centre),"Pointer missed "+target.name):
        await shot("miss-"+str(target.name))
        return false
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = centre
        event.global_position = centre
        event.button_index = MOUSE_BUTTON_LEFT
        event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        event.pressed = down
        root.push_input(event,true)
        await process_frame
    return need(called[0], "Pointer did not open the earlier design")

func gid(value: Variant) -> String:
    if value is Dictionary: value = value.get("Value","")
    return str(value).replace("-","").to_lower()

func open_filed_source(id: String) -> bool:
    if not await activate(named("nav-records") as Button): return false
    var index := named("archive-records") as ItemList
    var file := named("archive-open-document")
    for row in index.item_count:
        index.select(row)
        index.item_selected.emit(row)
        if gid(file.get_meta("history_id","")) == id:
            return await activate(button("Open the fixture record  →", "Открыть запись матча  →"))
    return need(false,"Saved display report missing from the group's archive")

func check_sources(display: Dictionary, result: Dictionary, design: Dictionary, state: Dictionary, reloaded: bool) -> bool:
    var page := named("home-display-result")
    var people: int = result.OrganizerParticipantIds.size()+result.PartnerParticipantIds.size()
    var figure := named("home-display-attendance")
    var receipt := named("home-display-original-order") as Button
    var report := named("home-display-outcome-record") as Button
    var confirmed := gid(display.ConfirmationHistoryId)
    var finished := gid(result.HistoryId)
    if not need(page != null and page.is_visible_in_tree() and gid(page.get_meta("display_id"))==gid(display.Id)
        and gid(page.get_meta("fixture_id"))==gid(display.FixtureId) and gid(page.get_meta("design_id"))==gid(design.Id)
        and int(page.get_meta("revision"))==1 and str(page.get_meta("sector_id"))==display.Design.SectorId
        and int(figure.get_meta("participants"))==people and int(figure.get_meta("quality"))==int(result.Quality)
        and confirmed!=finished and gid(receipt.get_meta("history_id"))==confirmed and gid(report.get_meta("history_id"))==finished,
        "Played sector, paid revision, count, quality or source IDs do not agree"): return false
    if not need(people < int(display.MinimumParticipants) if shortfall else people >= int(display.MinimumParticipants),
        "The booked design did not reach the requested real outcome branch"): return false
    if not need((int(result.Result)<2) == shortfall, "Displayed result class contradicts the participation threshold"): return false
    var source: Array = state.History.filter(func(h): return gid(h.Id)==confirmed)
    var actual: Array = state.History.filter(func(h): return gid(h.Id)==finished)
    if not need(source.size()==1 and actual.size()==1 and source[0].Date==display.ConfirmedOn and actual[0].Date==result.ResolvedOn
        and source[0].RelatedEntityIds.has(display.TransactionId) and source[0].RelatedEntityIds.has(display.FixtureId)
        and actual[0].RelatedEntityIds.has(display.FixtureId), "Wrong dated archival sources"): return false
    if not await shot("08-reloaded-display" if reloaded else "05-played-display",page): return false
    if not await activate(receipt) or not need(gid(named("archive-open-document").get_meta("history_id","")) == confirmed,"Opened a different original order"): return false
    if not await shot("09-reloaded-order" if reloaded else "06-original-order",named("archive-desk"),0.03): return false
    if not await activate(button("Open the fixture record  →","Открыть запись матча  →")): return false
    if not await activate(named("home-display-outcome-record") as Button) or not need(gid(named("archive-open-document").get_meta("history_id",""))==finished,"Opened a different played report"): return false
    if not reloaded and not await shot("07-outcome-source",named("archive-desk"),0.03): return false
    return true

func snapshot() -> Dictionary:
    if not await activate(button("Save", "Сохранить")):
        return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    return data if data is Dictionary else {}

func move_cut(steps: int) -> void:
    var canvas := named("design-canvas")
    canvas.grab_focus()
    for i in steps:
        for down in [true, false]:
            var key := InputEventKey.new()
            key.keycode = KEY_RIGHT
            key.pressed = down
            root.push_input(key)
    await process_frame

# Import only into this process's fresh QA profile. Each invocation starts a new engine.
func attendance() -> void:
    var source := OS.get_environment("TERRACE_ATTENDANCE_SLOT")
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not need(source.is_absolute_path() and not FileAccess.file_exists(path), "Expected an isolated attendance slot"): return
    DirAccess.make_dir_recursive_absolute(path.get_base_dir())
    if not need(DirAccess.copy_absolute(source, path) == OK, "Could not stage attendance case"): return
    for cycle in 2:
        if not await activate(button("Load","Загрузить")): return
        for elapsed in 900:
            await process_frame
            if named("campaign-loading") == null: break
        if not need((named("campaign-status") as Label).text == local("Campaign loaded.","Кампания загружена."), "Load failed"): return
        var state := await snapshot()
        var plans: Array = state.MatchdayPlans
        var shows: Array = state.Choreographies
        var expected := -1
        var known := false
        if not shows.is_empty() and shows[0].Outcome != null:
            expected = shows[0].Outcome.OrganizerParticipantIds.size()
            if not await open_filed_source(gid(shows[0].Outcome.HistoryId)): return
        elif not plans.is_empty() and plans[0].Outcome != null:
            if not await open_filed_source(gid(plans[0].Outcome.HistoryId)): return
        else:
            if not await activate(named("nav-matchday") as Button): return
            var selected := false
            for post in current_scene.find_children("*","Button",true,false):
                if post.is_visible_in_tree() and post.get_meta("fixture_id","")==gid(state.Fixtures[0].Id):
                    if not await activate(post as Button):return
                    selected = true
                    break
            if not need(selected, "Home fixture missing from match rail"): return
        if not plans.is_empty() and plans[0].Outcome != null:
            known = true
            expected = plans[0].Outcome.AttendeeIds.size()
        var stage := named("matchday-stand-stage")
        if not need(stage != null, "Missing stand"): return
        if not await shot("attendance-"+str(cycle),stage,0.2):return
        await present_frame()
        var actual := int(stage.get_meta("rendered_people",-1))
        print("ATTENDANCE expected=",expected," stage=",actual," reading=",stage.accessibility_name)
        if expected >= 0 and not need(expected == actual, "Attendance differs from saved record"): return
        if known and not need(stage.accessibility_name.contains(str(expected)), "Recorded attendance missing from caption"): return
        if state.Fixtures[0].get("Result") != null and plans.is_empty() and shows.is_empty():
            if not need(actual == 0 and stage.accessibility_name == local("No attendance recorded","Явка не учитывалась"), "Unknown turnout displayed as a fact"): return
        if not shows.is_empty() and plans.is_empty() and shows[0].Outcome != null:
            if not need(stage.accessibility_name.contains(local("unknown","неизвестна")), "Holders passed off as attendance"): return
    print("GODOT ATTENDANCE PASS")

# E03 runs the ordinary booking route in the same campaign as the council decision.
# A second Godot process reads the exact bytes exported at the end of this run.
func council_to_order() -> bool:
    var initial := await snapshot()
    if not await activate(named("nav-records") as Button) or not await shot("01a-cash", named("archive-desk")): return false
    if not await activate(named("nav-matchday") as Button) or not await shot("01b-fixture"): return false
    if not await activate(named("nav-group") as Button): return false
    if not await activate(named("assembly-raise-club-funded-materials") as Button): return false
    if not await shot("01c-motion", named("council-question")): return false
    if not await activate(named("assembly-review-action") as Button): return false
    var terms := named("assembly-policy-commitment") as OptionButton
    if not need(terms != null and terms.is_visible_in_tree() and terms.item_count == 3, "Missing settlement terms"): return false
    terms.select(1)
    terms.item_selected.emit(1)
    if not await activate(button("Put this settlement to those who decide", "Вынести условия соглашения на решение")): return false
    var agreed := await snapshot()
    if not need(agreed.PolicyDisputes.size() == 1 and agreed.Transactions == initial.Transactions, "A policy settlement charged cash"): return false
    var motion: Dictionary = agreed.PolicyDisputes[0]
    var effect := named("council-materials-terms")
    if not need(effect != null and effect.is_visible_in_tree() and motion.SettledHistoryId != null and gid(effect.get_meta("history_id")) == gid(motion.SettledHistoryId), "Wrong decision receipt"): return false
    if not await shot("01d-decision",effect): return false
    print("E03 01-08 decision=",motion.SettledHistoryId," cash unchanged")
    return await pointer_action(named("council-cost-stand") as Button)

func replay_journey() -> void:
    var source := OS.get_environment("TERRACE_RECEIPT")
    var dest := ProjectSettings.globalize_path("user://campaign-save.json")
    if not need(source.is_absolute_path() and not FileAccess.file_exists(dest), "Expected a new replay profile"): return
    DirAccess.make_dir_recursive_absolute(dest.get_base_dir())
    if not need(DirAccess.copy_absolute(source,dest) == OK, "Cannot stage the E03 receipt"): return
    var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(source))
    if not await activate(button("Load","Загрузить")):return
    for i in 900:
        await process_frame
        if named("campaign-loading") == null: break
    if not need(named("campaign-status").text == local("Campaign loaded.","Кампания загружена."),"Restart failed"):return
    var after := await snapshot()
    if OS.get_cmdline_user_args().has("--withdraw-display"):
        if not await restored_withdrawal(before,after,"08-withdrawn-restarted"): return
        print("GODOT DISPLAY WITHDRAWAL RESTART PASS ",local("EN","RU")," · debit ",after.Choreographies[0].TransactionId)
        return
    for field in ["Choreographies","StandDesigns","PolicyDisputes","Transactions","Organizations","MatchdayPlans","History","CurrentDate"]:
        if not need(before[field] == after[field], "Changed on restart: "+field):return
    var order: Dictionary = after.Choreographies[0]
    if not await open_filed_source(gid(order.Outcome.HistoryId)):return
    if not await check_material_lot(after,"25-lot-restarted"): return
    if not await shot("25-restarted",named("matchday-stand-stage"),0.15):return
    print("GODOT E03 RESTART PASS ", order.Outcome.HistoryId)

func check_camera(proof: Control, expected: int) -> bool:
    var camera := named(str(proof.name) + "-wide") as Button
    var venue: String = proof.get_meta("preview_venue", "")
    var coverage: float = proof.get_meta("coverage")
    for wide in [true, false]:
        if not await activate(camera): return false
        if DisplayServer.get_name() != "headless": await present_frame()
        if not need(proof.get_meta("wide_view") == wide and proof.get_meta("preview_venue", "") == venue
            and proof.get_meta("coverage") == coverage and proof.get_meta("rendered_people") == expected,
            "Changing view altered the stand"): return false
        if wide and not await shot(str(proof.name)+"-wide"): return false
    return true

func inspect_stand(proof: Control, expected: int) -> bool:
    var lens := named(str(proof.name) + "-lens") as OptionButton
    if not need(lens != null and lens.item_count == 4, "Missing section lenses"): return false
    var coverage: float = proof.get_meta("coverage")
    for item in [1, 2, 3, 0]:
        lens.select(item)
        lens.item_selected.emit(item)
        await process_frame
        await present_frame()
        if not need(proof.get_meta("lens") == item and proof.get_meta("rendered_people") == expected and proof.get_meta("coverage") == coverage, "Detail view changed attendance or cloth"): return false
        if item > 0 and not await shot(str(proof.name)+"-detail-"+str(item), proof, .2): return false
    return true

func studies(proof: Control) -> bool:
    var registration := named("design-technical-drawer") as FoldableContainer
    var rehearsal := named("preview-drawer") as FoldableContainer
    if not need(registration != null and rehearsal != null,"Missing studio disclosure controls"): return false
    registration.folded = false
    rehearsal.folded = false
    await process_frame
    var guides := named("design-guides") as Button
    if not await activate(guides) or not need(guides.button_pressed, "Missing guides"): return false
    var density := named("preview-crowd") as OptionButton
    var sky := named("preview-weather") as OptionButton
    if not need(density != null and sky != null and proof.get_meta("gesture_count") == (proof.get_meta("cutout_count",0) if proof.get_meta("cutout_count",0) in [12,36] else 16), "Missing rehearsal controls or gestures"): return false
    for i in [0, 1, 2, 4, 3]:
        density.select(i)
        density.item_selected.emit(i)
        var weather: int = [0, 1, 2, 0, 1][i]
        sky.select(weather)
        sky.item_selected.emit(weather)
        await process_frame
        await present_frame()
        if not need(proof.get_meta("rendered_people") == [0,252,504,806,1008][i] and proof.get_meta("weather_study") == weather, "Incorrect coverage in rehearsal"): return false
        if not await shot("rehearsal-"+str(i),proof,.22): return false
    if OS.get_cmdline_user_args().has("--drill"):
        var chorus := named("preview-chant") as OptionButton
        var fabric := named("preview-unroll") as OptionButton
        if not need(chorus != null and fabric != null, "Rehearsal controls unavailable"): return false
        var earlier_pieces := -1
        for i in [0,1,2,3,4]:
            var pose := int([0,2,1,2,0][i])
            chorus.select(pose)
            chorus.item_selected.emit(pose)
            fabric.select(i)
            fabric.item_selected.emit(i)
            await process_frame
            await present_frame()
            if not need(proof.get_meta("rendered_people") == 806 and proof.get_meta("chant") == pose and is_equal_approx(proof.get_meta("coverage"),i/4.0), "Rehearsal changed attendance or spread"): return false
            var pieces := int(proof.get_meta("deployed_cells", -1))
            if not need((pieces == 0 if i == 0 else pieces > earlier_pieces), "The raised artwork does not follow the rehearsal fraction"): return false
            earlier_pieces = pieces
            if not await shot("unroll-"+str(i),proof,.22): return false
    if not await activate(guides) or not need(not guides.button_pressed, "Guides did not retract"): return false
    registration.folded = true
    rehearsal.folded = true
    return await inspect_stand(proof,806)

func check_batch(list: ItemList) -> bool:
    var undo := named("design-layer-undo") as Button
    var flip := named("design-batch-flip") as Button
    for i in [2,3]:
        list.select(i)
        list.item_selected.emit(i)
        if not await activate(named("design-link") as Button): return false
    if not await activate(named("design-lock") as Button): return false
    if not need(flip.disabled and undo.disabled and (named("design-layer-remove") as Button).disabled, "Pin was bypassed"): return false
    if not await activate(named("design-lock") as Button): return false
    if not await activate(flip): return false
    if not need("[R]" in list.get_item_text(2) and "[R]" in list.get_item_text(3) and not "[R]" in list.get_item_text(1), "Reflect selection"): return false
    if not await shot("paired-cuts",list): return false
    if not await activate(undo) or not need(not "[R]" in list.get_item_text(2) and not "[R]" in list.get_item_text(3), "Single-step undo"): return false
    if not await activate(named("design-batch-copy") as Button) or not need(list.item_count == 6, "Copy pair"): return false
    if not await activate(named("design-batch-up") as Button): return false
    if not await activate(undo) or not await activate(undo) or not need(list.item_count == 4, "Undo pair"): return false
    return true

# The stress case changes the view only. It never writes additional spectators or
# changes an order. The archived result and the exact slot are checked afterwards.
func profile_stand(stage: Control, people: int, extent: float, label: String) -> bool:
    if not need(stage.has_method("Stage") and stage.has_method("ReplayDeployment"), "Stand cannot be profiled"): return false
    var started := Time.get_ticks_usec()
    stage.call("Stage", people, extent, false, mini(7, people))
    await process_frame
    await present_frame()
    var first := Time.get_ticks_usec() - started
    if not need(stage.get_meta("rendered_people",0) == people, "Stress projection lost spectators"): return false
    if not need(stage.get_meta("positioned_holders",0) == mini(7, people), "Dense projection lost its grips"): return false
    var times: Array[int] = []
    var calls: Array[int] = []
    var rendered: Array[int] = []
    var observe := func(): rendered.append(Time.get_ticks_usec())
    stage.draw.connect(observe)
    var begin := Time.get_ticks_usec()
    var previous := begin
    stage.call("ReplayDeployment")
    while stage.get_meta("playing", false) and Time.get_ticks_usec() - begin < 12000000:
        await process_frame
        await present_frame()
        var tick := Time.get_ticks_usec()
        times.append(tick - previous)
        calls.append(int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)))
        previous = tick
    stage.draw.disconnect(observe)
    if not need(not stage.get_meta("playing",false) and times.size() > 0 and rendered.size() > 0, "Replay never completed"): return false
    var ms := (previous - begin) / 1000.0
    var first_draw := (rendered[0] - begin) / 1000.0
    var longest_gap := 0
    for i in range(1,rendered.size()):
        longest_gap = maxi(longest_gap,rendered[i]-rendered[i-1])
    times.sort()
    print("TERRACE STAND PROFILE ",JSON.stringify({
        "label":label,"window":str(root.size),"stage":str(stage.size),"people":people,"extent":extent,
        "first_frame_ms":first / 1000.0,"replay_ms":ms,"first_draw_ms":first_draw,"frames":times.size(),
        "stage_draws":rendered.size(),"mean_frame_ms":ms/times.size(),"median_ms":times[times.size()/2]/1000.0,
        "p95_ms":times[int(times.size()*.95)]/1000.0,"max_frame_ms":times.max()/1000.0,
        "max_stage_gap_ms":longest_gap/1000.0,"peak_frame_draw_calls":calls.max()
    }))
    return need(stage.get_meta("rendered_people") == people and is_equal_approx(stage.get_meta("visible_extent"), extent), "Profile did not restore extent")

func inspect_material(key: String, mask: int) -> bool:
    var proof := named("design-sector-proof")
    var inspect := named("design-inspect") as Button
    if not await activate(inspect): return false
    for frame in 4: await process_frame
    await present_frame()
    var actual := int(proof.get_meta("deployed_materials",0))
    print("MATERIAL ",key," mask=",actual," pieces=",proof.get_meta("deployed_cells",0))
    if not need(proof.get_window()!=root and (actual & mask)==mask and proof.get_meta("deployed_cells",0)>0,
        "Expected material missing from the expanded projection " + key):return false
    if key in ["foil","flags"]:
        var mounted := int(proof.get_meta("fixed_flag_sockets",-1))
        var panels := int(proof.get_meta("suspended_panels",-1))
        if not need(mounted>0 and panels>0 and mounted+panels==proof.get_meta("deployed_cells")
            and proof.get_meta("handheld_flags",-1)==0, "Draft flags need supports without claiming participants"):return false
    if not await shot("surface-"+key):return false
    var escape := InputEventKey.new()
    escape.keycode = KEY_ESCAPE
    escape.pressed = true
    root.push_input(escape)
    for frame in 4: await process_frame
    return need(proof.get_window()==root and inspect.has_focus(),"Lost working stand after " + key)

func club_print() -> void:
    var list := named("design-layers") as ItemList
    var proof := named("design-sector-proof")
    var starter := named("design-club-print") as Button
    var canvas := named("design-canvas")
    var before := await snapshot()
    if not await pointer_action(starter): return
    if not need(list.item_count == 4 and not starter.is_visible_in_tree(), "Expected four editable layers"): return
    if not await activate(named("design-layer-undo") as Button) or not need(list.item_count == 0, "Undo print"): return
    if not await activate(named("design-layer-redo") as Button) or not need(list.item_count == 4, "Redo print"): return
    var kit := not OS.get_cmdline_user_args().has("--without-local-kit")
    if OS.get_cmdline_user_args().has("--expanded-end"):
        print("END POSES ",proof.get_meta("visible_poses",0)," OF ",proof.get_meta("cutout_count",0))
        if not need(proof.get_meta("cutout_count",0)==36 and proof.get_meta("visible_poses",0)>12, "Seasonal figures missing in occupied preview"): return
        if not need(proof.get_meta("alternate_coats",0)>0, "Every coat repeated its club colouring"):return
    if not need(proof.get_meta("wardrobe",0) == ((proof.get_meta("cutout_count",0) if proof.get_meta("cutout_count",0) in [12,36] else 30) if kit else 0), "Unexpected wardrobe"): return
    if OS.get_cmdline_user_args().has("--material-studies"):
        if not await inspect_material("cloth",8): return
        if not await activate(named("design-material-heavyfabric") as Button): return
        if not await inspect_material("heavy",16): return
        if not await activate(named("design-layer-undo") as Button): return
    if not await check_camera(proof,806): return
    if OS.get_cmdline_user_args().has("--linked") and not await check_batch(list): return
    if OS.get_cmdline_user_args().has("--studies") and not await studies(proof): return
    if not await activate(named("design-save") as Button):return
    var saved := await snapshot()
    var layers: Array = saved.StandDesigns[0].Revisions[0].Layers
    if not need(saved.Transactions == before.Transactions and layers.size()==4 and
        layers[2].Text == local("ONE CITY","ОДИН ГОРОД") and layers[3].Text == local("ONE STAND","ОДНА ТРИБУНА"),
        "Changed stencil or charged for a draft"):return
    var scroll := named("campaign-scroll") as ScrollContainer
    scroll.scroll_vertical = 0
    if not await shot("01-club-print"):return
    if not need(scroll.get_global_rect().encloses(named("design-save").get_global_rect()) and
        canvas.get_global_rect().size.x > proof.get_global_rect().size.x, "Canvas or action outside editor"):return
    if not await activate(named("workshop-review-saved-design") as Button):return
    if not await activate(named("matchday-choreography-commit") as Button):return
    var ordered := await snapshot()
    var order: Dictionary = ordered.Choreographies[0]
    if not need(ordered.Transactions.size()==saved.Transactions.size()+1 and order.Design.Revision==1,
        "Expected a single charge for the selected print"):return
    scroll.scroll_vertical = 0
    if not await shot("02-approved"): return
    if OS.get_cmdline_user_args().has("--studies"):
        var writing := named("matchday-payment-writing")
        if not need(writing != null, "Missing receipt field"): return
        for line in writing.find_children("*","Label",true,false):
            if line.is_visible_in_tree() and not need(line.size.x > 50 and line.get_line_count() <= 3, "Payment column collapsed: " + line.text): return
    var profile := OS.get_cmdline_user_args().has("--profile-stand")
    var cold_started := Time.get_ticks_usec()
    var cold: Dictionary = {}
    var capture_entry := func(item: Node):
        if item.name != "matchday-stand-stage" or not item is Control: return
        var born := Time.get_ticks_usec()
        var identity := item.get_instance_id()
        item.draw.connect(func(): cold[identity] = [born,Time.get_ticks_usec()], CONNECT_ONE_SHOT)
    if profile: node_added.connect(capture_entry)
    if not await activate(button("To next fixture", "К матчу")): return
    var result := await snapshot()
    var stage := named("matchday-stand-stage")
    if profile:
        node_added.disconnect(capture_entry)
        await process_frame
        await present_frame()
        if not need(stage != null and cold.has(stage.get_instance_id()), "Missing first fixture draw"): return
        var entry: Array = cold[stage.get_instance_id()]
        print("TERRACE STAND ENTRY ", JSON.stringify({
            "window":str(root.size),"gpu":RenderingServer.get_video_adapter_name(),"max_fps":Engine.max_fps,
            "navigation_to_draw_ms":(entry[1]-cold_started)/1000.0,"attach_to_draw_ms":(entry[1]-entry[0])/1000.0
        }))
    if not need(stage != null and stage.accessibility_description == proof.accessibility_description and
        result.StandDesigns == saved.StandDesigns, "Different paid art at kickoff"):return
    var count: int = result.Choreographies[0].Outcome.OrganizerParticipantIds.size()
    if not await check_camera(stage,count):return
    if OS.get_cmdline_user_args().has("--studies") and not await inspect_stand(stage,count):return
    if not need(count > 0 and stage.get_meta("positioned_holders",0) == count, "Holders missing from deployed cloth edge"):return
    if not need(stage.get_meta("cloth_supports",-1)==count and stage.get_meta("suspended_panels",-1)==0
        and stage.get_meta("fixed_flag_sockets",-1)==0, "Cloth did not use the paid hands"):return
    var lines:=int(stage.get_meta("cloth_top_lines",-1))
    var sockets:=int(stage.get_meta("cloth_top_sockets",-1))
    var eyes:=int(stage.get_meta("cloth_top_eyes",-1))
    if not need(lines==1 and sockets==2 and eyes>=2,
        "Expected a supported sewn run, found lines=%s sockets=%s eyes=%s" % [lines,sockets,eyes]):return
    print("GODOT FABRIC SUPPORT ",lines," runs / ",sockets," sockets / ",eyes," eyes / ",count," holders")
    if not await shot("03-match", stage,.18):return
    if profile:
        var extent := float(stage.get_meta("coverage"))
        var night := bool(stage.get_meta("night"))
        for people in [count, 1008]:
            for attempt in ["first","repeat"]:
                if not await profile_stand(stage, people, extent if people == count else 1.0, attempt): return
        stage.call("Stage", count, extent, night, count)
        await process_frame
        await present_frame()
        if not need(await snapshot() == result, "The performance run changed the save"): return
    if OS.get_cmdline_user_args().has("--unfurl"):
        var fixed: float = stage.get_meta("coverage")
        var feet: PackedVector2Array = stage.get_meta("holder_feet", PackedVector2Array())
        if not need(feet.size() == count, "Missing recorded holder positions"): return
        var original_cells := int(stage.get_meta("deployed_cells", -1))
        if not need(original_cells > 0, "Paid cells missing from the recorded display"): return
        if not await activate(named("matchday-replay") as Button): return
        await create_timer(0.9).timeout
        await present_frame()
        var partial: float = stage.get_meta("visible_extent")
        if not need(partial > 0 and partial < fixed and stage.get_meta("rendered_people") == count, "Replay changed attendance or failed to animate"): return
        if not need(stage.get_meta("holder_feet") == feet and stage.get_meta("cloth_top_sockets")==sockets,
            "Holders or fixtures moved with the opening cloth"): return
        if not await shot("replay", stage,.05):return
        await create_timer(3.0).timeout
        await present_frame()
        if not need(not stage.get_meta("playing") and is_equal_approx(stage.get_meta("visible_extent"), fixed)
            and stage.get_meta("deployed_cells") == original_cells and stage.get_meta("positioned_holders") == count
            and stage.get_meta("holder_feet") == feet and stage.get_meta("cloth_top_lines")==lines
            and stage.get_meta("cloth_top_eyes")==eyes, "Replay did not restore the recorded display"): return
        var after := await snapshot()
        if not need(after == result, "The replay modified the save"): return
    print("GODOT CLUB PRINT PASS ", order.Cost, " paid, holders ",count, "/", order.MinimumParticipants)

func choose_withdrawal(confirm: bool, price: int) -> bool:
    if not await activate(named("matchday-cancel-display") as Button): return false
    var dialog := current_scene.find_child("display-withdraw-confirm", true, false) as ConfirmationDialog
    if not need(dialog != null and dialog.visible and dialog.get_ok_button().name == "confirm-withdraw-display"
        and str(price) in dialog.dialog_text and local("No refund","Возврата нет") in dialog.dialog_text,
        "Missing withdrawal confirmation, cost or refund warning"): return false
    if confirm:
        if not await shot("04-withdraw-confirm"): return false
        if not dialog.is_embedded() and not folder.is_empty() and DisplayServer.get_name() != "headless":
            if not need(dialog.get_texture().get_image().save_png(folder.path_join("04-withdraw-dialog.png")) == OK,
                "Could not capture the native confirmation"): return false
    var action := dialog.get_ok_button() if confirm else dialog.get_cancel_button()
    if not need(action.is_visible_in_tree() and not action.disabled, "Unavailable dialog choice"): return false
    action.grab_focus()
    await process_frame
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        dialog.push_input(event, true)
        await process_frame
    for i in 3: await process_frame
    return need(not is_instance_valid(dialog) or not dialog.visible, "Withdrawal confirmation did not close")

# Independent quantities for the stencils cut by exercise(). Count the paid
# revision, including covered cells, even when a newer revision is on file.
func check_material_lot(state: Dictionary, key: String) -> bool:
    var order: Dictionary = state.Choreographies[0]
    if order.get("Design") == null: return true
    var design: Dictionary = state.StandDesigns[0]
    var revision := int(order.Design.Revision)
    if not need(design.Id == order.Design.DesignId and revision >= 1 and revision <= design.Revisions.size(),
        "Missing paid revision: "+key): return false
    var amounts := {}
    for layer in design.Revisions[revision-1].Layers:
        match layer.get("StencilId"):
            "stripes-v1": amounts["card"] = int(amounts.get("card",0)) + 10 # 2 × 5
            "diamond-v1": amounts["paper"] = 7 # 1 + 5 + 1
            "flags-v1": amounts["cloth"] = 15 # Both colours, 3 × 5
            _: return need(false,"Unexpected stencil in the paid QA design: "+str(layer))
    var names := {"card":local("card","картон"), "paper":local("paper","бумага"), "cloth":local("cloth","ткань")}
    var cut := named("matchday-paid-materials") as Label
    var lot := named("order-material-lot") as Label
    var scroll := named("campaign-scroll") as ScrollContainer
    if not need(cut != null and lot != null and scroll != null and cut.is_visible_in_tree() and lot.is_visible_in_tree(),
        "Missing paid materials on the fixture ticket: "+key): return false
    var total := 0
    if not need(cut.text.count("×") == amounts.size(),"Unexpected paid cut count: "+cut.text): return false
    for item in amounts:
        total += int(amounts[item])
        if not need(("%s × %d" % [names[item],amounts[item]]) in cut.text,"Paid cut differs: "+cut.text): return false
    var status := local("Reserved","В резерве")
    if order.get("Cancellation") != null or (order.get("Outcome") != null and int(order.Outcome.Result) == 0):
        status = local("Retained","На хранении")
    elif order.get("Outcome") != null:
        status = local("Used","Израсходовано")
    var count := RegEx.create_from_string("(?<![0-9])%d(?![0-9])" % total)
    if not need(int(lot.get_meta("material_cells",-1)) == total and status in lot.text and count.search(lot.text) != null,
        "Expected %s × %d on %s, got %s" % [status,total,key,lot.text]): return false
    var prior := scroll.scroll_vertical
    if not await shot(key,lot,0.42): return false
    var visible := root.get_visible_rect().intersection(scroll.get_global_rect())
    for label in [cut,lot]:
        if not need(visible.encloses(label.get_global_rect()) and label.get_visible_line_count() >= label.get_line_count(),
            "Clipped paid material text: "+key+" "+label.text): return false
    scroll.scroll_vertical = prior
    await process_frame
    print("GODOT MATERIAL LOT ",key," · ",lot.text," · ",cut.text)
    return true

func withdrawn_stage(key: String) -> bool:
    var stage := named("matchday-stand-stage")
    if not need(stage != null and stage.is_visible_in_tree() and stage.get_meta("display_withdrawn",false)
        and stage.get_meta("coverage",-1.0) == 0.0, "Cancelled display still deployed: "+key): return false
    for id in ["matchday-choreography-commit","matchday-cancel-display"]:
        var action := named(id) as Button
        if not need(action == null or not action.is_visible_in_tree() or action.disabled,
            "Repeated action after withdrawal: "+id): return false
    return await shot(key,stage,0.40)

func restored_withdrawal(played: Dictionary, resumed: Dictionary, key: String) -> bool:
    if not need(played.FormatVersion == 31 and played.Choreographies.size() == 1
        and played.Choreographies[0].get("Cancellation") != null and played.Choreographies[0].get("Outcome") == null,
        "Expected a withdrawn ticket for a played fixture"): return false
    for field in ["FormatVersion","Choreographies","StandDesigns","Transactions","Organizations","History","CurrentDate","Fixtures"]:
        if not need(played[field] == resumed[field], "Withdrawal changed on load: "+field): return false
    var order: Dictionary = played.Choreographies[0]
    if not await activate(named("nav-matchday") as Button): return false
    var dates := named("fixture-binding").find_children("*","Button",true,false).filter(
        func(b): return gid(b.get_meta("fixture_id","")) == gid(order.FixtureId))
    if not need(dates.size() == 1,"Missing withdrawn fixture in date strip") or not await activate(dates[0]): return false
    if not await withdrawn_stage(key): return false
    return await check_material_lot(resumed,key+"-lot")

func withdraw_display(paid: Dictionary) -> void:
    if not need(paid.Choreographies[0].get("Cancellation") == null, "Expected an active paid display"): return
    var price := int(paid.Choreographies[0].Cost)
    if not await choose_withdrawal(false, price): return
    if not need(await snapshot() == paid, "Dismissing withdrawal altered the order or the campaign"): return
    if not await choose_withdrawal(true, price) or not await withdrawn_stage("05-withdrawn"): return
    var cancelled := await snapshot()
    if not need(paid.FormatVersion < 31 and cancelled.FormatVersion == 31, "Expected version 31 only after withdrawal"): return
    if not need(cancelled.Choreographies.size() == 1 and cancelled.Choreographies[0].get("Cancellation") is Dictionary
        and cancelled.Choreographies[0].get("Outcome") == null and cancelled.Transactions == paid.Transactions
        and cancelled.Organizations == paid.Organizations, "Withdrawal changed the debit, group or performance"): return
    var order: Dictionary = cancelled.Choreographies[0]
    for field in ["Id","FixtureId","ConfirmationHistoryId","TransactionId","Design","Cost"]:
        if not need(order[field] == paid.Choreographies[0][field], "Changed paid term: "+field): return
    var notice: Array = cancelled.History.filter(func(h): return h.Type == "ChoreographyCancelled")
    if not need(notice.size() == 1 and notice[0].Id == order.Cancellation.HistoryId
        and notice[0].Date == paid.CurrentDate and order.Cancellation.CancelledOn == paid.CurrentDate
        and notice[0].RelatedEntityIds.has(order.TransactionId) and notice[0].RelatedEntityIds.has(order.ConfirmationHistoryId)
        and notice[0].RelatedEntityIds.has(order.Id) and notice[0].RelatedEntityIds.has(order.FixtureId),
        "Cancellation missing its original order, date, confirmation or debit"): return
    if not await check_material_lot(cancelled,"05-lot-retained"): return
    if not await activate(button("To next fixture", "К матчу")): return
    if not await withdrawn_stage("06-withdrawn-after-match"): return
    var played := await snapshot()
    var fixtures: Array = played.Fixtures.filter(func(f): return f.Id == order.FixtureId and f.get("Result") != null)
    if not need(fixtures.size() == 1 and played.Choreographies == cancelled.Choreographies
        and played.Transactions.filter(func(t): return t.Category == "Choreography") == paid.Transactions.filter(func(t): return t.Category == "Choreography"),
        "Playing the match charged, replaced or resolved the withdrawn display"): return
    # Optional second process: use the same receipt with --replay-journey --withdraw-display.
    var receipt := OS.get_environment("TERRACE_RECEIPT")
    if not receipt.is_empty() and not need(receipt.is_absolute_path() and not FileAccess.file_exists(receipt)
        and DirAccess.copy_absolute(ProjectSettings.globalize_path("user://campaign-save.json"),receipt) == OK,
        "Expected a fresh withdrawal receipt path"): return
    if not await activate(button("+1 day","+1 день")) or not await activate(button("Load","Загрузить")): return
    for i in 900:
        await process_frame
        if named("campaign-loading") == null: break
    if not need(named("campaign-status").text == local("Campaign loaded.","Кампания загружена."),"Reload failed"): return
    if not await restored_withdrawal(played,await snapshot(),"07-withdrawn-reloaded"): return
    print("GODOT DISPLAY WITHDRAWAL PASS ", local("EN","RU"), " · ", order.Cost,
        " paid once · dismissed, withdrawn, played, reloaded · debit ", order.TransactionId)

# Optional checks for the same live booking and archive journey.
func before_fixture() -> bool:
    return true

func after_fixture(_state: Dictionary, _loaded: bool) -> bool:
    return true

func exercise() -> void:
    var start := button("New campaign", "Новая кампания")
    if not need(start != null, "Missing launcher action"): return
    start.pressed.emit()
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui") or OS.get_cmdline_user_args().has("--extra-large"):
        root.content_scale_factor = 1.5 if OS.get_cmdline_user_args().has("--extra-large") else 1.25
        await process_frame
    if OS.get_cmdline_user_args().has("--replay-journey"):
        await replay_journey()
        return
    var journey := OS.get_cmdline_user_args().has("--journey")
    if OS.get_cmdline_user_args().has("--attendance"):
        await attendance()
        return
    var order := named("hq-workshop-order") as Button
    if not need(order != null and order.is_visible_in_tree(), "Missing home stand plan on the headquarters table"): return
    if not await shot("01-headquarters"): return
    if journey:
        if not await council_to_order(): return
    elif not await activate(order): return
    var sector := named("design-sector") as OptionButton
    if not need(sector != null and sector.is_visible_in_tree() and sector.item_count >= 2, "Missing sector selector"): return
    sector.select(1)
    sector.item_selected.emit(1)
    var selected_sector := str(sector.get_item_metadata(1))
    var name_input := named("design-name-input") as LineEdit
    if OS.get_cmdline_user_args().has("--club-print"):
        name_input.text = local("One city", "Один город")
        name_input.text_changed.emit(name_input.text)
        await club_print()
        return
    name_input.text = local("Mill Gate Colours", "Цвета заводских ворот")
    if OS.get_cmdline_user_args().has("--long-name"):
        name_input.text = local("The old mill gates above the railway end","Полотнища железнодорожной трибуны у депо")
    name_input.text_changed.emit(name_input.text)
    if not await activate(named("design-cut-cards") as Button): return
    await move_cut(2)
    var first_layers := 1
    if wave:
        var positions := [8] if not shortfall else [8, 11]
        for x in positions:
            if not await activate(named("design-cut-cards") as Button): return
            await move_cut(x)
            first_layers += 1
    var compare := wave or OS.get_cmdline_user_args().has("--compare-revisions")
    var revision := 2 if compare and not wave else 1
    if compare:
        if not await activate(named("design-save") as Button): return
        if not await shot("02a-first-revision",named("design-sector-proof") if wave else null,0.2): return
    if not await activate(named("design-cut-shape") as Button): return
    await move_cut(6)
    if not await activate(named("design-cut-flags") as Button): return
    await move_cut(11)
    var foil := named("design-material-foil") as Button
    var price := named("workshop-cut-price") as Label
    var estimate := named("design-treasury") as Label
    var before := estimate.text
    var old_price := price.text
    if not need(not foil.disabled and named("design-material-heavyfabric").disabled, "Flags material eligibility"): return
    if not await activate(foil) or not need(foil.button_pressed and price.text != old_price and estimate.text != before and not estimate.tooltip_text.is_empty(), "Foil requote"): return
    if OS.get_cmdline_user_args().has("--material-studies"):
        if not await inspect_material("foil",1|2|4|32): return
    if not await activate(named("design-layer-undo") as Button) or not need(price.text == old_price and estimate.text == before and named("design-material-cloth").button_pressed, "Material undo"): return
    if OS.get_cmdline_user_args().has("--material-studies"):
        if not await inspect_material("flags",1|2|8|32): return
    var layers := named("design-layers") as ItemList
    if not need(layers.item_count == first_layers + 2, "The material composition lost a layer"): return
    var surface := named("design-canvas")
    var bounds: Rect2 = surface.get_meta("print_rect")
    if not need(absf(bounds.size.aspect() - 34.0 / 12.0) < 0.001 and Rect2(Vector2.ZERO, surface.size).encloses(bounds), "Metric print aspect or bounds"): return
    var grid := named("design-grid") as Button
    if not await activate(grid) or not need(grid.button_pressed, "Grid unavailable"): return
    var zoom := named("design-zoom") as OptionButton
    zoom.select(1)
    zoom.item_selected.emit(1)
    await process_frame
    await process_frame
    var smaller: Rect2 = surface.get_meta("print_rect")
    if not need(smaller.size.x < bounds.size.x and absf(smaller.size.aspect() - bounds.size.aspect()) < 0.001, "Zoom lost metric aspect"): return
    zoom.select(0)
    zoom.item_selected.emit(0)
    if not await activate(grid) or not need(not grid.button_pressed, "Grid remains visible"): return
    for index in layers.item_count:
        if not need(layers.get_item_icon(index) != null, "Layer thumbnail missing"): return
    if not need(named("design-sector-proof").size.y >= 340, "Projection too small"): return
    var visibility := named("design-layer-visibility") as Button
    var top := layers.item_count - 1
    var original := layers.get_item_text(top)
    if not await activate(visibility): return
    var hidden := layers.get_item_text(top)
    if not need(original != hidden, "Visibility did not update layer list"): return
    if not await activate(named("design-layer-undo") as Button) or not need(layers.get_item_text(top) == original, "Undo visibility failed"): return
    if not await activate(named("design-layer-redo") as Button) or not need(layers.get_item_text(top) == hidden, "Redo visibility failed"): return
    if not await activate(visibility) or not need(layers.get_item_text(top) == original, "Restore visibility failed"): return
    var preview := named("design-sector-proof")
    if OS.get_cmdline_user_args().has("--venues"):
        (named("preview-drawer") as FoldableContainer).folded = false
        await process_frame
        var picker := named("design-venue-preview") as OptionButton
        var venues := ["compact-english", "modern-arena", "eastern-europe", "balkan-terrace", "italian-curved", "south-american"]
        if not need(picker != null and picker.item_count == venues.size(), "Missing venue selector"): return
        for index in venues.size():
            picker.select(index)
            picker.item_selected.emit(index)
            await process_frame
            if not need(preview.get_meta("preview_venue", "") == venues[index], "Incorrect venue plate"): return
            if not await shot("venue-" + venues[index], preview, 0.25): return
        if not need(layers.item_count == first_layers + 2, "Preview mutated the design"): return
        var lights := named("preview-night") as Button
        if not await activate(lights) or not need(preview.get_meta("night") and preview.get_meta("rendered_people") == 806, "Night preview"): return
        if not await shot("venue-floodlights", preview, 0.25): return
        if not await activate(lights): return
    elif OS.get_cmdline_user_args().has("--without-local-kit"):
        if not need(named("design-venue-preview") == null, "Private venue leaked into fallback"): return
    if not need(preview != null and preview.is_visible_in_tree(), "The edited sector has no stand mock-up"): return
    if not await activate(named("design-save") as Button): return
    if compare:
        var earlier := named("workshop-revision-proof-earlier") as OptionButton
        var changed := named("workshop-revision-proof-changed") as Label
        if not need(earlier != null and earlier.item_count == 1 and changed != null and changed.is_visible_in_tree() and not " 0 " in changed.text, "Different revisions failed their visual comparison"): return
        var scroller := named("campaign-scroll") as ScrollContainer
        scroller.ensure_control_visible(named("workshop-revision-proof-earlier-grid"))
        if not await shot("02b-earlier-grid",named("workshop-revision-proof") if wave else null,0.06): return
        scroller.ensure_control_visible(changed)
        if not await shot("02c-latest-grid",named("workshop-revision-proof") if wave else null,0.06): return
        print("Published comparison · ", changed.text)
    var review := named("workshop-review-earlier-design" if wave else "workshop-review-saved-design") as Button
    if not need(review != null and review.is_visible_in_tree() and not review.disabled, "Saved revision is unavailable for its fixture"): return
    (named("campaign-scroll") as ScrollContainer).scroll_vertical = 0
    if not await shot("02-sector-workshop",named("design-canvas") if wave else null): return
    var summary := named("design-order-summary") as Label
    if not need(summary != null and summary.is_visible_in_tree() and summary.text.contains(local("COST", "ЦЕНА")), "No visible production estimate"): return
    if not wave:
        var viewport := (named("campaign-scroll") as ScrollContainer).get_global_rect()
        if not need(root.get_visible_rect().encloses(viewport), "Campaign extends beyond screen"): return
        for widget in [summary,review,named("design-save")]:
            if not need(viewport.encloses(widget.get_global_rect()), "Action below fold: "+str(widget.name)):return
    if not (await pointer_action(review) if use_mouse else await activate(review)): return
    var layout := named("matchday-layout-picker") as OptionButton
    if not need(layout != null and str(layout.get_item_metadata(layout.selected)).contains("@" + str(revision)), "The match did not select the saved design revision"): return
    var payment := named("matchday-choreography-commit") as Button
    await process_frame
    if not need(root.gui_get_focus_owner() == payment, "Fixture handoff did not focus the actual payment choice"): return
    if wave:
        if not need(named("home-order-sheet") != null and named("home-order-sheet").is_visible_in_tree(), "Missing live price and people at payment"): return
        if not await shot("03-prepayment",named("home-order-sheet")): return
    if not await activate(payment): return
    if not await before_fixture(): return
    var commitment := await snapshot()
    var designs: Array = commitment.get("StandDesigns", [])
    var displays: Array = commitment.get("Choreographies", [])
    if not need(designs.size() == 1 and displays.size() == 1, "The paid selection produced an unexpected display or revision count"): return
    var revs: Array = designs[0]["Revisions"]
    var sheet: Dictionary = revs[-1].get("PrintFormat", {})
    if not need(sheet.get("WidthMm") == 34000 and sheet.get("HeightMm") == 12000 and sheet.get("BleedMm") == 300, "Saved print dimensions missing"): return
    var ids := {}
    if not need(revs[-1]["Layers"][0].get("StencilId") == "stripes-v1", "Lost stencil source"): return
    for layer in revs[-1]["Layers"]:
        var key := str(layer.get("LayerId", ""))
        if not need(not key.is_empty() and not ids.has(key), "Layer identity missing or duplicated"): return
        ids[key] = true
    if compare and not need(revs[0]["Layers"][0]["LayerId"] == revs[1]["Layers"][0]["LayerId"], "Layer identity changed between revisions"): return
    if not need(revs.size() == (2 if compare else 1) and revs[-1]["Layers"].size() == first_layers + 2 and (not compare or revs[0]["Layers"].size() == first_layers), "Saved layers do not match the two stand compositions"): return
    var terms: Dictionary = displays[0].get("Design", {})
    if not need(terms.get("DesignId") == designs[0]["Id"] and int(terms.get("Revision")) == revision and terms.get("SectorId") == selected_sector and float(displays[0]["Cost"]) > 0, "Paid terms differ from the saved sector revision"): return
    var selected_group: String = commitment["SelectedOrganizationId"]
    var pay_id: String = displays[0]["TransactionId"]
    var receipts: Array = commitment["Transactions"].filter(func(t): return t["Id"] == pay_id and t["Source"] == selected_group and is_equal_approx(float(t["Amount"]), -float(displays[0]["Cost"])))
    if not need(receipts.size() == 1, "Missing the group's exact display payment"): return
    if not need(named("matchday-stand-stage").get_meta("coverage") == 1.0, "Paid preview missing"): return
    if not await shot("03-paid-matchday"): return
    if not await check_material_lot(commitment,"03-lot-reserved"): return
    if OS.get_cmdline_user_args().has("--withdraw-display"):
        await withdraw_display(commitment)
        return
    if journey:
        print("E03 09-16 order=",displays[0].Id," debit=",pay_id," required=",displays[0].MinimumParticipants)
        if not await activate(named("nav-overview") as Button) or not await activate(named("hq-priority-travel") as Button): return
        if not await shot("17-travel",named("hq-priority-travel")):return
        var check := await snapshot()
        if not need(check.Transactions == commitment.Transactions, "Viewing travel moved funds"):return
        if not await activate(named("nav-matchday") as Button):return
    if not await activate(button("To next fixture", "К матчу")): return
    var played := await snapshot()
    var result: Dictionary = played["Choreographies"][0]["Outcome"]
    if not need(result.has("HistoryId") and result.get("Quality") != null and result["OrganizerParticipantIds"].size() > 0, "Played stand has no dated quality or participating members"): return
    var sketch := named("matchday-ground-sketch")
    if not need(sketch != null and sketch.is_visible_in_tree(), "The recorded stand is absent from the matchday"): return
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(sketch)
    if not need(named("home-display-approved-proof").get_meta("rendered_people") == 0, "Archive used illustrative attendance"): return
    var stage := named("matchday-stand-stage")
    var crowd: Dictionary = {}
    for person in result.OrganizerParticipantIds + result.PartnerParticipantIds:
        crowd[person] = true
    for booking in played.get("MatchdayPlans", []):
        if booking.FixtureId == displays[0].FixtureId and booking.OrganizationId == displays[0].OrganizationId and booking.get("Outcome") != null:
            for person in booking.Outcome.AttendeeIds:
                crowd[person] = true
    var fraction := [0.0, float(result.OrganizerParticipantIds.size() + result.PartnerParticipantIds.size()) / float(displays[0].MinimumParticipants), 1.0]
    if not need(is_equal_approx(stage.get_meta("coverage"), fraction[int(result.Result)]) and stage.get_meta("rendered_people") == crowd.size(), "Outcome and stand differ"): return
    if not need(named("stand-timeline") != null and named("stand-view-phase") != null, "Missing match chronology"): return
    if OS.get_cmdline_user_args().has("--venues"):
        if not need(stage.get_meta("preview_venue","") == "compact-english" and stage.get_meta("poses",0)==(stage.get_meta("cutout_count",0) if stage.get_meta("cutout_count",0) in [12,36] else 5), "Fixture art or supporter poses missing"):return
    if not await shot("04-played-sector",stage,0.18): return
    if not await after_fixture(played,false): return
    if not await check_material_lot(played,"04-lot-played"): return
    if OS.get_cmdline_user_args().has("--grip-study"):
        # Compare the same paid work on either side of the sparse-bank switch.
        # Restore its real participants and verify every persisted field.
        var actual_holders := int(stage.get_meta("positioned_holders",0))
        var actual_coverage := float(stage.get_meta("coverage"))
        var night := bool(stage.get_meta("night"))
        var kept := int(stage.get_meta("deployed_cells"))
        var held := int(stage.get_meta("handheld_flags"))
        var flags := int(stage.get_meta("fixed_flag_sockets"))+held
        var panels := int(stage.get_meta("suspended_panels"))
        if not need(flags>0 and panels>0 and held<=actual_holders and flags+panels==kept,
            "The deployed pieces lost their supports"):return
        var detailed := int(stage.get_meta("cutout_count",0)) == 36
        var slate: Label
        if film:
            # Keep the deliberately staged counts distinct from the receipt
            # on the right, which always reports the real paid attendance.
            slate = Label.new()
            slate.mouse_filter = Control.MOUSE_FILTER_IGNORE
            slate.add_theme_font_size_override("font_size", 20)
            slate.add_theme_color_override("font_color", Color("f5e4bd"))
            var strip := StyleBoxFlat.new()
            strip.bg_color = Color(0.06,0.07,0.08,0.94)
            strip.set_content_margin_all(7)
            slate.add_theme_stylebox_override("normal",strip)
            stage.add_child(slate)
            slate.set_anchors_and_offsets_preset(Control.PRESET_TOP_RIGHT)
            slate.grow_horizontal = Control.GROW_DIRECTION_BEGIN
            slate.position += Vector2(-14, 52)
        for people in [96,97,200,1008]:
            stage.call("Stage",people,actual_coverage,night,7)
            if film:
                slate.text = local("Stand study · %d supporters · 7 holders", "Проверка трибуны · %d человек · 7 держателей") % people
            await process_frame
            await present_frame()
            if not need(stage.get_meta("positioned_holders",0)==7 and stage.get_meta("rendered_people")==people
                and stage.get_meta("deployed_cells")==kept, "Lost support or altered print at %d" % people):return
            if detailed and not need(stage.get_meta("visible_gripping_hands",0)==14,
                "Missing hand layer at %d people" % people): return
            var poles := int(stage.get_meta("handheld_flags"))
            if not need(poles>0 and poles<=7 and poles+stage.get_meta("fixed_flag_sockets")==flags
                and stage.get_meta("suspended_panels")==panels and stage.get_meta("cloth_supports")==0,
                "The study added a pole or changed a suspended panel"):return
            if not await shot("grips-%04d" % people,stage,0.02):return
            if film: await create_timer(0.75).timeout
        if film: slate.queue_free()
        stage.call("Stage",crowd.size(),actual_coverage,night,actual_holders)
        await process_frame
        await present_frame()
        if not need(actual_holders>0 and stage.get_meta("positioned_holders")==actual_holders
            and stage.get_meta("handheld_flags")==held and stage.get_meta("fixed_flag_sockets")==flags-held
            and stage.get_meta("suspended_panels")==panels and await snapshot()==played,"Synthetic grips leaked into the archive"):return
        if detailed and not need(stage.get_meta("visible_gripping_hands",0)==2*actual_holders,
            "Recorded hand layer was not restored"):return
        print("GODOT GRIP STUDY PASS 96/97/200/1008 · restored hands ", stage.get_meta("visible_gripping_hands",0))
        if film: await create_timer(1.0).timeout
    if not await activate(named("match-programme") as Button): return
    if not await shot("04b-print-check"): return
    var imprint := named("programme-design")
    if not need(imprint != null and imprint.is_visible_in_tree(),"Programme lacks paid design"):return
    if not need(int(imprint.get_meta("revision")) == int(revision),"Wrong revision on programme"): return
    if not need(str(imprint.get_meta("design_id")) == gid(terms.DesignId),"Wrong design on programme"): return
    var debit := named("programme-production") as Button
    if not need(debit != null and debit.is_visible_in_tree() and debit.get_meta("transaction") == pay_id.replace("-",""),
        "Display receipt did not link to the committed transaction"): return
    if not await shot("04b-programme",named("programme-issue"),0.02): return
    if not await activate(named("match-programme") as Button): return
    if journey:
        if not await activate(named("nav-records") as Button):return
        if not await shot("23-ledger",named("archive-desk")):return
        if not await open_filed_source(gid(result.HistoryId)):return
        if not await shot("24-filed",named("matchday-stand-stage"),0.2):return
        var final := await snapshot()
        if not need(final.Transactions.filter(func(t):return t.Id==pay_id).size()==1 and final.PolicyDisputes==commitment.PolicyDisputes, "Payment or decision drift"):return
        var receipt := OS.get_environment("TERRACE_RECEIPT")
        if not need(receipt.is_absolute_path() and not FileAccess.file_exists(receipt) and DirAccess.copy_absolute(ProjectSettings.globalize_path("user://campaign-save.json"),receipt)==OK,"Expected a fresh receipt path"):return
        print("E03 17-24 report=",result.HistoryId," matched payment=",pay_id)
    if wave:
        if not await check_sources(displays[0],result,designs[0],played,false): return
        if not await activate(button("+1 day","+1 день")): return
    if not await activate(button("Load", "Загрузить")): return
    for wait_frame in range(600):
        await process_frame
        if named("campaign-loading") == null:
            break
    var status := named("campaign-status") as Label
    if not need(status != null and status.text == local("Campaign loaded.", "Кампания загружена."), "The saved performance did not reload"): return
    var resumed := await snapshot()
    if not need(resumed.get("Choreographies", []) == played["Choreographies"] and resumed.get("StandDesigns", []) == designs,
        "Reload changed the sector revision or its measured result"): return
    if not await open_filed_source(gid(result.HistoryId)) or not await check_material_lot(resumed,"08-lot-reloaded"): return
    if not await after_fixture(resumed,true): return
    if wave:
        if not need(resumed.CurrentDate==played.CurrentDate, "Load did not restore the booked match date"): return
        if not await check_sources(displays[0],result,designs[0],resumed,true): return
        print("GODOT WAVE EIGHT DISPLAY PASS ",local("EN","RU"), " · ", designs[0].Name, " · A/B/A · ", display_summary(displays[0],result))
    print("TERRACE DISPLAY CHAIN PASS · ", selected_sector, " · ", designs[0]["Name"], " r", revision, " · ", displays[0]["Cost"], " paid · ", result["OrganizerParticipantIds"].size(), " holders · quality ", result["Quality"], " · ", root.size)

func display_summary(order: Dictionary, result: Dictionary) -> String:
    return "revision %s · need %s · actual %s · quality %s · order %s · match report %s" % [order.Design.Revision,order.MinimumParticipants,
        result.OrganizerParticipantIds.size()+result.PartnerParticipantIds.size(),result.Quality,order.ConfirmationHistoryId,result.HistoryId]

# Bench subclasses can seed presentation settings only in the isolated user directory.
func seed_stand_display() -> bool:
    return true

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    wave = OS.get_cmdline_user_args().has("--wave-eight") or OS.get_cmdline_user_args().has("--first-again")
    film = OS.get_cmdline_user_args().has("--film")
    shortfall = OS.get_cmdline_user_args().has("--shortfall")
    use_mouse = OS.get_cmdline_user_args().has("--mouse-review")
    var isolated := "terrace-display-chain-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not need(ProjectSettings.globalize_path("user://").trim_suffix("/").get_file() == isolated, "Unsafe save directory"):
        quit(1)
        return
    if not seed_stand_display():
        quit(1)
        return
    var enlarged := OS.get_cmdline_user_args().has("--workshop-zoom")
    if enlarged:
        var profile := ConfigFile.new()
        profile.set_value("presentation","interface_scale","larger")
        profile.set_value("presentation","reduced_motion",1)
        if not need(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("user://"))==OK and
                not FileAccess.file_exists("user://presentation.cfg") and profile.save("user://presentation.cfg")==OK,
                "Cannot seed a private presentation profile"):
            quit(1)
            return
    if not need(change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene"))) == OK, "Startup failed"):
        quit(1)
        return
    await scene_changed
    if enlarged:
        for i in 4:await process_frame
        print("GODOT WORKSHOP PROFILE ",root.size," at ",root.content_scale_factor," visible ",root.get_visible_rect())
        if not need(is_equal_approx(root.content_scale_factor,1.25),"Scale missing on launch"):
            quit(1)
            return
    await exercise()
    if enlarged:need(is_equal_approx(root.content_scale_factor,1.25),"Scale reset in workshop")
    if failed: quit(1)
    else: root.close_requested.emit()
