extends "phase8_layers_route.gd"

func open_inks() -> bool:
    var element := named("design-ink-presets") as FoldableContainer
    if not element.folded:return true
    element.grab_focus()
    for i in 3:await process_frame
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_ENTER
        event.pressed = down
        root.push_input(event)
        await process_frame
    for i in 6:await process_frame
    return need(not element.folded,"Could not open preset drawer")

func type_title(value: String) -> void:
    var title := named("design-name-input") as LineEdit
    title.text = value
    title.text_changed.emit(value)

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No baseline") or not await use("nav-culture"):return
    type_title(local("Dawn","Рассвет"))
    var style := local("Milk and cherry","Вишня с молоком")
    if not await use("design-cut-cards") or not await label_cut(style):return
    var coverage := named("design-layer-opacity") as OptionButton
    coverage.grab_focus()
    for code in [KEY_SPACE,KEY_UP,KEY_ENTER]:
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = code
            event.pressed = down
            root.push_input(event)
            await process_frame
    if not need(coverage.get_selected_id()==75,"Expected 75% coverage") or not await open_inks():return
    if not need(not named("design-ink-sources").is_visible_in_tree(),"Unsaved ink leaked into the library"):return
    if not await shot("01-how-to") or not await use("design-save"):return
    var source := await snapshot()
    if not need(source.StandDesigns.size()==1,"Expected one design") or not await restore():return
    if not need((named("design-layers") as ItemList).item_count==0,"New workspace expected"):return
    type_title(local("Evening flags","Вечерние флаги"))
    if not await use("design-cut-flags") or not await open_inks():return
    var list := named("design-ink-sources") as OptionButton
    if not need(list.item_count==1 and list.get_item_text(0).contains(style) and list.get_item_icon(0)!=null,"Preset lost after load"):return
    var apply := named("design-ink-apply") as Button
    var before := impression()
    if not await use("design-lock") or not need(apply.disabled,"Can apply to a locked layer") or not await use("design-lock"):return
    list.grab_focus()
    for i in 4:await process_frame
    var well := named("design-detail-scroll")
    var note := named("design-ink-description")
    if not need(well.get_global_rect().encloses(note.get_global_rect()),"Ink description clipped before use"):return
    if not await shot("02-source") or not await use("design-ink-apply") or not need(apply.disabled,"Same recipe could be applied again"):return
    var after := impression()
    if not need(well.get_global_rect().encloses(note.get_global_rect()),"Ink description clipped after use"):return
    if not need(before[4]!=after[4],"Quote did not follow coverage"):return
    if not need(before[5][1]!=after[5][1] and (named("design-layer-opacity") as OptionButton).get_selected_id()==75,"Swatch or coverage unchanged"):return
    if not await shot("03-transfer") or not await use("design-layer-undo") or not need(impression()==before,"Undo lost original ink"):return
    if not await use("design-layer-redo") or not need(impression()==after,"Redo lost transferred ink"):return
    if not need(await snapshot()==source,"Transferring mutated existing work") or not await use("design-save"):return
    var saved := await snapshot()
    if not need(saved.StandDesigns.size()==2 and saved.StandDesigns[0]==source.StandDesigns[0] and saved.Transactions==initial.Transactions,"Source overwritten or campaign charged"):return
    var ink: Dictionary = source.StandDesigns[0].Revisions[0].Layers[0]
    var target: Dictionary = saved.StandDesigns[1].Revisions[0].Layers[0]
    if not need(target.Colour==ink.Colour and target.SecondaryColour==ink.SecondaryColour and target.TransparencyPercent==25 and target.StencilId=="flags-v1" and target.LayerId!=ink.LayerId and not target.has("LayerName"),"Wrong ink or copied source identity"):return
    if not await restore() or not need(await snapshot()==saved,"Reload altered either design"):return
    print("GODOT PRESETS PASS ",root.size," ",local("EN","RU")," source=",style," quote=",before[4]," → ",after[4])
