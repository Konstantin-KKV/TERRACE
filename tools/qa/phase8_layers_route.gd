extends "phase8_draft_route.gd"

func label_cut(title: String) -> bool:
    var field := named("design-layer-name") as LineEdit
    if not need(field.is_visible_in_tree() and field.editable,"Missing name field"):return false
    field.grab_focus()
    await process_frame
    field.select_all()
    for point in title.to_utf32_buffer().to_int32_array():
        var event := InputEventKey.new()
        event.pressed = true
        event.unicode = point
        event.keycode = KEY_A if point!=32 else KEY_SPACE
        root.push_input(event)
        event.pressed = false
        root.push_input(event)
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_ENTER
        event.pressed = down
        root.push_input(event)
        await process_frame
    for i in 3:await process_frame
    return need(field.text==title and named("design-layers").has_focus(),"Name or focus lost '"+field.text+"' vs '"+title+"' focus="+str(root.gui_get_focus_owner()))

func order(sequence: Array) -> bool:
    var layers := named("design-layers") as ItemList
    if not need(layers.item_count==sequence.size(),"Layer count changed"):return false
    for i in sequence.size():
        if not need(layers.get_item_text(i).contains(sequence[i]),"Unexpected row "+str(i)+" "+layers.get_item_text(i)):return false
    return true

func drag(source: int, dest: int) -> bool:
    var layers := named("design-layers") as ItemList
    # The outer ScrollContainer cannot see the editor's pinned order. Use the
    # same focus path as a player before addressing a row with the pointer.
    layers.grab_focus()
    for i in 4:await process_frame
    var offset := layers.get_global_rect().position - Vector2(0,layers.get_v_scroll_bar().value)
    var start := offset + layers.get_item_rect(source).get_center()
    var end := offset + layers.get_item_rect(dest).get_center()
    var strip:=named("design-job-strip").get_global_rect()
    var page:=named("campaign-scroll").get_global_rect()
    print("LAYER INPUT ",start," -> ",end," below ",strip.end.y," page ",page)
    for at in [start,end]:
        if not need(layers.has_focus() and page.has_point(at) and layers.get_global_rect().has_point(at)
            and not strip.has_point(at),"Layer under the pinned order"):return false
    var motion := InputEventMouseMotion.new()
    motion.position = start
    motion.global_position = start
    root.push_input(motion,true)
    await process_frame
    for down in [true,false]:
        var click := InputEventMouseButton.new()
        click.position = start if down else end
        click.global_position = click.position
        click.button_index = MOUSE_BUTTON_LEFT
        click.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        click.pressed = down
        root.push_input(click,true)
        await process_frame
        if not down or source==dest:continue
        var here := start
        for fraction in [.23,.5,.75,1.0]:
            motion = InputEventMouseMotion.new()
            motion.position = start.lerp(end,fraction)
            motion.global_position = motion.position
            motion.relative = motion.position-here
            here = motion.position
            motion.button_mask = MOUSE_BUTTON_MASK_LEFT
            root.push_input(motion,true)
            await process_frame
        if not need(root.gui_is_dragging(),"Native drag did not start"):return false
    for i in 3:await process_frame
    return true

# Cards intersect the yellow diamond. Inspect the actual canvas after each
# order change, independently of the row labels and saved document.
func overlap(cards_on_top: bool) -> bool:
    if DisplayServer.get_name()=="headless":return true
    await present_frame()
    var paper := named("design-canvas").get_global_rect()
    var point := root.get_final_transform() * (paper.position+paper.size*Vector2(.28,.42))
    var ink := root.get_texture().get_image().get_pixelv(Vector2i(point))
    if cards_on_top:
        return need(ink.r>0.5 and ink.g<0.4 and ink.b<0.4,"Expected red cards, saw "+str(ink))
    return need(ink.r>0.7 and ink.g>0.6 and ink.b<0.4,"Expected yellow diamond, saw "+str(ink))

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No baseline") or not await use("nav-culture"):return
    var title := local("The railway end","Железнодорожный сектор")
    var input := named("design-name-input") as LineEdit
    input.text = title
    input.text_changed.emit(title)
    var a := local("North / Север","Север / North")
    var b := local("Disc","Круг")
    var c := local("Diamond","Ромб")
    if not await use("design-cut-cards") or not await label_cut(a):return
    if not await use("design-layer-undo") or not need((named("design-layer-name") as LineEdit).text.is_empty(),"Name took multiple undos"):return
    if not await use("design-layer-redo") or not order([a]):return
    if not await use("design-cut-disc") or not await label_cut(b) or not await use("design-lock"):return
    if not need(not (named("design-layer-name") as LineEdit).editable,"Can rename a locked cut"):return
    if not await use("design-cut-shape") or not await label_cut(c) or not order([a,b,c]):return
    if not await shot("01-locked") or not await drag(0,2) or not order([a,b,c]) or not await overlap(false):return
    if not await drag(1,1) or not need((named("design-layer-name") as LineEdit).text==b,"Did not pick the middle row"):return
    if not await use("design-lock") or not await drag(0,2) or not order([b,c,a]):return
    if not await shot("02-dragged") or not await overlap(true):return
    # Undoing the last drag crosses B. A newly placed pin must block that
    # operation even though the pinned cut has not changed its own geometry.
    if not await drag(0,0) or not await use("design-lock"):return
    var back := named("design-layer-undo") as Button
    if not need(back.disabled and not back.tooltip_text.is_empty(),"Undo could cross the new pin"):return
    if not await use("design-lock") or not need(not back.disabled,"Unlock left history blocked"):return
    if not await use("design-layer-undo") or not order([a,b,c]) or not await overlap(false):return
    if not await use("design-layer-redo") or not order([b,c,a]):return
    if not need(reload_current_scene()==OK,"Could not restart studio"):return
    await scene_changed
    for i in 4:await process_frame
    if not await use("nav-culture") or not await use("design-recover") or not order([b,c,a]):return
    if not need(await snapshot()==initial,"Editing created a campaign record"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    if not need(saved.FormatVersion==47 and saved.Transactions==initial.Transactions and saved.StandDesigns.size()==1,"Wrong named format"):return
    var layers: Array = saved.StandDesigns[0].Revisions[0].Layers
    if not need([layers[0].LayerName,layers[1].LayerName,layers[2].LayerName]==[b,c,a],"Names reordered in save"):return
    if not await restore() or not await select_revision(title) or not order([b,c,a]) or not await shot("03-reopened"):return
    if not need(await snapshot()==saved,"Reload changed the named revision"):return
    print("GODOT LAYERS PASS ",root.size," ",local("EN","RU")," format=",saved.FormatVersion," date=",saved.CurrentDate)
