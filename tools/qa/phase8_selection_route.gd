extends "phase8_spacing_route.gd"

# Two adjacent 5 x 2 card cuts on the 12 x 4 stand. The right-hand piece is
# lower in the stack. Driving the left one must respect the other's edge.
func pair_pick(index: int) -> bool:
    var list := named("design-layers") as ItemList
    if not need(list != null and list.item_count == 2, "Expected two card cuts"): return false
    list.select(index)
    list.item_selected.emit(index)
    for i in 3: await process_frame
    return need(list.is_selected(index), "Layer focus did not follow selection")

func pair_bounds(box: Rect2i, blocked := false) -> bool:
    var canvas := named("design-canvas")
    return need(canvas.get_meta("linked_count", -1) == 2 and
        canvas.get_meta("linked_bounds", Rect2i(-1,-1,1,1)) == box and
        canvas.get_meta("linked_blocked", not blocked) == blocked,
        "Expected linked bounds " + str(box) + ", blocked=" + str(blocked) +
        ", saw " + str(canvas.get_meta("linked_bounds", "absent")))

func pair_layers() -> Array:
    var files := DirAccess.get_files_at("user://workshop-v1")
    if not need(files.size() == 1, "Expected one private checkpoint"): return []
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("user://workshop-v1/" + files[0]))
    return data.Content.Layers

func pair_key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

# Try to move three columns right. The other member has only one column
# available. A preview must not leak into the autosaved checkpoint.
func pair_drag(x: int, cancel: bool, blocked := false, hidden := false) -> bool:
    var canvas := named("design-canvas")
    canvas.grab_focus()
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(canvas)
    for i in 4: await process_frame
    var before := pair_layers()
    var grid: Rect2 = canvas.get_meta("print_rect")
    var pitch := grid.size / Vector2(12,4)
    var start := canvas.get_global_rect().position + grid.position + Vector2(x+2.5,1.0)*pitch
    var finish := start + Vector2(3,1)*pitch
    var hover := InputEventMouseMotion.new()
    hover.position = start
    hover.global_position = start
    root.push_input(hover,true)
    await process_frame
    for down in [true, false]:
        var press := InputEventMouseButton.new()
        press.button_index = MOUSE_BUTTON_LEFT
        press.position = start if down else finish
        press.global_position = press.position
        press.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        press.pressed = down
        root.push_input(press,true)
        await process_frame
        if not down: break
        var here := start
        for t in [0.34,0.68,1.0]:
            var motion := InputEventMouseMotion.new()
            motion.position = start.lerp(finish,t)
            motion.global_position = motion.position
            motion.relative = motion.position - here
            motion.button_mask = MOUSE_BUTTON_MASK_LEFT
            here = motion.position
            root.push_input(motion,true)
            await process_frame
            if not need(pair_layers() == before, "Live drag wrote the recovery checkpoint"): return false
        if blocked:
            if not pair_bounds(Rect2i() if hidden else Rect2i(x,0,10,2),true): return false
        elif not pair_bounds(Rect2i(2,1,10,2)): return false
        if cancel: await pair_key(KEY_ESCAPE)
    for i in 4: await process_frame
    if blocked or cancel:
        return need(pair_layers() == before, "Cancelled or blocked drag changed a cut") and \
            pair_bounds(Rect2i() if hidden else Rect2i(x,0,10,2),blocked)
    return positions([Vector2i(7,1),Vector2i(2,1)]) and pair_bounds(Rect2i(2,1,10,2))

func pair_protection(hidden: bool) -> bool:
    var action := "design-layer-visibility" if hidden else "design-lock"
    if not await pair_pick(0) or not await use(action) or not await pair_pick(1): return false
    var protected_layers := pair_layers()
    if not pair_bounds(Rect2i() if hidden else Rect2i(1,0,10,2),true): return false
    if not need(bool(protected_layers[0].get("Hidden",false)) == hidden and
        (named("design-batch-right") as Button).disabled and (named("design-batch-down") as Button).disabled,
        "Protected member still allows batch movement"): return false
    if not hidden and not need((named("design-layer-undo") as Button).disabled,
        "Undo would bypass the locked member"): return false
    await move_cut(1)
    if not need(pair_layers() == protected_layers, "Arrow key bypassed protected member"): return false
    if not await pair_drag(1,false,true,hidden): return false
    if not await shot("03-hidden" if hidden else "02-locked",named("design-canvas")): return false
    if not await pair_pick(0) or not await use(action) or not await pair_pick(1): return false
    return pair_bounds(Rect2i(1,0,10,2)) and positions([Vector2i(6,0),Vector2i(1,0)])

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")): return
    if current_scene.find_child("nav-culture",true,false) == null: await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"Missing fresh campaign") or not await use("nav-culture"): return
    var title := named("design-name-input") as LineEdit
    title.text = local("The two halves","Две половины")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"): return
    await move_cut(5)
    if not await use("design-link") or not await use("design-cut-cards") or not await use("design-link"): return
    if not positions([Vector2i(5,0),Vector2i.ZERO]) or not pair_bounds(Rect2i(0,0,10,2)): return
    if not need((named("design-layer-rotate") as Button).disabled, "Overwide linked set allowed to turn"): return
    var initial := pair_layers()
    await move_cut(1)
    if not positions([Vector2i(6,0),Vector2i(1,0)]) or not pair_bounds(Rect2i(1,0,10,2)): return
    var nudged := pair_layers()
    if not await shot("01-nudge",named("design-canvas")): return
    if not await use("design-layer-undo") or not need(pair_layers() == initial, "Nudge split across undo steps"): return
    if not await pair_drag(0,true): return
    if not await use("design-layer-redo") or not need(pair_layers() == nudged, "Escape consumed redo"): return
    if not await pair_protection(false) or not await pair_protection(true): return
    if not need(pair_layers() == nudged, "Lock or visibility cycle changed a hidden field"): return
    # Deliberately begin on a linked body that is not the active layer.
    if not await pair_pick(0) or not await pair_drag(1,false): return
    var moved := pair_layers()
    if not await shot("04-drag",named("design-canvas")): return
    if not await use("design-layer-undo") or not need(pair_layers() == nudged, "Drag required multiple undos"): return
    if not await use("design-layer-redo") or not need(pair_layers() == moved, "Redo lost a member"): return
    if not await shot("05-redone",named("design-canvas")): return
    if not await use("design-unlink") or not await pair_pick(1): return
    if not need(named("design-canvas").get_meta("linked_count",-1) == 0, "Group persisted after clearing"): return
    named("design-canvas").grab_focus()
    await pair_key(KEY_DOWN)
    if not positions([Vector2i(7,1),Vector2i(2,2)]): return
    if not await use("design-layer-undo") or not need(pair_layers() == moved, "Individual undo disturbed the pair"): return
    if not need(await snapshot() == baseline, "Draft manipulation changed campaign state"): return
    if not await use("design-save"): return
    var result := await snapshot()
    if not need(result.StandDesigns.size() == 1 and result.StandDesigns[0].Revisions.size() == 1 and
        result.Transactions == baseline.Transactions and result.Choreographies == baseline.Choreographies,
        "Saving issued an order, debited cash or created an extra revision"): return
    var cuts: Array = result.StandDesigns[0].Revisions[0].Layers
    if not need(cuts.size() == 2 and cuts[0].Column == 7 and cuts[1].Column == 2 and
        cuts[0].Row == 1 and cuts[1].Row == 1 and not cuts[0].get("Hidden",false) and not cuts[1].get("Hidden",false),
        "Published revision disagrees with the linked draft"): return
    print("GODOT SELECTION PASS ",root.size," ",local("EN","RU")," pair=2 drag=1 escape=1 undo=1 redo=1")
