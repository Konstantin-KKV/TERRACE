extends "terrace_display_chain_route.gd"

func use(key: String) -> bool:
    if not await activate(named(key) as Button):return false
    for i in 4:await process_frame
    return true

func positions(expected: Array) -> bool:
    var files := DirAccess.get_files_at("user://workshop-v1")
    if not need(files.size()==1,"Expected a single private checkpoint"):return false
    var raw: Variant = JSON.parse_string(FileAccess.get_file_as_string("user://workshop-v1/"+files[0]))
    var coordinates := []
    for layer in raw.Content.Layers: coordinates.append(Vector2i(layer.Column,layer.Row))
    return need(coordinates==expected,"Wrong position "+str(coordinates)+" vs "+str(expected))

func drag_card() -> bool:
    var canvas := named("design-canvas")
    canvas.grab_focus()
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(canvas)
    for i in 4:await process_frame
    var shape: Rect2 = canvas.get_meta("print_rect")
    var pitch := shape.size / Vector2(12,4)
    var centre := canvas.get_global_rect().position+shape.position+Vector2(2.5,1.0)*pitch
    var finish := centre+Vector2(2,0)*pitch
    var move := InputEventMouseMotion.new()
    move.position = centre
    root.push_input(move,true)
    await process_frame
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = centre if down else finish
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event,true)
        await process_frame
        if down:
            move = InputEventMouseMotion.new()
            move.position = finish
            move.relative = finish-centre
            move.button_mask = MOUSE_BUTTON_MASK_LEFT
            root.push_input(move,true)
            await process_frame
            if not positions([Vector2i.ZERO]):return false
    for i in 4:await process_frame
    return true

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"No baseline") or not await use("nav-culture"):return
    var title := named("design-name-input") as LineEdit
    title.text = local("The paired cuts","Полотна в паре")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"):return
    var drawer := named("design-technical-drawer") as FoldableContainer
    drawer.folded = false
    for i in 4: await process_frame
    if not await use("design-guides") or not await use("design-snap"):return
    if not await drag_card() or not positions([Vector2i(3,0)]) or not await shot("01-snapped"):return
    if not await use("design-layer-undo") or not positions([Vector2i.ZERO]):return
    await move_cut(2)
    if not positions([Vector2i(3,0)]):return
    if not await use("design-layer-undo") or not await use("design-snap"):return
    await move_cut(2)
    if not positions([Vector2i(2,0)]):return
    if not await use("design-safe-area") or not await use("design-align-left") or not positions([Vector2i(1,0)]):return
    if not await use("design-link") or not await use("design-cut-cards") or not await use("design-link"):return
    if not await use("design-lock") or not need((named("design-batch-across") as Button).disabled,"Lock bypassed"):return
    if not await use("design-lock") or not await use("design-batch-across"):return
    if not await shot("02-desk",named("design-batch-across"),.7):return
    if not positions([Vector2i(6,0),Vector2i(1,0)]) or not need((named("design-batch-downward") as Button).disabled,"Overflow accepted"):return
    if not await shot("02-margin",named("design-canvas")):return
    if not await use("design-safe-area") or not await use("design-batch-downward"):return
    if not positions([Vector2i(6,0),Vector2i(1,2)]) or not await shot("03-spread",named("design-canvas")):return
    if not await use("design-layer-undo") or not positions([Vector2i(6,0),Vector2i(1,0)]):return
    if not await use("design-layer-redo") or not positions([Vector2i(6,0),Vector2i(1,2)]):return
    if not need(await snapshot()==baseline,"Positioning mutated the campaign") or not await use("design-save"):return
    var result := await snapshot()
    var cuts: Array = result.StandDesigns[0].Revisions[0].Layers
    if not need(cuts[0].Column==6 and cuts[1].Row==2 and cuts[1].Column==1 and result.Transactions==baseline.Transactions,
        "Saved placement or payment changed"):return
    print("GODOT SPACING PASS ",root.size," ",local("EN","RU")," date=",result.CurrentDate)
