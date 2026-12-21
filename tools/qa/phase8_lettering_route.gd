extends "phase8_draft_route.gd"

func pick(key: String, index: int) -> bool:
    var picker := named(key) as OptionButton
    if not need(picker!=null and index>=0 and index<picker.item_count,"Missing option "+key):return false
    picker.grab_focus()
    for i in 3:await process_frame
    await pick_key(KEY_SPACE)
    var menu := picker.get_popup()
    for i in 40:
        if menu.visible and menu.has_focus():break
        await process_frame
    if not need(menu.visible and menu.has_focus(),"No popup focus "+key):return false
    # Godot may focus the row under the pointer when the native menu opens.
    for i in menu.item_count+2:
        var here := menu.get_focused_item()
        if here==index:break
        await pick_key(KEY_DOWN if here<index else KEY_UP)
    if not need(menu.get_focused_item()==index,"Keyboard missed "+key):return false
    await pick_key(KEY_ENTER)
    for i in 12:
        if not menu.visible and picker.selected==index:break
        await process_frame
    for i in 4:await process_frame
    return need(picker.selected==index,"Wrong option "+key+" "+str(picker.selected))

func pick_key(code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

func mentions(en: String, russian: String) -> bool:
    var note := named("design-letter-advice") as Label
    return note.is_visible_in_tree() and note.text.contains(local(en,russian))

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var before := await snapshot()
    if not need(not before.is_empty(),"No baseline") or not await use("nav-culture"):return
    var check := named("design-letter-check") as Button
    var title := named("design-name-input") as LineEdit
    title.text = local("The railway end","Железнодорожный сектор")
    title.text_changed.emit(title.text)
    if not need(not check.visible,"A blank canvas has lettering issues"):return
    if not await pick("design-sector",1) or not await use("design-club-print"):return
    var price := named("workshop-cut-price") as Label
    var base_price := price.text
    if not await pick("design-ink",6):return
    if not need(check.is_visible_in_tree(),"No contrast advice") or not await use("design-letter-check"):return
    if not need(mentions("Low contrast","Слабый контраст") and not mentions("print alphabet","Не все знаки") and price.text==base_price,
        "Expected a non-blocking contrast suggestion for this script"):return
    if not await shot("01-contrast"):return
    if not await pick("design-layer-opacity",1) or not need(mentions("Missing letters","Пропущено букв"),"No coverage advice"):return
    if not await shot("02-gaps") or not await use("design-layer-undo"):return
    if not need(not mentions("Missing letters","Пропущено букв"),"Warning survived undo"):return
    var canvas := named("design-canvas")
    for direction in [KEY_UP,KEY_DOWN]:
        canvas.grab_focus()
        for i in 3:
            for down in [true,false]:
                var move := InputEventKey.new()
                move.keycode = direction
                move.pressed = down
                root.push_input(move)
                await process_frame
        if not need(mentions("Letters on the edge","Букв у края")==(direction==KEY_UP),"Incorrect edge prompt"):return
    if not await use("design-cut-disc"):return
    await move_cut(4)
    if not need(mentions("Covered letters","Перекрыто букв"),"No overlap advice"):return
    if not await shot("03-covered") or not await use("design-layer-visibility"):return
    if not need(not mentions("Covered letters","Перекрыто букв"),"Hidden layer still obscures lettering"):return
    if not await pick("design-zoom",2) or not await shot("04-scale"):return
    var px: int = check.get_meta("letter_pixels",-1)
    if not need(px>0 and mentions("Zoom in","Увеличьте масштаб")==(px<=16),"Unexpected lettering size advice"):return
    print("PROOF at 60% ",px,"px")
    if not await pick("design-zoom",6) or not need(not mentions("Zoom in","Увеличьте масштаб"),"Stale size prompt"):return
    if not need(await snapshot()==before,"Advice changed campaign state"):return
    if not await use("design-save"):return
    var after := await snapshot()
    if not need(after.StandDesigns.size()==1 and after.StandDesigns[0].Revisions[0].Layers.size()==5 and
        after.Transactions==before.Transactions and after.CurrentDate==before.CurrentDate,"Advice prevented saving or charged the group"):return
    print("GODOT LETTERING PASS ",root.size," ",local("EN","RU")," date=",after.CurrentDate)
