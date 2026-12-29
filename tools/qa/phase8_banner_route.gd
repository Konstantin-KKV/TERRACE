extends "terrace_display_chain_route.gd"

# A private Godot profile inherited from the display route. The window uses the ordinary editor canvas.
var sheet: Window

func open_sheet(lesson := true) -> bool:
    if not await activate(named("design-practice" if lesson else "design-sketch") as Button):return false
    for i in 4: await process_frame
    sheet = current_scene.find_child("banner-sketch",true,false) as Window
    return need(sheet != null and sheet.visible and sheet.size==Vector2i(root.get_visible_rect().size),"Missing full workshop")

func step(expected: String) -> bool:
    var actual: String = sheet.get_meta("step","")
    if not need(actual==expected, "Wrong step "+actual+" expected "+expected):return false
    var bounds := Rect2(Vector2.ZERO,sheet.size)
    for node in sheet.find_children("sketch-*","Control",true,false):
        var c := node as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)+" "+str(c.get_global_rect())+" "+str(bounds)):return false
    return true

func press(key: Key, shift := false) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = key
        event.shift_pressed = shift
        event.pressed = down
        if key == KEY_ESCAPE:root.push_input(event)
        else:sheet.push_input(event)
        await process_frame

func tap(name: String, keyboard := false) -> bool:
    var target := named("sketch-"+name) as Button
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled, "Cannot use "+name):return false
    var fired := [false]
    target.pressed.connect(func(): fired[0]=true,CONNECT_ONE_SHOT)
    if keyboard:
        target.grab_focus()
        await press(KEY_SPACE)
    else:
        var centre := target.get_global_rect().get_center() + Vector2(sheet.position)
        var motion := InputEventMouseMotion.new()
        motion.position = centre
        root.push_input(motion,true)
        for down in [true,false]:
            var click := InputEventMouseButton.new()
            click.position = centre
            click.button_index = MOUSE_BUTTON_LEFT
            click.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
            click.pressed = down
            root.push_input(click,true)
    for i in 4: await process_frame
    return need(fired[0], "Missed "+name)

func setup() -> bool:
    return step("Format") and await tap("lower") and step("Shape") and await tap("pennant") and step("Ink") and await tap("ink") and step("Text")

func review_only(amount:float) -> bool:
    var layers := named("sketch-layers") as ItemList
    var preview := named("sketch-stand")
    if not need(preview.is_visible_in_tree() and not named("sketch-canvas").is_visible_in_tree()
            and layers.item_count==2 and not layers.is_item_selectable(0) and not layers.is_item_selectable(1),
            "Lesson leaves editable art under the quote"):return false
    for cmd in ["undo","redo","up","down","ink","disc"]:
        var edit := named("sketch-"+cmd) as Button
        if not need(edit and (not edit.is_visible_in_tree() or edit.disabled),"Editing available after review "+cmd):return false
    var selected:=layers.get_selected_items()
    var centre:=preview.get_global_rect().get_center()+Vector2(sheet.position)
    for down in [true,false]:
        var event:=InputEventMouseButton.new()
        event.position=centre
        event.button_index=MOUSE_BUTTON_LEFT
        event.button_mask=MOUSE_BUTTON_MASK_LEFT if down else 0
        event.pressed=down
        root.push_input(event,true)
        await process_frame
    layers.grab_focus()
    await press(KEY_DOWN)
    await press(KEY_DELETE)
    return need(step("Finished") and layers.item_count==2 and layers.get_selected_items()==selected
        and float(sheet.get_meta("estimate"))==amount,"Finished sample changed while reading")

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"No baseline"):return
    if not await activate(named("nav-culture") as Button) or not await shot("01-studio"):return
    if not await open_sheet() or not await shot("02-format") or not await setup(): return
    if not await tap("skip") or not await open_sheet() or not await setup():return
    if not await tap("close",true) or not await open_sheet() or not step("Text"):return
    if not await tap("restart",true) or not await setup():return
    var field := named("sketch-text") as LineEdit
    field.grab_focus()
    field.insert_text_at_caret(local("BANK","СЕВЕР"))
    if not await shot("03-caption") or not await tap("letters") or not step("Adjust"): return
    var canvas := named("sketch-canvas")
    canvas.grab_focus()
    await press(KEY_RIGHT)
    if not step("Adjust"):return
    await press(KEY_RIGHT,true)
    if not await shot("04-resize") or not step("Order") or not await tap("down") or not step("Undo"):return
    if not await tap("undo",true) or not step("Redo") or not await shot("05-interruption"):return
    # Recreate the game while the editor is still open, without invoking Pause.
    if not need(reload_current_scene()==OK,"Scene reload failed"):return
    await scene_changed
    for i in 4: await process_frame
    if not await activate(named("nav-culture") as Button) or not await open_sheet() or not step("Redo"):return
    if not await tap("redo",true) or not step("Stand") or not await tap("preview") or not step("Quote"):return
    if not await shot("06-sector") or not await tap("quote") or not step("Review") or not await shot("07-no-charge"):return
    var amount := float(sheet.get_meta("estimate"))
    if not need(amount>0 and amount<=300,"Missing material estimate"):return
    if not await tap("finish",true) or not step("Finished") or not await review_only(amount):return
    if not await shot("07b-finished") or not await tap("close"):return
    if not need(await snapshot()==baseline,"Practice changed the campaign"):return
    if not await open_sheet() or not step("Finished") or not await tap("apply"):return
    var layers := named("design-layers") as ItemList
    if not need(layers.item_count==2 and await snapshot()==baseline,"Import overwrote world state"):return
    if not await open_sheet() or not need((named("sketch-apply") as Button).disabled,"Draft could be overwritten"):return
    await press(KEY_ESCAPE)
    for i in 4: await process_frame
    if not need(not is_instance_valid(sheet) or not sheet.visible,"Escape did not close the editor"):return
    if not await open_sheet(false) or not step("Free") or not await tap("disc") or not await shot("08-simple"):return
    if not await tap("apply") or not need(layers.item_count==3,"Simple session did not return layer edits"):return
    if not await activate(named("design-layer-undo") as Button) or not need(layers.item_count==2,"Advanced undo lost sample"):return
    var input := named("design-name-input") as LineEdit
    input.text = local("From the bank","С сектора")
    input.text_changed.emit(input.text)
    if not await activate(named("design-save") as Button):return
    var edited := await snapshot()
    if not need(edited.StandDesigns.size()==1 and edited.StandDesigns[0].Revisions[0].Layers.size()==2
        and edited.Transactions==baseline.Transactions and edited.CurrentDate==baseline.CurrentDate,"Wrong saved work or debit"):return
    if not await shot("09-advanced"):return
    var earlier:=OS.get_cmdline_user_args().has("--older-source")
    var ready:=edited
    if earlier:
        if not await activate(named("design-cut-bar") as Button) or not await activate(named("design-save") as Button):return
        ready=await snapshot()
        var history:Array=ready.StandDesigns[0].Revisions
        if not need(history.size()==2 and history[0]==edited.StandDesigns[0].Revisions[0] and history[1].Layers.size()==3
            and ready.Transactions==baseline.Transactions,"An edit replaced the lesson artwork or charged the group"):return
        if not await activate(named("workshop-review-earlier-design") as Button):return
        if not await shot("09b-previous") or not need(await snapshot()==ready,"Ordering preview changed the career"):return
    elif not await activate(named("workshop-review-saved-design") as Button):return
    if not await activate(named("matchday-choreography-commit") as Button):return
    var paid := await snapshot()
    if not need(paid.Choreographies.size()==1 and paid.Choreographies[0].Cost==amount and
        paid.Transactions.size()==baseline.Transactions.size()+1 and paid.Choreographies[0].Design.Revision==1,
        "Expected a single order at the quoted price"):return
    if not await activate(named("nav-culture") as Button) or not await open_sheet():return
    if not step("Finished") or not await tap("restart",true) or not await setup() or not await tap("close"):return
    if not need(await snapshot()==paid,"Practice changed an existing order"):return
    if not await shot("10-paid"):return
    if earlier:
        if not need(paid.StandDesigns==ready.StandDesigns and paid.Transactions.back().Amount==-amount and
            paid.Choreographies[0].TransactionId==paid.Transactions.back().Id,"Payment and stored prints disagree"):return
        if not await activate(button("Load","Загрузить")):return
        for i in 600:
            await process_frame
            if named("campaign-loading")==null:break
        if not need((named("campaign-status") as Label).text==local("Campaign loaded.","Кампания загружена.") and
            await snapshot()==paid,"Reload altered the paid sample or charged twice"):return
        print("GODOT LESSON ORDER r1 of 2 payment=",amount," reload=1")
    print("GODOT BANNER PASS ",root.size," ",local("EN","RU")," estimate=",amount," date=",edited.CurrentDate," design=",edited.StandDesigns[0].Id)
