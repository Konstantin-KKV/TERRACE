extends "phase8_draft_route.gd"

func find_stencil(words: String, count: int) -> bool:
    var field := named("design-find-stencil") as LineEdit
    field.grab_focus()
    await process_frame
    field.select_all()
    if words.is_empty():
        for down in [true,false]:
            var erase := InputEventKey.new()
            erase.keycode = KEY_BACKSPACE
            erase.pressed = down
            root.push_input(erase)
    else:
        for point in words.to_utf32_buffer().to_int32_array():
            var event := InputEventKey.new()
            event.unicode = point
            event.keycode = KEY_SPACE if point==32 else KEY_A
            event.pressed = true
            root.push_input(event)
            event.pressed = false
            root.push_input(event)
    for i in 4:await process_frame
    if not need(field.text==words,"Query lost "+field.text):return false
    var found := 0
    for entry in named("design-stencil-rack").get_children():
        if not entry.is_visible_in_tree():continue
        if not need(entry.icon and entry.has_meta("stencil_id") and entry.tooltip_text.contains("TERRACE"),"Missing preview or source"):return false
        found += 1
    return need(found==count and named("design-stencils-empty").is_visible_in_tree()==(count==0 and not named("design-stencil-apply-club").is_visible_in_tree()),"Query '"+words+"' returned "+str(found))

func choose(key: String, index: int) -> bool:
    var picker := named(key) as OptionButton
    picker.grab_focus()
    for i in 3:await process_frame
    var keys := [KEY_SPACE]
    for i in abs(index-picker.selected):keys.append(KEY_DOWN if index>picker.selected else KEY_UP)
    keys.append(KEY_ENTER)
    for code in keys:
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = code
            event.pressed = down
            root.push_input(event)
            await process_frame
    for i in 3:await process_frame
    return need(picker.selected==index,"Wrong option "+key)

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No baseline") or not await use("nav-culture"):return
    var title := local("Night train","Ночной поезд")
    var field := named("design-name-input") as LineEdit
    field.text = title
    field.text_changed.emit(title)
    var disc := named("design-cut-disc") as Button
    var original := disc.icon.get_image().get_data()
    if not await shot("01-library") or not await find_stencil("ZZ-no-match",0):return
    if not await shot("02-no-match") or not await find_stencil(local("available","доступно"),8):return
    if not await choose("design-stencil-family",1) or not await find_stencil("",4):return
    if not await find_stencil(local("circle cloth","круг ткань"),1) or not need(disc.visible,"Expected disc"):return
    if not await find_stencil("red stars circle",0):return
    if not need(named("design-stencil-apply-club").is_visible_in_tree() and
        (named("design-stencil-palette") as OptionButton).selected==0,"Palette changed without consent"):return
    if not await shot("02-proposal") or not await use("design-stencil-apply-club"):return
    if not need((named("design-stencil-palette") as OptionButton).selected==1,"Palette not applied"):return
    if not await find_stencil("red stars circle",1):return
    if not need(disc.visible and disc.icon.get_image().get_data()!=original,"Club palette missing"):return
    if not await shot("03-club") or not await use("design-cut-disc"):return
    if not need((named("design-ink") as OptionButton).selected==0,"Club ink was lost"):return
    if not await choose("design-stencil-palette",0) or not await find_stencil("",4):return
    if not need(disc.icon.get_image().get_data()==original,"Original palette lost"):return
    if not await use("design-cut-disc") or not need((named("design-ink") as OptionButton).selected==3,"Expected original blue"):return
    if not await choose("design-ink",5) or not await use("design-layer-undo") or not await use("design-layer-redo"):return
    if not await choose("design-stencil-family",2) or not await find_stencil("столбцы",1):return
    if not await use("design-cut-pickets") or not await shot("04-mixed"):return
    if not need(initial==await snapshot(),"Stencil selection changed campaign"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    if not need(saved.Transactions==initial.Transactions and saved.StandDesigns.size()==1,"Unexpected bill"):return
    var layers: Array = saved.StandDesigns[0].Revisions[0].Layers
    if not need(layers.size()==3 and layers[0].StencilId=="disc-v1" and layers[0].Colour==0 and layers[1].StencilId=="disc-v1" and layers[1].Colour==5 and layers[0].LayerId!=layers[1].LayerId and layers[2].StencilId=="stripes-v1" and layers[2].QuarterTurns==1,"Lost source or colour "+str(layers)):return
    if not await restore() or not await select_revision(title) or not need(await snapshot()==saved,"Reload changed artwork"):return
    if not await choose("design-stencil-family",0) or not await find_stencil("",8):return
    for i in 5:
        if not await use("design-cut-rake"):return
    if not await find_stencil(local("full","заполнено"),8):return
    for entry in named("design-stencil-rack").get_children():
        if not need(entry.disabled,"Stencil enabled at capacity"):return
    if not await use("design-layer-undo") or not await find_stencil(local("available","доступно"),8):return
    if not need(not (named("design-cut-rake") as Button).disabled and await snapshot()==saved,"Layer limit mutated a saved design"):return
    print("GODOT STENCILS PASS ",root.size," ",local("EN","RU")," format=",saved.FormatVersion," date=",saved.CurrentDate)
